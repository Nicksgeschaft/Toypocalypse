using System;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Toypocalypse.Net
{
    /// <summary>Settings for a network session, taken from the BalanceConfig by the composition root.</summary>
    public readonly struct SessionSettings
    {
        public readonly uint TickRate;
        public readonly ushort LocalPort;

        public SessionSettings(uint tickRate, ushort localPort)
        {
            TickRate = tickRate;
            LocalPort = localPort;
        }
    }

    /// <summary>
    /// Owns the NetworkManager and starts sessions. Solo play is a host session with one player,
    /// so there is only one code path. M0/M1 start a local host without Unity services;
    /// lobby and relay (Multiplayer Services) are added in M2 behind the same interface.
    /// </summary>
    public sealed class SessionService : IDisposable
    {
        private const string LocalAddress = "127.0.0.1";

        private readonly SessionSettings settings;
        private GameObject networkRoot;

        public SessionService(SessionSettings settings)
        {
            this.settings = settings;
            CreateNetworkManager();
        }

        public NetworkManager NetworkManager { get; private set; }

        public bool IsRunning => NetworkManager != null && NetworkManager.IsListening;

        public bool IsHost => NetworkManager != null && NetworkManager.IsHost;

        /// <summary>Starts a host that only listens on this machine. Returns false if the start failed.</summary>
        public bool StartLocalHost()
        {
            if (IsRunning)
            {
                Debug.LogWarning("SessionService: a session is already running.");
                return false;
            }

            var transport = (UnityTransport)NetworkManager.NetworkConfig.NetworkTransport;
            transport.SetConnectionData(LocalAddress, settings.LocalPort, LocalAddress);
            return NetworkManager.StartHost();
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
            Shutdown();

            if (networkRoot != null)
            {
                Object.Destroy(networkRoot);
                networkRoot = null;
            }

            NetworkManager = null;
        }

        private void CreateNetworkManager()
        {
            // Built in code so all network settings come from the balance config, not from a scene object.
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
