using UnityEngine;

namespace Toypocalypse.Player
{
    /// <summary>
    /// Local top-down camera: fixed pitch (GDD about 55 degrees), fixed rotation, distance chosen so that the
    /// configured width of ground is visible at the target. Follows the target smoothly.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        private Camera viewCamera;
        private Transform target;
        private float pitch;
        private float viewWidth;
        private float sharpness;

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

        public void SnapToTarget()
        {
            if (target != null)
            {
                transform.SetPositionAndRotation(DesiredPosition(), Quaternion.Euler(pitch, 0f, 0f));
            }
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            float blend = 1f - Mathf.Exp(-sharpness * Time.unscaledDeltaTime);
            transform.SetPositionAndRotation(
                Vector3.Lerp(transform.position, DesiredPosition(), blend),
                Quaternion.Euler(pitch, 0f, 0f));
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
