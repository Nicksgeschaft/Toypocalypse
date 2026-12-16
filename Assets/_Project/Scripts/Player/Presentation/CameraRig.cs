using UnityEngine;

namespace Toypocalypse.Player
{
    /// <summary>
    /// Local top-down camera: fixed pitch (GDD about 55 degrees), fixed rotation, distance chosen so that the
    /// configured width of ground is visible at the target. Follows the target smoothly. Shake uses a trauma
    /// value (0..1): hits add trauma, it decays over time, and the offset grows with trauma squared, so small
    /// hits stay subtle. The shake is added on top of the follow position and never moves the follow itself.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        // Two noise rows far apart, so horizontal and vertical shake do not move together.
        private const float NoiseRowX = 17.3f;
        private const float NoiseRowY = 91.7f;

        private Camera viewCamera;
        private Transform target;
        private float pitch;
        private float viewWidth;
        private float sharpness;
        private Vector3 followPosition;

        private float trauma;
        private float shakeMaxOffset;
        private float shakeDecay;
        private float shakeFrequency;
        private float noiseTime;

        /// <summary>Current shake strength 0..1.</summary>
        public float Trauma => trauma;

        /// <summary>Switch for an options menu (motion sensitivity). Off = trauma is ignored.</summary>
        public bool ShakeEnabled { get; set; } = true;

        public void Configure(Transform followTarget, float pitchDegrees, float visibleWidth, float fieldOfView, float followSharpness)
        {
            viewCamera = GetComponent<Camera>();
            viewCamera.fieldOfView = fieldOfView;
            target = followTarget;
            pitch = pitchDegrees;
            viewWidth = visibleWidth;
            sharpness = followSharpness;
            SnapToTarget();
        }

        public void ConfigureShake(float maxOffset, float decayPerSecond, float frequency)
        {
            shakeMaxOffset = maxOffset;
            shakeDecay = decayPerSecond;
            shakeFrequency = frequency;
        }

        public void AddTrauma(float amount)
        {
            if (ShakeEnabled && amount > 0f)
            {
                trauma = Mathf.Clamp01(trauma + amount);
            }
        }

        public void SnapToTarget()
        {
            if (target != null)
            {
                followPosition = DesiredPosition();
                trauma = 0f;
                transform.SetPositionAndRotation(followPosition, Quaternion.Euler(pitch, 0f, 0f));
            }
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            float deltaTime = Time.unscaledDeltaTime;
            float blend = 1f - Mathf.Exp(-sharpness * deltaTime);
            followPosition = Vector3.Lerp(followPosition, DesiredPosition(), blend);
            Quaternion rotation = Quaternion.Euler(pitch, 0f, 0f);

            Vector3 offset = Vector3.zero;
            if (trauma > 0f)
            {
                noiseTime += deltaTime * shakeFrequency;
                float strength = trauma * trauma * shakeMaxOffset;
                float x = Mathf.PerlinNoise(NoiseRowX, noiseTime) * 2f - 1f;
                float y = Mathf.PerlinNoise(NoiseRowY, noiseTime) * 2f - 1f;
                offset = rotation * new Vector3(x * strength, y * strength, 0f);
                trauma = Mathf.Max(0f, trauma - shakeDecay * deltaTime);
            }

            transform.SetPositionAndRotation(followPosition + offset, rotation);
        }

        private Vector3 DesiredPosition()
        {
            float verticalHalf = viewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float horizontalHalf = Mathf.Atan(Mathf.Tan(verticalHalf) * Mathf.Max(0.1f, viewCamera.aspect));
            float distance = viewWidth * 0.5f / Mathf.Tan(horizontalHalf);
            return target.position + Quaternion.Euler(pitch, 0f, 0f) * new Vector3(0f, 0f, -distance);
        }
    }
}
