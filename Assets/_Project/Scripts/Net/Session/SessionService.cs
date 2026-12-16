using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Toypocalypse.Net
{
    /// <summary>Settings for the network layer, taken from the config by the composition root.</summary>
    public readonly struct SessionSettings
    {
        public readonly uint TickRate;

        /// <summary>
        /// Authentication profile. Empty for the normal player; different profiles let several game windows on
        /// one PC sign in as different players (development).
        /// </summary>
        public readonly string Profile;

        public SessionSettings(uint tickRate, string profile)
        {
            TickRate = tickRate;
            Profile = profile;
        }
    }

    /// <summary>What a new session should look like.</summary>
    public readonly struct SessionRequest
    {
        public readonly string Name;
        public readonly int MaxPlayers;
        public readonly bool IsPrivate;

        public SessionRequest(string name, int maxPlayers, bool isPrivate)
        {
            Name = name;
            MaxPlayers = maxPlayers;
            IsPrivate = isPrivate;
        }
    }

    public enum SessionStatus
    {
        NotSignedIn,
        SigningIn,
        SignedIn,
        Connecting,
        Connected,
        Failed,
    }

    /// <summary>
    /// Owns the NetworkManager and the online session (Multiplayer Services: lobby and relay in one API).
    /// The game is always online: solo play is a private session with one slot, so there is only one code path.
    /// Multiplayer Services starts Netcode as host or client itself once a session is created or joined.
    /// </summary>
    public sealed class SessionService : IDisposable
    {
        private readonly SessionSettings settings;
        private GameObject networkRoot;
        private ISession current;

        public SessionService(SessionSettings settings)
        {
            this.settings = settings;
            CreateNetworkManager();
        }

        public NetworkManager NetworkManager { get; private set; }

        public SessionStatus Status { get; private set; }

        /// <summary>Message of the last failure, for the lobby UI and logs. Empty if the last step worked.</summary>
        public string LastError { get; private set; } = string.Empty;

        /// <summary>Stable id of the signed-in player (Authentication); empty before sign-in.</summary>
        public string PlayerId { get; private set; } = string.Empty;

        /// <summary>The joined session, or null.</summary>
        public ISession Current => current;

        public bool IsRunning => NetworkManager != null && NetworkManager.IsListening;
        public bool IsHost => NetworkManager != null && NetworkManager.IsHost;

        /// <summary>Raised when Status, Current or LastError changes.</summary>
        public event Action Changed;

        /// <summary>Initializes Unity Services and signs in anonymously. Safe to call again once signed in.</summary>
        public async Task<bool> SignInAsync()
        {
            if (Status == SessionStatus.SignedIn || Status == SessionStatus.Connected)
            {
                return true;
            }

            SetStatus(SessionStatus.SigningIn);
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    var options = new InitializationOptions();
                    if (!string.IsNullOrEmpty(settings.Profile))
                    {
                        options.SetProfile(settings.Profile);
                    }

                    await UnityServices.InitializeAsync(options);
                }

                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }

                PlayerId = AuthenticationService.Instance.PlayerId;
                LastError = string.Empty;
                SetStatus(SessionStatus.SignedIn);
                return true;
            }
            catch (Exception exception)
            {
                Fail("Sign-in failed", exception);
                return false;
            }
        }

        /// <summary>Creates a session over relay and starts this machine as its host.</summary>
        public async Task<bool> CreateAsync(SessionRequest request)
        {
            if (!await SignInAsync() || !CanConnect())
            {
                return false;
            }

            SetStatus(SessionStatus.Connecting);
            try
            {
                var options = new SessionOptions
                {
                    Name = request.Name,
                    MaxPlayers = request.MaxPlayers,
                    IsPrivate = request.IsPrivate,
                }.WithRelayNetwork();

                IHostSession session = await MultiplayerService.Instance.CreateSessionAsync(options);
                Attach(session);
                return true;
            }
            catch (Exception exception)
            {
                Fail("Creating the session failed", exception);
                return false;
            }
        }

        /// <summary>Joins a session by its code and starts this machine as a client.</summary>
        public async Task<bool> JoinByCodeAsync(string code)
        {
            if (!await SignInAsync() || !CanConnect())
            {
                return false;
            }

            SetStatus(SessionStatus.Connecting);
            try
            {
                ISession session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim());
                Attach(session);
                return true;
            }
            catch (Exception exception)
            {
                Fail("Joining the session failed", exception);
                return false;
            }
        }

        /// <summary>Leaves the current session; Multiplayer Services also stops Netcode.</summary>
        public async Task LeaveAsync()
        {
            ISession session = current;
            if (session == null)
            {
                return;
            }

            Detach();
            try
            {
                await session.LeaveAsync();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"SessionService: leaving the session failed: {exception.Message}");
            }

            Shutdown();
            SetStatus(SessionStatus.SignedIn);
        }

        /// <summary>
        /// Loads a scene on the host and all connected clients through Netcode scene management.
        /// Only the host may call this. The scene must be in the build settings.
        /// </summary>
        public bool LoadSceneForAll(string sceneName)
        {
            if (!IsHost)
            {
                Debug.LogError("SessionService: only the host can load scenes for everyone.");
                return false;
            }

            SceneEventProgressStatus status = NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
            if (status != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"SessionService: loading scene '{sceneName}' failed with {status}.");
                return false;
            }

            return true;
        }

        public void Shutdown()
        {
            if (NetworkManager != null && NetworkManager.IsListening)
            {
                NetworkManager.Shutdown();
            }
        }

        public void Dispose()
        {
            if (current != null)
            {
                // Fire and forget on quit: the lobby service drops the player by itself if this does not arrive.
                ISession session = current;
                Detach();
                _ = session.LeaveAsync();
            }

            Shutdown();

            if (networkRoot != null)
            {
                Object.Destroy(networkRoot);
                networkRoot = null;
            }

            NetworkManager = null;
        }

        private bool CanConnect()
        {
            if (current == null && !IsRunning)
            {
                return true;
            }

            LastError = "Already in a session.";
            Debug.LogWarning("SessionService: already in a session.");
            Changed?.Invoke();
            return false;
        }

        private void Attach(ISession session)
        {
            current = session;
            session.RemovedFromSession += OnSessionEnded;
            session.Deleted += OnSessionEnded;
            LastError = string.Empty;
            SetStatus(SessionStatus.Connected);
        }

        private void Detach()
        {
            if (current == null)
            {
                return;
            }

            current.RemovedFromSession -= OnSessionEnded;
            current.Deleted -= OnSessionEnded;
            current = null;
        }

        private void OnSessionEnded()
        {
            Detach();
            Shutdown();
            SetStatus(SessionStatus.SignedIn);
        }

        private void Fail(string what, Exception exception)
        {
            LastError = $"{what}: {exception.Message}";
            Debug.LogError($"SessionService: {LastError}");
            SetStatus(SessionStatus.Failed);
        }

        private void SetStatus(SessionStatus status)
        {
            Status = status;
            Changed?.Invoke();
        }

        private void CreateNetworkManager()
        {
            // Built in code so all network settings come from the config, not from a scene object.
            // Multiplayer Services finds it through NetworkManager.Singleton and configures the transport for relay.
            networkRoot = new GameObject("NetworkManager");
            UnityTransport transport = networkRoot.AddComponent<UnityTransport>();
            NetworkManager manager = networkRoot.AddComponent<NetworkManager>();

            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                TickRate = settings.TickRate,
                EnableSceneManagement = true,
                ConnectionApproval = false,
            };

            // NetworkManager keeps itself alive across scene loads (DontDestroyOnLoad in OnEnable).
            NetworkManager = manager;
        }
    }
}
