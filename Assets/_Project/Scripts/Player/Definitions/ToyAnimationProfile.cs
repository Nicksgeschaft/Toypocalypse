using UnityEngine;

namespace Toypocalypse.Player
{
    /// <summary>
    /// How a toy model is animated: Animator parameter names and the values of the procedural layer (facing,
    /// twist between legs and upper body, ear spring). One profile per toy model, shared by every player who plays
    /// that toy.
    /// </summary>
    [CreateAssetMenu(menuName = "Toypocalypse/Presentation/Toy Animation Profile", fileName = "ToyAnimationProfile")]
    public sealed class ToyAnimationProfile : ScriptableObject
    {
        [Header("Animator parameters")]
        [SerializeField] private string moveSpeedParameter = "MoveSpeed";
        [SerializeField, Tooltip("Playback rate of the run clip; negative plays it backwards (walking backwards).")]
        private string runRateParameter = "RunRate";
        [SerializeField] private string attackTrigger = "Attack";
        [SerializeField] private string ability1Trigger = "Ability1";
        [SerializeField] private string ultimateTrigger = "Ultimate";
        [SerializeField] private string hitTrigger = "Hit";
        [SerializeField] private string chargingBool = "Charging";
        [SerializeField] private string deadBool = "Dead";
        [SerializeField, Tooltip("Layer of the wind-up key; its weight follows the passive buff.")]
        private string buffLayer = "Key";

        [Header("Locomotion")]
        [SerializeField, Min(0.01f), Tooltip("Meters per second at which the run clip plays at normal speed.")]
        private float runReferenceSpeed = 2.2f;
        [SerializeField, Min(0f)] private float minRunRate = 0.7f;
        [SerializeField, Min(0f)] private float maxRunRate = 2.2f;
        [SerializeField, Min(0f), Tooltip("Below this speed (m/s) the toy stands.")]
        private float moveThreshold = 0.25f;
        [SerializeField, Min(0f), Tooltip("How fast the measured velocity follows the real one (1/s).")]
        private float velocitySmoothing = 14f;

        [Header("Facing and twist")]
        [SerializeField, Min(0f), Tooltip("How fast the body turns to the aim direction (1/s).")]
        private float facingSharpness = 18f;
        [SerializeField, Range(0f, 90f), Tooltip("Most the legs turn away from the aim towards the walking direction.")]
        private float maxTwist = 60f;
        [SerializeField, Range(90f, 180f), Tooltip("Walking more than this far from the aim plays the run backwards.")]
        private float backwardAngle = 115f;
        [SerializeField, Min(0f)] private float twistSharpness = 12f;

        [Header("Ear spring")]
        [SerializeField, Min(0f), Tooltip("Degrees of ear lag per m/s² of body acceleration.")]
        private float jiggleScale = 2.5f;
        [SerializeField, Min(0f)] private float jiggleStiffness = 120f;
        [SerializeField, Min(0f)] private float jiggleDamping = 9f;
        [SerializeField, Range(0f, 90f)] private float jiggleMaxAngle = 35f;

        [Header("Reactions")]
        [SerializeField, Min(0f), Tooltip("Seconds between two hit reactions.")]
        private float hitCooldown = 0.25f;
        [SerializeField, Min(0.01f), Tooltip("Seconds to fade the buff layer in or out.")]
        private float buffFade = 0.25f;

        public string MoveSpeedParameter => moveSpeedParameter;
        public string RunRateParameter => runRateParameter;
        public string AttackTrigger => attackTrigger;
        public string Ability1Trigger => ability1Trigger;
        public string UltimateTrigger => ultimateTrigger;
        public string HitTrigger => hitTrigger;
        public string ChargingBool => chargingBool;
        public string DeadBool => deadBool;
        public string BuffLayer => buffLayer;
        public float RunReferenceSpeed => runReferenceSpeed;
        public float MinRunRate => minRunRate;
        public float MaxRunRate => maxRunRate;
        public float MoveThreshold => moveThreshold;
        public float VelocitySmoothing => velocitySmoothing;
        public float FacingSharpness => facingSharpness;
        public float MaxTwist => maxTwist;
        public float BackwardAngle => backwardAngle;
        public float TwistSharpness => twistSharpness;
        public float JiggleScale => jiggleScale;
        public float JiggleStiffness => jiggleStiffness;
        public float JiggleDamping => jiggleDamping;
        public float JiggleMaxAngle => jiggleMaxAngle;
        public float HitCooldown => hitCooldown;
        public float BuffFade => buffFade;
    }
}
