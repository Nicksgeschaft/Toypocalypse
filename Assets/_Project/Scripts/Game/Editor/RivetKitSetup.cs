using Toypocalypse.Core;
using Toypocalypse.Player;
using Toypocalypse.Weapons;
using UnityEditor;
using UnityEngine;
using static Toypocalypse.Game.Editor.SetupUtility;

namespace Toypocalypse.Game.Editor
{
    /// <summary>
    /// Creates Rivet's passive (Fully Wound), ability 1 (Ear Rockets), ultimate (Mega Nail) and the evolution of
    /// her Nail Volley (Rapid Nailer) with their placeholder looks, and fills the empty slots of Rivet and Nail
    /// Volley. Values follow the GDD row of Rivet; flight speeds, curve strength and the Mega Nail charge-up come
    /// from the reference video, since the GDD does not give them. Existing assets are never overwritten.
    /// </summary>
    public static class RivetKitSetup
    {
        private static string EffectFolder => ContentSetup.DataRoot + "/Effects";
        private static string AbilityFolder => ContentSetup.DataRoot + "/Abilities";
        private static string EffectMaterials => ContentSetup.MaterialRoot + "/Effects";

        public static void Create(CharacterDefinition rivet, WeaponDefinition nailVolley, EffectDefinition nailSpark, EffectDefinition nailMuzzle)
        {
            EnsureFolder(AbilityFolder);

            Material solid = EffectMaterial(EffectMaterials + "/EffectSolid.mat", false, 1f, 0.5f);
            Material glow = EffectMaterial(EffectMaterials + "/EffectGlow.mat", true, 1f, 0f);
            Mesh cube = BuiltinMesh(PrimitiveType.Cube);
            Mesh disc = BuiltinMesh(PrimitiveType.Cylinder);

            AbilityDefinition fullyWound = CreateFullyWound(cube, glow);
            AbilityDefinition earRockets = CreateEarRockets(cube, disc, solid, glow, nailMuzzle);
            AbilityDefinition megaNail = CreateMegaNail(cube, disc, solid, glow);
            WeaponDefinition rapidNailer = CreateRapidNailer(nailSpark, nailMuzzle);

            FillEmpty(rivet, "passive", fullyWound);
            FillEmpty(rivet, "ability1", earRockets);
            FillEmpty(rivet, "ultimate", megaNail);
            FillEmpty(nailVolley, "evolution", rapidNailer);
        }

        /// <summary>
        /// Fully Wound: after 70 kills (or one elite) 8 s of +150 ability haste and +2.5 % move speed per trigger so
        /// far in the run, fading out. Temporary source: multiplies with passives, meta and augments.
        /// </summary>
        private static AbilityDefinition CreateFullyWound(Mesh cube, Material glow)
        {
            // Wind-up burst: brass and cyan sparks (the key on her back, her eyes) spiral up when the spring is fully wound.
            EffectDefinition burst = ContentSetup.Effect(EffectFolder + "/FullyWoundBurst.asset", e => e.EditorSetup(cube, glow,
                new[] { new Color(2.8f, 1.7f, 0.6f), new Color(0.4f, 2.6f, 3f) },
                0f, new Vector3(0.06f, 0.06f, 0.06f), 1f, 0.3f, 0.4f, 0.5f, 360f,
                new Vector2Int(16, 20), new Vector2(0.4f, 0.6f), new Vector2(1.5f, 3f), new Vector2(2.5f, 5f),
                360f, 0.3f, 0.5f, 4f, 2f, false, 300, null));

            var ability = LoadOrCreate<AbilityDefinition>(AbilityFolder + "/FullyWound.asset", out bool created);
            if (!created)
            {
                return ability;
            }

            var so = new SerializedObject(ability);
            SetIdentity(so, "ability.fully_wound", "Fully Wound",
                "After 70 kills or an elite kill, Rivet's spring is fully wound: +150 ability haste and +2.5% move speed per time this happened in the run, fading over 8 seconds.");
            Set(so, "slot", AbilitySlot.Passive);
            Set(so, "behavior", AbilityBehaviorKind.KillStreakBuff);
            Set(so, "duration", 8f);
            Set(so, "triggerKills", 70);
            Set(so, "triggerOnElite", true);
            SetModifiers(so, "buffModifiers", new[]
            {
                new StatModifier(StatId.Haste, StatSource.Temporary, ModifierKind.Flat, 150f),
            });
            SetModifiers(so, "stackModifiers", new[]
            {
                new StatModifier(StatId.MoveSpeed, StatSource.Temporary, ModifierKind.Percent, 0.025f),
            });
            Set(so, "castEffect", burst);
            so.ApplyModifiedPropertiesWithoutUndo();
            return ability;
        }

        /// <summary>
        /// Ear Rockets: 9 rockets into a 90° cone in random directions, each on a slightly curved path; they explode
        /// on the first enemy or at the end of their flight (radius 300, 49 +6 per level), one after another.
        /// </summary>
        private static AbilityDefinition CreateEarRockets(Mesh cube, Mesh disc, Material solid, Material glow, EffectDefinition muzzle)
        {
            EffectDefinition smoke = ContentSetup.Effect(EffectFolder + "/RocketSmoke.asset", e => e.EditorSetup(cube, solid,
                new[] { new Color(0.85f, 0.83f, 0.8f), new Color(0.65f, 0.63f, 0.62f) },
                0f, new Vector3(0.12f, 0.12f, 0.12f), 0.7f, 1.4f, 0.3f, 0f, 180f,
                new Vector2Int(1, 1), new Vector2(0.3f, 0.45f), new Vector2(0.2f, 0.8f), new Vector2(0.2f, 0.6f),
                50f, 0.6f, 0.03f, 0f, 3f, false, 600, null));

            // Authored for a 1 m radius; the blast scales it to the real radius (3 m at 300 units).
            EffectDefinition ring = ContentSetup.Effect(EffectFolder + "/RocketRing.asset", e =>
            {
                e.EditorSetup(disc, glow,
                    new[] { new Color(3f, 2f, 0.5f) },
                    0f, new Vector3(2f, 0.01f, 2f), 0.3f, 1f, 0.1f, 0f, 0f,
                    new Vector2Int(1, 1), new Vector2(0.22f, 0.22f), Vector2.zero, Vector2.zero,
                    0f, 0.05f, 0f, 0f, 0f, false, 60, null);
                e.EditorSetOrientation(EffectOrientation.Flat);
            });

            EffectDefinition debris = ContentSetup.Effect(EffectFolder + "/RocketDebris.asset", e => e.EditorSetup(cube, solid,
                new[] { new Color(0.4f, 0.38f, 0.36f), new Color(0.9f, 0.5f, 0.2f) },
                0f, new Vector3(0.09f, 0.09f, 0.09f), 1f, 0.5f, 0.6f, 0f, 540f,
                new Vector2Int(3, 5), new Vector2(0.4f, 0.6f), new Vector2(1f, 2.5f), new Vector2(1.5f, 3f),
                360f, 0.3f, 0.2f, 10f, 2f, true, 400, null));

            EffectDefinition blast = ContentSetup.Effect(EffectFolder + "/RocketBlast.asset", e => e.EditorSetup(cube, glow,
                new[] { new Color(3.2f, 1.9f, 0.4f), new Color(3f, 2.8f, 1.2f) },
                0f, new Vector3(0.07f, 0.07f, 0.07f), 1f, 0.2f, 0.3f, 0.8f, 0f,
                new Vector2Int(10, 14), new Vector2(0.18f, 0.3f), new Vector2(2.5f, 4.5f), new Vector2(0.5f, 2f),
                360f, 0.4f, 0.15f, 4f, 5f, false, 800, new[] { ring, debris }));

            var ability = LoadOrCreate<AbilityDefinition>(AbilityFolder + "/EarRockets.asset", out bool created);
            if (!created)
            {
                return ability;
            }

            var so = new SerializedObject(ability);
            SetIdentity(so, "ability.ear_rockets", "Ear Rockets",
                "Rivet fires 9 rockets from her ears into a cone in front of her. Each explodes on the first enemy it meets or at the end of its flight.");
            Set(so, "slot", AbilitySlot.Ability1);
            Set(so, "behavior", AbilityBehaviorKind.Projectiles);
            Set(so, "cooldown", 8f);
            Set(so, "baseDamage", 49f);
            Set(so, "damagePerLevel", 6f);
            Set(so, "radius", 300f);
            // Video: the rockets land 3 to 5 m away, one after another.
            Set(so, "range", 500f);
            Set(so, "rangeVariance", 0.4f);
            Set(so, "count", 9);
            Set(so, "spread", 90f);
            Set(so, "randomDirections", true);
            Set(so, "addsProjectileCount", true);
            Set(so, "speed", 1100f);
            Set(so, "turnRate", 90f);
            Set(so, "projectileRadius", 40f);
            Set(so, "knockback", 200f);

            Set(so, "projectileMesh", cube);
            Set(so, "projectileMaterial", InstancedMaterial(ContentSetup.MaterialRoot + "/EarRocket.mat", new Color(0.95f, 0.28f, 0.15f), 1.2f, 0f));
            Set(so, "projectileScale", new Vector3(0.14f, 0.14f, 0.4f));
            Set(so, "projectileHeight", 0.9f);
            Set(so, "muzzleEffect", muzzle);
            Set(so, "muzzleOffset", 0.4f);
            Set(so, "trailEffect", smoke);
            Set(so, "trailInterval", 0.035f);
            Set(so, "blastEffect", blast);
            Set(so, "blastShake", 0.12f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return ability;
        }

        /// <summary>
        /// Mega Nail: a short charge-up, then one giant nail that crosses the screen and explodes on the first enemy
        /// (radius 600, 450 +50 per level, up to +200 % against enemies missing health, at most 1500 +30 per level,
        /// true damage).
        /// </summary>
        private static AbilityDefinition CreateMegaNail(Mesh cube, Mesh disc, Material solid, Material glow)
        {
            EffectDefinition charge = ContentSetup.Effect(EffectFolder + "/MegaNailCharge.asset", e => e.EditorSetup(cube, glow,
                new[] { new Color(0.5f, 2.6f, 3.2f), new Color(3.2f, 2.6f, 0.6f) },
                0f, new Vector3(0.05f, 0.05f, 0.05f), 1f, 0.2f, 0.5f, 0.6f, 0f,
                new Vector2Int(14, 18), new Vector2(0.3f, 0.45f), new Vector2(0.5f, 1.5f), new Vector2(1.5f, 3.5f),
                360f, 0.2f, 0.8f, 0f, 3f, false, 200, null));

            EffectDefinition muzzle = ContentSetup.Effect(EffectFolder + "/MegaNailMuzzle.asset", e => e.EditorSetup(cube, glow,
                new[] { new Color(3.5f, 3f, 1.2f), new Color(0.6f, 2.8f, 3.5f) },
                0f, new Vector3(0.09f, 0.09f, 0.09f), 1f, 0f, 0.3f, 0.6f, 0f,
                new Vector2Int(10, 14), new Vector2(0.12f, 0.22f), new Vector2(5f, 10f), new Vector2(0f, 1.5f),
                70f, 0.7f, 0.05f, 0f, 6f, false, 100, null));

            EffectDefinition trail = ContentSetup.Effect(EffectFolder + "/MegaNailTrail.asset", e => e.EditorSetup(cube, glow,
                new[] { new Color(3.2f, 2.8f, 1f), new Color(0.6f, 2.6f, 3.2f) },
                0f, new Vector3(0.08f, 0.08f, 0.08f), 1f, 0.2f, 0.4f, 0f, 360f,
                new Vector2Int(2, 3), new Vector2(0.25f, 0.4f), new Vector2(0.5f, 2f), new Vector2(0f, 1f),
                120f, 0.9f, 0.15f, 0f, 2f, false, 300, null));

            EffectDefinition ring = ContentSetup.Effect(EffectFolder + "/MegaNailRing.asset", e =>
            {
                e.EditorSetup(disc, glow,
                    new[] { new Color(3.5f, 3.2f, 1.6f) },
                    0f, new Vector3(2f, 0.01f, 2f), 0.2f, 1f, 0.15f, 0f, 0f,
                    new Vector2Int(1, 1), new Vector2(0.35f, 0.35f), Vector2.zero, Vector2.zero,
                    0f, 0.05f, 0f, 0f, 0f, false, 20, null);
                e.EditorSetOrientation(EffectOrientation.Flat);
            });

            EffectDefinition smoke = ContentSetup.Effect(EffectFolder + "/MegaNailSmoke.asset", e => e.EditorSetup(cube, solid,
                new[] { new Color(0.8f, 0.78f, 0.75f), new Color(0.55f, 0.53f, 0.52f) },
                0f, new Vector3(0.12f, 0.12f, 0.12f), 0.8f, 1.6f, 0.4f, 0f, 120f,
                new Vector2Int(8, 12), new Vector2(0.6f, 0.9f), new Vector2(0.5f, 1.2f), new Vector2(0.3f, 0.8f),
                360f, 0.3f, 0.5f, 0f, 2.5f, false, 200, null));

            // Authored for a 1 m radius; scaled to 6 m at 600 units.
            EffectDefinition blast = ContentSetup.Effect(EffectFolder + "/MegaNailBlast.asset", e => e.EditorSetup(cube, glow,
                new[] { new Color(3.5f, 3.2f, 1.6f), new Color(3.2f, 1.8f, 0.4f), new Color(0.6f, 2.6f, 3.2f) },
                0f, new Vector3(0.05f, 0.05f, 0.05f), 1f, 0.2f, 0.35f, 0.8f, 0f,
                new Vector2Int(22, 28), new Vector2(0.25f, 0.4f), new Vector2(2f, 4f), new Vector2(0.5f, 2f),
                360f, 0.3f, 0.2f, 3f, 4f, false, 200, new[] { ring, smoke }));

            var ability = LoadOrCreate<AbilityDefinition>(AbilityFolder + "/MegaNail.asset", out bool created);
            if (!created)
            {
                return ability;
            }

            var so = new SerializedObject(ability);
            SetIdentity(so, "ability.mega_nail", "Mega Nail",
                "Rivet charges up and fires a giant nail that explodes on the first enemy it hits. Deals up to 200% more damage to enemies missing health.");
            Set(so, "slot", AbilitySlot.Ultimate);
            Set(so, "behavior", AbilityBehaviorKind.Projectiles);
            Set(so, "cooldown", 50f);
            Set(so, "baseDamage", 450f);
            Set(so, "damagePerLevel", 50f);
            Set(so, "radius", 600f);
            Set(so, "executeBonus", 2f);
            Set(so, "maxDamage", 1500f);
            Set(so, "maxDamagePerLevel", 30f);
            Set(so, "ignoresArmor", true);
            // Video: about 0.4 s charge-up, then the nail crosses the screen in about a second.
            Set(so, "castTime", 0.4f);
            Set(so, "range", 3000f);
            Set(so, "speed", 2800f);
            Set(so, "count", 1);
            Set(so, "projectileRadius", 90f);
            Set(so, "knockback", 700f);

            Set(so, "projectileMesh", cube);
            Set(so, "projectileMaterial", InstancedMaterial(ContentSetup.MaterialRoot + "/MegaNail.mat", new Color(1f, 0.9f, 0.55f), 2.5f, 0f));
            Set(so, "projectileScale", new Vector3(0.35f, 0.35f, 1.6f));
            Set(so, "projectileHeight", 0.8f);
            Set(so, "castEffect", charge);
            Set(so, "muzzleEffect", muzzle);
            Set(so, "muzzleOffset", 0.6f);
            Set(so, "trailEffect", trail);
            Set(so, "trailInterval", 0.025f);
            Set(so, "blastEffect", blast);
            Set(so, "blastShake", 0.5f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return ability;
        }

        /// <summary>
        /// Rapid Nailer, the evolution of Nail Volley with Battery: 7 volleys every 1.25 s, nails pierce and deal
        /// 8 + 40 % damage to every target after the first.
        /// </summary>
        private static WeaponDefinition CreateRapidNailer(EffectDefinition impact, EffectDefinition muzzle)
        {
            var weapon = LoadOrCreate<WeaponDefinition>(ContentSetup.DataRoot + "/Weapons/RapidNailer.asset", out bool created);
            if (!created)
            {
                return weapon;
            }

            var so = new SerializedObject(weapon);
            SetIdentity(so, "weapon.rapid_nailer", "Rapid Nailer",
                "Nail Volley evolved: 7 volleys twice as often, and the nails pierce through every enemy in their path.");
            Set(so, "behavior", WeaponBehaviorKind.Volley);
            Set(so, "isSignature", true);
            Set(so, "isEvolution", true);
            Set(so, "followsAim", true);
            Set(so, "inStartPool", false);
            ContentSetup.SetLevels(so, 1, _ => new WeaponLevel
            {
                Cooldown = 1.25f,
                Damage = 20f,
                Count = 7,
                Range = 1500f,
                Area = 45f,
                Speed = 3500f,
                Pierce = -1,
                Interval = 0.2f,
                Spread = 6f,
                Knockback = 150f,
                PierceDamageFlat = 8f,
                PierceDamageShare = 0.4f,
            });

            Set(so, "projectileMesh", BuiltinMesh(PrimitiveType.Cube));
            // Brighter than Nail Volley, so the evolved stream reads as the stronger form.
            Set(so, "projectileMaterial", InstancedMaterial(ContentSetup.MaterialRoot + "/RapidNailer.mat", Color.white, 3f, 0f));
            Set(so, "projectileScale", new Vector3(0.09f, 0.09f, 0.7f));
            Set(so, "projectileHeight", 0.7f);
            ContentSetup.SetBundle(so, new ProjectileBundle
            {
                Count = 4,
                LaneOffset = 0.2f,
                Spacing = 1.75f,
                Jitter = 0.04f,
                Tints = new[] { new Color(0.2f, 0.95f, 1f), new Color(1f, 0.9f, 0.25f), new Color(1f, 1f, 1f) },
            });
            Set(so, "impactEffect", impact);
            Set(so, "muzzleEffect", muzzle);
            so.ApplyModifiedPropertiesWithoutUndo();
            return weapon;
        }

        private static void SetModifiers(SerializedObject so, string path, StatModifier[] modifiers)
        {
            SerializedProperty property = so.FindProperty(path);
            property.arraySize = modifiers.Length;
            for (int i = 0; i < modifiers.Length; i++)
            {
                SerializedProperty element = property.GetArrayElementAtIndex(i);
                element.FindPropertyRelative(nameof(StatModifier.Stat)).enumValueIndex = (int)modifiers[i].Stat;
                element.FindPropertyRelative(nameof(StatModifier.Source)).enumValueIndex = (int)modifiers[i].Source;
                element.FindPropertyRelative(nameof(StatModifier.Kind)).enumValueIndex = (int)modifiers[i].Kind;
                element.FindPropertyRelative(nameof(StatModifier.Value)).floatValue = modifiers[i].Value;
            }
        }

        /// <summary>Fills an empty object slot; never replaces one a designer has set.</summary>
        private static void FillEmpty(Object target, string path, Object value)
        {
            if (target == null || value == null)
            {
                return;
            }

            var so = new SerializedObject(target);
            SerializedProperty property = so.FindProperty(path);
            if (property == null || property.objectReferenceValue != null)
            {
                return;
            }

            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }
    }
}
