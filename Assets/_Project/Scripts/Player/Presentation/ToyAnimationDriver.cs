using Toypocalypse.Weapons;
using UnityEngine;

namespace Toypocalypse.Player
{
    /// <summary>
    /// Animates a toy model from what every machine knows about its avatar: position (so velocity), replicated
    /// aim, death, ability status (charging, passive buff) and health. Gestures (shots, abilities) come from the
    /// combat events. Pure presentation: no gameplay state, no network traffic of its own.
    ///
    /// Clips run in the Animator (locomotion, actions, additive recoil and hits, the key layer). On top, a
    /// procedural layer turns the body to the aim, turns the legs towards the walking direction (twin-stick) and
    /// lets the ears lag behind the body's acceleration.
    /// </summary>
    public sealed class ToyAnimationDriver : MonoBehaviour
    {
        private const float MinimumHealthDrop = 0.01f;

        [SerializeField] private ToyRig rig;
        [SerializeField] private ToyAnimationProfile profile;

        private PlayerAvatar avatar;
        private Animator animator;
        private int moveSpeedId;
        private int runRateId;
        private int attackId;
        private int ability1Id;
        private int ultimateId;
        private int hitId;
        private int chargingId;
        private int deadId;
        private int buffLayer = -1;

        private Vector3 lastPosition;
        private Vector3 velocity;
        private Vector3 acceleration;
        private float facingYaw;
        private float twist;
        private Vector2 jiggleAngle;
        private Vector2 jiggleSpeed;
        private float buffWeight;
        private float lastHealth;
        private float hitTimer;

        public PlayerAvatar Avatar => avatar;

        /// <summary>
        /// Puts the toy model under the avatar's visual root, hides the placeholder body and starts animating.
        /// Returns null if the prefab has no driver.
        /// </summary>
        public static ToyAnimationDriver Mount(GameObject modelPrefab, PlayerAvatar target)
        {
            if (modelPrefab == null || target == null)
            {
                return null;
            }

            if (modelPrefab.GetComponent<ToyAnimationDriver>() == null)
            {
                Debug.LogError($"Toy model '{modelPrefab.name}' has no ToyAnimationDriver; keeping the placeholder body.");
                return null;
            }

            Transform parent = target.VisualRoot != null ? target.VisualRoot : target.transform;
            foreach (Renderer placeholder in parent.GetComponentsInChildren<Renderer>(true))
            {
                placeholder.enabled = false;
            }

            GameObject instance = Instantiate(modelPrefab, parent, false);
            var driver = instance.GetComponent<ToyAnimationDriver>();
            driver.Bind(target);
            return driver;
        }

        public void Bind(PlayerAvatar target)
        {
            avatar = target;
            avatar.TipOverWhenDown = false;
            animator = rig != null ? rig.Animator : null;
            if (animator == null || profile == null)
            {
                Debug.LogError($"Toy model '{name}' needs a rig with an Animator and an animation profile.");
                enabled = false;
                return;
            }

            moveSpeedId = Animator.StringToHash(profile.MoveSpeedParameter);
            runRateId = Animator.StringToHash(profile.RunRateParameter);
            attackId = Animator.StringToHash(profile.AttackTrigger);
            ability1Id = Animator.StringToHash(profile.Ability1Trigger);
            ultimateId = Animator.StringToHash(profile.UltimateTrigger);
            hitId = Animator.StringToHash(profile.HitTrigger);
            chargingId = Animator.StringToHash(profile.ChargingBool);
            deadId = Animator.StringToHash(profile.DeadBool);
            buffLayer = animator.GetLayerIndex(profile.BuffLayer);

            lastPosition = avatar.transform.position;
            Vector3 forward = avatar.transform.forward;
            facingYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            lastHealth = avatar.Health.Value;
        }

        /// <summary>The owner fired something; plays the matching body animation.</summary>
        public void Play(OwnerGesture gesture)
        {
            if (avatar == null || animator == null || avatar.IsDead.Value)
            {
                return;
            }

            switch (gesture)
            {
                case OwnerGesture.Attack:
                    animator.SetTrigger(attackId);
                    break;
                case OwnerGesture.Ability1:
                    animator.SetTrigger(ability1Id);
                    break;
                case OwnerGesture.Ultimate:
                    animator.ResetTrigger(attackId);
                    animator.SetTrigger(ultimateId);
                    break;
            }
        }

        private void Update()
        {
            if (avatar == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            bool dead = avatar.IsDead.Value;
            MeasureVelocity(dt);
            UpdateFacing(dt, dead);
            UpdateLocomotion(dt, dead);

            AbilityStatus status = avatar.Abilities.Value;
            animator.SetBool(deadId, dead);
            animator.SetBool(chargingId, !dead && status.Charging != 0);

            if (buffLayer >= 0)
            {
                float target = status.BuffRemaining > 0 && !dead ? 1f : 0f;
                buffWeight = Mathf.MoveTowards(buffWeight, target, dt / profile.BuffFade);
                animator.SetLayerWeight(buffLayer, buffWeight);
            }

            hitTimer -= dt;
            float health = avatar.Health.Value;
            if (lastHealth - health > MinimumHealthDrop && !dead && hitTimer <= 0f)
            {
                animator.SetTrigger(hitId);
                hitTimer = profile.HitCooldown;
            }

            lastHealth = health;
        }

        private void LateUpdate()
        {
            if (avatar == null || animator == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            // Legs towards the walking direction, upper body back to the aim (applied after the Animator).
            if (rig.Hips != null && Mathf.Abs(twist) > 0.01f)
            {
                rig.Hips.rotation = Quaternion.AngleAxis(twist, Vector3.up) * rig.Hips.rotation;
                if (rig.UpperBody != null)
                {
                    rig.UpperBody.rotation = Quaternion.AngleAxis(-twist, Vector3.up) * rig.UpperBody.rotation;
                }
            }

            UpdateJiggle(dt);
        }

        private void MeasureVelocity(float dt)
        {
            Vector3 position = avatar.transform.position;
            Vector3 raw = (position - lastPosition) / dt;
            raw.y = 0f;
            lastPosition = position;

            float blend = 1f - Mathf.Exp(-profile.VelocitySmoothing * dt);
            Vector3 smoothed = Vector3.Lerp(velocity, raw, blend);
            acceleration = (smoothed - velocity) / dt;
            velocity = smoothed;
        }

        private void UpdateFacing(float dt, bool dead)
        {
            if (!dead)
            {
                Vector2 aim = avatar.AimDirection.Value;
                Vector3 facing = aim.sqrMagnitude > 0.0001f ? new Vector3(aim.x, 0f, aim.y) : avatar.transform.forward;
                float targetYaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
                facingYaw = Mathf.LerpAngle(facingYaw, targetYaw, 1f - Mathf.Exp(-profile.FacingSharpness * dt));
            }

            transform.rotation = Quaternion.Euler(0f, facingYaw, 0f);
        }

        private void UpdateLocomotion(float dt, bool dead)
        {
            float speed = velocity.magnitude;
            bool moving = !dead && speed > profile.MoveThreshold;
            float twistTarget = 0f;
            float rate = 1f;
            if (moving)
            {
                float moveYaw = Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg;
                float delta = Mathf.DeltaAngle(facingYaw, moveYaw);
                bool backward = Mathf.Abs(delta) > profile.BackwardAngle;
                float legs = backward ? Mathf.DeltaAngle(0f, delta + 180f) : delta;
                twistTarget = Mathf.Clamp(legs, -profile.MaxTwist, profile.MaxTwist);
                rate = Mathf.Clamp(speed / profile.RunReferenceSpeed, profile.MinRunRate, profile.MaxRunRate);
                if (backward)
                {
                    rate = -rate;
                }
            }

            twist = Mathf.LerpAngle(twist, twistTarget, 1f - Mathf.Exp(-profile.TwistSharpness * dt));
            animator.SetFloat(moveSpeedId, moving ? speed : 0f);
            animator.SetFloat(runRateId, rate);
        }

        /// <summary>Damped spring: the ears lean against the body's acceleration and swing back.</summary>
        private void UpdateJiggle(float dt)
        {
            Transform[] bones = rig.Jiggle;
            if (bones == null || bones.Length == 0)
            {
                return;
            }

            Vector3 local = Quaternion.Inverse(transform.rotation) * acceleration;
            var target = new Vector2(-local.z, local.x) * profile.JiggleScale;
            target = Vector2.ClampMagnitude(target, profile.JiggleMaxAngle);

            // Integrate in small steps so a long frame cannot make the spring explode.
            float remaining = Mathf.Min(dt, 0.1f);
            while (remaining > 0f)
            {
                float step = Mathf.Min(remaining, 1f / 120f);
                Vector2 force = (target - jiggleAngle) * profile.JiggleStiffness - jiggleSpeed * profile.JiggleDamping;
                jiggleSpeed += force * step;
                jiggleAngle += jiggleSpeed * step;
                remaining -= step;
            }

            jiggleAngle = Vector2.ClampMagnitude(jiggleAngle, profile.JiggleMaxAngle);
            Quaternion offset = Quaternion.AngleAxis(jiggleAngle.x, transform.right) * Quaternion.AngleAxis(jiggleAngle.y, transform.forward);
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null)
                {
                    bones[i].rotation = offset * bones[i].rotation;
                }
            }
        }

#if UNITY_EDITOR
        public void EditorSetup(ToyRig toyRig, ToyAnimationProfile animationProfile)
        {
            rig = toyRig;
            profile = animationProfile;
        }
#endif
    }
}
