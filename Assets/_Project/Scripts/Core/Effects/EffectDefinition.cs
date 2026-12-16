using System;
using System.Collections.Generic;
using UnityEngine;

namespace Toypocalypse.Core
{
    /// <summary>How a particle that is not stretched along its flight is turned.</summary>
    public enum EffectOrientation : byte
    {
        /// <summary>Tumbles around a random axis (bits, confetti).</summary>
        Tumble = 0,

        /// <summary>Stays level and only turns around the up axis (ground rings, shock waves, flat flashes).</summary>
        Flat = 1,
    }

    /// <summary>
    /// A short burst of particles (death puff, impact sparks, muzzle flash). Pure data: the EffectSystem spawns and
    /// draws it. Distances in meters, speeds in m/s, times in seconds. Children spawn together with this effect,
    /// so a look can be built from several simple parts (e.g. stuffing plus confetti).
    /// </summary>
    [CreateAssetMenu(menuName = "Toypocalypse/Effect", fileName = "Effect")]
    public sealed class EffectDefinition : ScriptableObject
    {
        [Header("Look")]
        [SerializeField] private Mesh mesh;
        [SerializeField, Tooltip("Must use Toypocalypse/InstancedEffect with GPU instancing enabled.")]
        private Material material;
        [SerializeField, Tooltip("Random pick per particle. HDR values above 1 glow when bloom is on.")]
        [ColorUsage(true, true)]
        private Color[] colors = { Color.white };
        [SerializeField, Range(0f, 1f), Tooltip("How much the spawn tint (e.g. the enemy's color) replaces the colors.")]
        private float tintStrength;
        [SerializeField, Tooltip("Size of one particle per axis before the size curve (meters).")]
        private Vector3 shape = new Vector3(0.15f, 0.15f, 0.15f);
        [SerializeField, Min(0f), Tooltip("Size factor at birth and at death; the particle scales linearly between them.")]
        private float startSize = 1f;
        [SerializeField, Min(0f)] private float endSize;
        [SerializeField, Range(0f, 1f), Tooltip("Part of the lifetime after which the particle fades out.")]
        private float fadeStart = 0.5f;
        [SerializeField, Min(0f), Tooltip("Stretch along the flight direction per m/s (sparks). 0 = tumble instead.")]
        private float stretch;
        [SerializeField, Min(0f), Tooltip("Tumbling speed in degrees per second (ignored when stretched).")]
        private float spin = 360f;
        [SerializeField, Tooltip("Tumble around a random axis, or stay flat on the ground (rings, shock waves).")]
        private EffectOrientation orientation;

        [Header("Emission")]
        [SerializeField, Tooltip("Particles per spawn, min and max.")]
        private Vector2Int count = new Vector2Int(4, 6);
        [SerializeField, Tooltip("Lifetime in seconds, min and max.")]
        private Vector2 lifetime = new Vector2(0.3f, 0.5f);
        [SerializeField, Tooltip("Horizontal speed in m/s, min and max.")]
        private Vector2 speed = new Vector2(2f, 4f);
        [SerializeField, Tooltip("Upward speed in m/s, min and max.")]
        private Vector2 upSpeed = new Vector2(1f, 3f);
        [SerializeField, Range(0f, 360f), Tooltip("Cone around the spawn direction in degrees; 360 = all around.")]
        private float cone = 360f;
        [SerializeField, Tooltip("Spawn height above the ground in meters.")]
        private float height = 0.5f;
        [SerializeField, Min(0f), Tooltip("Random offset around the spawn point in meters.")]
        private float spawnRadius = 0.1f;

        [Header("Motion")]
        [SerializeField, Tooltip("m/s² downwards.")] private float gravity = 9f;
        [SerializeField, Min(0f), Tooltip("Speed lost per second (fraction).")] private float drag = 1f;
        [SerializeField, Tooltip("Particles stop at the floor instead of falling through it.")] private bool collideWithFloor = true;

        [Header("Budget")]
        [SerializeField, Min(1), Tooltip("At most this many particles of this effect alive at once; more spawns are dropped.")]
        private int maxAlive = 512;

        [Header("Composition")]
        [SerializeField, Tooltip("Spawned together with this effect, with the same position, direction and tint.")]
        private EffectDefinition[] children = Array.Empty<EffectDefinition>();

        public Mesh Mesh => mesh;
        public Material Material => material;
        public Color[] Colors => colors;
        public float TintStrength => tintStrength;
        public Vector3 Shape => shape;
        public float StartSize => startSize;
        public float EndSize => endSize;
        public float FadeStart => fadeStart;
        public float Stretch => stretch;
        public float Spin => spin;
        public EffectOrientation Orientation => orientation;
        public Vector2Int Count => count;
        public Vector2 Lifetime => lifetime;
        public Vector2 Speed => speed;
        public Vector2 UpSpeed => upSpeed;
        public float Cone => cone;
        public float Height => height;
        public float SpawnRadius => spawnRadius;
        public float Gravity => gravity;
        public float Drag => drag;
        public bool CollideWithFloor => collideWithFloor;
        public int MaxAlive => maxAlive;
        public EffectDefinition[] Children => children;

        public void CollectValidationErrors(List<string> errors)
        {
            string prefix = $"Effect '{name}': ";
            if (mesh == null || material == null)
            {
                errors.Add(prefix + "needs a mesh and a material.");
            }
            else if (!material.enableInstancing)
            {
                errors.Add(prefix + "the material needs GPU instancing.");
            }

            if (colors == null || colors.Length == 0)
            {
                errors.Add(prefix + "needs at least one color.");
            }

            if (count.x < 0 || count.y < count.x)
            {
                errors.Add(prefix + "count must be 0 or more with max >= min.");
            }

            if (lifetime.x <= 0f || lifetime.y < lifetime.x)
            {
                errors.Add(prefix + "lifetime must be above 0 with max >= min.");
            }

            if (speed.y < speed.x || upSpeed.y < upSpeed.x)
            {
                errors.Add(prefix + "speed ranges need max >= min.");
            }

            if (children != null)
            {
                foreach (EffectDefinition child in children)
                {
                    if (child == null)
                    {
                        errors.Add(prefix + "has an empty child slot.");
                    }
                    else if (child == this || Array.IndexOf(child.children ?? Array.Empty<EffectDefinition>(), this) >= 0)
                    {
                        errors.Add(prefix + "children must not contain the effect itself.");
                    }
                }
            }
        }

#if UNITY_EDITOR
        public void EditorSetup(Mesh effectMesh, Material effectMaterial, Color[] effectColors, float tint,
            Vector3 particleShape, float sizeAtStart, float sizeAtEnd, float fadeFrom, float stretchFactor, float spinSpeed,
            Vector2Int particleCount, Vector2 particleLifetime, Vector2 horizontalSpeed, Vector2 verticalSpeed,
            float coneDegrees, float spawnHeight, float radius, float gravityValue, float dragValue, bool floor, int budget,
            EffectDefinition[] childEffects)
        {
            mesh = effectMesh;
            material = effectMaterial;
            colors = effectColors;
            tintStrength = tint;
            shape = particleShape;
            startSize = sizeAtStart;
            endSize = sizeAtEnd;
            fadeStart = fadeFrom;
            stretch = stretchFactor;
            spin = spinSpeed;
            count = particleCount;
            lifetime = particleLifetime;
            speed = horizontalSpeed;
            upSpeed = verticalSpeed;
            cone = coneDegrees;
            height = spawnHeight;
            spawnRadius = radius;
            gravity = gravityValue;
            drag = dragValue;
            collideWithFloor = floor;
            maxAlive = budget;
            children = childEffects ?? Array.Empty<EffectDefinition>();
        }

        public void EditorSetOrientation(EffectOrientation value)
        {
            orientation = value;
        }
#endif
    }
}
