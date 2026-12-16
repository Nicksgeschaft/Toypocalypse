using UnityEngine;

namespace Toypocalypse.Player
{
    /// <summary>
    /// The joints of a toy model by role, so the animation code works for every toy without knowing bone names.
    /// Filled by the model setup; a model from an artist only needs the same roles.
    /// </summary>
    public sealed class ToyRig : MonoBehaviour
    {
        [SerializeField] private Animator animator;

        [SerializeField, Tooltip("Turns towards the walking direction; must carry the legs, feet and upper body (rig root).")]
        private Transform hips;

        [SerializeField, Tooltip("Turned back towards the aim, so the upper body keeps aiming while the legs walk.")]
        private Transform upperBody;

        [SerializeField, Tooltip("Lag behind the body's movement (ears).")]
        private Transform[] jiggle = new Transform[0];

        [SerializeField, Tooltip("Tip of the weapon.")]
        private Transform muzzle;

        public Animator Animator => animator;
        public Transform Hips => hips;
        public Transform UpperBody => upperBody;
        public Transform[] Jiggle => jiggle;
        public Transform Muzzle => muzzle;

#if UNITY_EDITOR
        public void EditorSetup(Animator modelAnimator, Transform hipsBone, Transform upperBodyBone, Transform[] jiggleBones,
            Transform muzzleBone)
        {
            animator = modelAnimator;
            hips = hipsBone;
            upperBody = upperBodyBone;
            jiggle = jiggleBones;
            muzzle = muzzleBone;
        }
#endif
    }
}
