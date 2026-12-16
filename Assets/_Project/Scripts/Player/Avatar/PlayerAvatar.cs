using System;
using Toypocalypse.Core;
using Unity.Mathematics;
using Unity.Netcode;
using UnityEngine;

namespace Toypocalypse.Player
{
    /// <summary>
    /// The networked toy of one player. The owner moves it locally without delay (NetworkTransform with owner
    /// authority); health, speed, death and the ability status are written by the host only. Level-up choices and
    /// ability key presses travel to the host as RPCs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerAvatar : NetworkBehaviour
    {
        private const float AimSendThreshold = 0.999f;

        [SerializeField, Tooltip("Visual root; tipped over when the player is down.")]
        private Transform visualRoot;

        [SerializeField, Tooltip("Shows the aim direction.")]
        private Transform aimIndicator;

        public readonly NetworkVariable<float> Health = new NetworkVariable<float>(1f);
        public readonly NetworkVariable<float> MaxHealth = new NetworkVariable<float>(1f);
        public readonly NetworkVariable<float> MoveSpeed = new NetworkVariable<float>(0f);
        public readonly NetworkVariable<bool> IsDead = new NetworkVariable<bool>(false);
        public readonly NetworkVariable<bool> MovementLocked = new NetworkVariable<bool>(false);

        /// <summary>Content id of the toy this player plays (host writes); every machine mounts the matching model.</summary>
        public readonly NetworkVariable<uint> CharacterId = new NetworkVariable<uint>();

        /// <summary>Cooldowns, charge-up and passive state for the HUD (host writes, everyone reads).</summary>
        public readonly NetworkVariable<AbilityStatus> Abilities = new NetworkVariable<AbilityStatus>();

        /// <summary>Game speed set by the host, 0..1; below 1 while the run speeds back up after a level-up.</summary>
        public readonly NetworkVariable<float> TimeScale = new NetworkVariable<float>(1f);

        public readonly NetworkVariable<Vector2> AimDirection = new NetworkVariable<Vector2>(
            Vector2.up, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public readonly NetworkVariable<bool> AutoAim = new NetworkVariable<bool>(
            true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private PlayerInputReader input;
        private ObstacleGrid grid;
        private Camera viewCamera;
        private float radius;
        private bool autoWalk;
        private Vector2 lastMoveInput = Vector2.up;

        /// <summary>Raised on the host when this player picks a level-up card.</summary>
        public event Action<PlayerAvatar, int> LevelUpChoiceReceived;

        /// <summary>Raised on the host when this player presses an ability key, with the aim at the moment of the press.</summary>
        public event Action<PlayerAvatar, AbilitySlot, Vector2> AbilityRequested;

        public float2 PositionXZ => new float2(transform.position.x, transform.position.z);

        /// <summary>Root of the body meshes (for hit flashes and similar presentation).</summary>
        public Transform VisualRoot => visualRoot;

        /// <summary>
        /// Tips the visual root over while down. Off for toy models that play their own death animation.
        /// </summary>
        public bool TipOverWhenDown { get; set; } = true;

        public float Radius => radius;

        public bool AutoWalk => autoWalk;

        public void SetRadius(float collisionRadius)
        {
            radius = collisionRadius;
        }

        /// <summary>Called for the local owner: input, level grid and camera for aiming.</summary>
        public void ConfigureLocalControl(PlayerInputReader inputReader, ObstacleGrid obstacleGrid, Camera camera)
        {
            input = inputReader;
            grid = obstacleGrid;
            viewCamera = camera;
        }

        [Rpc(SendTo.Server)]
        public void ChooseLevelUpCardRpc(int cardIndex)
        {
            LevelUpChoiceReceived?.Invoke(this, cardIndex);
        }

        [Rpc(SendTo.Server)]
        public void UseAbilityRpc(AbilitySlot slot, Vector2 aim)
        {
            if (slot == AbilitySlot.Ability1 || slot == AbilitySlot.Ultimate)
            {
                AbilityRequested?.Invoke(this, slot, aim);
            }
        }

        private void Update()
        {
            if (IsOwner && input != null && grid != null)
            {
                UpdateOwner();
            }

            UpdateVisuals();
        }

        private void UpdateOwner()
        {
            if (input.AutoAimToggled)
            {
                AutoAim.Value = !AutoAim.Value;
            }

            if (input.AutoWalkToggled)
            {
                autoWalk = !autoWalk;
            }

            if (IsDead.Value || MovementLocked.Value)
            {
                return;
            }

            Vector2 move = input.Move;
            if (move.sqrMagnitude > 0.01f)
            {
                lastMoveInput = move.normalized;
            }
            else if (autoWalk)
            {
                move = lastMoveInput;
            }

            float2 position = PositionXZ;
            float2 delta = new float2(move.x, move.y) * (MoveSpeed.Value * TimeScale.Value * Time.deltaTime);
            float2 next = PlayerMotor.Move(grid, position, delta, radius);
            transform.position = new Vector3(next.x, transform.position.y, next.y);

            if (move.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(new Vector3(move.x, 0f, move.y), Vector3.up);
            }

            UpdateAim(next);

            // The host checks unlock level, cooldown and charges; the client only reports the press and its aim.
            if (input.Ability1Pressed)
            {
                UseAbilityRpc(AbilitySlot.Ability1, AimDirection.Value);
            }

            if (input.UltimatePressed)
            {
                UseAbilityRpc(AbilitySlot.Ultimate, AimDirection.Value);
            }
        }

        private void UpdateAim(float2 position)
        {
            Vector2 aim;
            if (input.TryGetStickAim(out Vector2 stick))
            {
                aim = stick.normalized;
            }
            else if (viewCamera != null && input.TryGetPointer(out Vector2 screen))
            {
                Ray ray = viewCamera.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
                var ground = new Plane(Vector3.up, new Vector3(0f, transform.position.y, 0f));
                if (!ground.Raycast(ray, out float distance))
                {
                    return;
                }

                Vector3 point = ray.GetPoint(distance);
                Vector2 offset = new Vector2(point.x - position.x, point.z - position.y);
                if (offset.sqrMagnitude < 0.01f)
                {
                    return;
                }

                aim = offset.normalized;
            }
            else
            {
                return;
            }

            if (Vector2.Dot(aim, AimDirection.Value) < AimSendThreshold)
            {
                AimDirection.Value = aim;
            }
        }

        private void UpdateVisuals()
        {
            if (visualRoot != null)
            {
                visualRoot.localRotation = IsDead.Value && TipOverWhenDown ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
            }

            if (aimIndicator != null)
            {
                Vector2 aim = AimDirection.Value;
                aimIndicator.gameObject.SetActive(!IsDead.Value);
                if (aim.sqrMagnitude > 0.0001f)
                {
                    aimIndicator.rotation = Quaternion.LookRotation(new Vector3(aim.x, 0f, aim.y), Vector3.up);
                }
            }
        }

#if UNITY_EDITOR
        public void EditorSetup(Transform visual, Transform aim)
        {
            visualRoot = visual;
            aimIndicator = aim;
        }
#endif
    }
}
