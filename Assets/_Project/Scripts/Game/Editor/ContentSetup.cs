using Toypocalypse.Core;
using Toypocalypse.Enemies;
using Toypocalypse.Player;
using Toypocalypse.Weapons;
using UnityEditor;
using UnityEngine;
using static Toypocalypse.Game.Editor.SetupUtility;

namespace Toypocalypse.Game.Editor
{
    /// <summary>
    /// Creates the M1 content once: Rivet, Nail Volley, Pinwheel, the three start passives, three placeholder
    /// enemies, the Kid's Room wave table and level. Existing assets are never overwritten, so tuning in the
    /// inspector survives running the setup again. Values follow the GDD (Swarm units where the GDD uses them).
    /// </summary>
    public static class ContentSetup
    {
        public const string DataRoot = "Assets/_Project/Data";
        public const string MaterialRoot = "Assets/_Project/Art/Materials";

        public struct Result
        {
            public CharacterDefinition Rivet;
            public LevelDefinition KidsRoom;
            public ObstacleGrid KidsRoomGrid;
            public Material OrbMaterial;
        }

        public static Result Create()
        {
            EnsureFolder(DataRoot + "/Characters");
            EnsureFolder(DataRoot + "/Weapons");
            EnsureFolder(DataRoot + "/Passives");
            EnsureFolder(DataRoot + "/Enemies");
            EnsureFolder(DataRoot + "/Levels");
            EnsureFolder(DataRoot + "/Effects");
            EnsureFolder(MaterialRoot);
            EnsureFolder(MaterialRoot + "/Effects");

            CreatePassive("Stuffing", "passive.stuffing", "Stuffing", "+150 max health per level.", StatId.MaxHealth, ModifierKind.Flat, new[] { 150f, 300f, 450f, 600f, 750f });
            CreatePassive("TinSkin", "passive.tin_skin", "Tin Skin", "+8 armor per level.", StatId.Armor, ModifierKind.Flat, new[] { 8f, 16f, 24f, 32f, 40f });
            CreatePassive("Sharpener", "passive.sharpener", "Sharpener", "+10% damage per level.", StatId.Damage, ModifierKind.Percent, new[] { 0.1f, 0.2f, 0.3f, 0.4f, 0.5f });

            // Evolution passives of the M1 weapons; not in the start pool (unlocked through goals, GDD).
            PassiveDefinition bandage = CreatePassive("Bandage", "passive.bandage", "Bandage", "+4 health regeneration per second per level.", StatId.HealthRegen, ModifierKind.Flat, new[] { 4f, 8f, 12f, 16f, 20f }, false);
            PassiveDefinition battery = CreatePassive("Battery", "passive.battery", "Battery", "+10 ability haste per level.", StatId.Haste, ModifierKind.Flat, new[] { 10f, 20f, 30f, 40f, 50f }, false);

            WeaponDefinition nailVolley = CreateNailVolley();
            WeaponDefinition pinwheel = CreatePinwheel();
            LinkEvolutionPassive(nailVolley, battery);
            LinkEvolutionPassive(pinwheel, bandage);
            CharacterDefinition rivet = CreateRivet(nailVolley);

            EnemyDefinition grunt = CreateEnemy("PlaceholderGrunt", "enemy.placeholder_grunt", "Glitch Grunt", EnemyRole.Standard,
                40f, 10f, 1f, 3.0f, 0.35f, PrimitiveType.Capsule, new Color(0.62f, 0.38f, 0.95f));
            EnemyDefinition runner = CreateEnemy("PlaceholderRunner", "enemy.placeholder_runner", "Glitch Runner", EnemyRole.Fast,
                25f, 8f, 1f, 3.3f, 0.3f, PrimitiveType.Sphere, new Color(0.3f, 0.85f, 0.95f));
            EnemyDefinition brute = CreateEnemy("PlaceholderBrute", "enemy.placeholder_brute", "Glitch Brute", EnemyRole.Tough,
                120f, 15f, 1.2f, 2.2f, 0.55f, PrimitiveType.Cube, new Color(0.45f, 0.85f, 0.35f));

            Effects effects = CreateEffects();
            AttachDeathEffect(grunt, effects.ToyPop);
            AttachDeathEffect(runner, effects.ToyPop);
            AttachDeathEffect(brute, effects.ToyPop);
            AttachWeaponEffects(nailVolley, effects.NailSpark, effects.NailMuzzle, default);
            AttachWeaponEffects(pinwheel, effects.PinwheelSpark, null, new BladeTrail
            {
                Count = 3,
                TimeStep = 0.035f,
                Alpha = 0.2f,
                Material = effects.PinwheelTrail,
            });

            // Rivet's full kit: passive, ability 1, ultimate and the evolution of her signature weapon.
            RivetKitSetup.Create(rivet, nailVolley, effects.NailSpark, effects.NailMuzzle);

            // Rivet's model from the Blender pipeline (Art/Blender~/build_rivet.py), if it has been built.
            EnsureFolder(DataRoot + "/Characters");
            ToyModelSetup.CreateRivet(rivet);

            WaveTable waves = CreateWaveTable(grunt, runner, brute);
            ObstacleGrid grid = LoadOrCreate<ObstacleGrid>(DataRoot + "/Levels/KidsRoomObstacles.asset");
            LevelDefinition kidsRoom = CreateLevel(grid, waves);

            Material orb = InstancedMaterial(MaterialRoot + "/XpOrb.mat", Color.white, 0.8f, 0f);

            AssetDatabase.SaveAssets();
            return new Result { Rivet = rivet, KidsRoom = kidsRoom, KidsRoomGrid = grid, OrbMaterial = orb };
        }

        private static PassiveDefinition CreatePassive(string file, string id, string name, string description, StatId stat, ModifierKind kind, float[] totals, bool inStartPool = true)
        {
            var passive = LoadOrCreate<PassiveDefinition>($"{DataRoot}/Passives/{file}.asset", out bool created);
            if (!created)
            {
                return passive;
            }

            var so = new SerializedObject(passive);
            SetIdentity(so, id, name, description);
            Set(so, "stat", stat);
            Set(so, "kind", kind);
            Set(so, "totalBonusPerLevel", totals);
            Set(so, "inStartPool", inStartPool);
            so.ApplyModifiedPropertiesWithoutUndo();
            return passive;
        }

        /// <summary>Fills a missing evolution passive; never replaces one a designer has set.</summary>
        private static void LinkEvolutionPassive(WeaponDefinition weapon, PassiveDefinition passive)
        {
            if (weapon == null || passive == null || weapon.EvolutionPassive != null)
            {
                return;
            }

            var so = new SerializedObject(weapon);
            Set(so, "evolutionPassive", passive);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(weapon);
        }

        private struct Effects
        {
            public EffectDefinition ToyPop;
            public EffectDefinition NailSpark;
            public EffectDefinition NailMuzzle;
            public EffectDefinition PinwheelSpark;
            public Material PinwheelTrail;
        }

        /// <summary>
        /// The M1 combat effects. Solid pieces (stuffing, confetti) are alpha blended and lightly shaded; sparks and
        /// flashes are additive with HDR colors above 1, so bloom makes them glow.
        /// </summary>
        private static Effects CreateEffects()
        {
            string folder = DataRoot + "/Effects";
            string materials = MaterialRoot + "/Effects";
            Material solid = EffectMaterial(materials + "/EffectSolid.mat", false, 1f, 0.5f);
            Material glow = EffectMaterial(materials + "/EffectGlow.mat", true, 1f, 0f);
            string trailPath = materials + "/PinwheelTrail.mat";
            bool trailExisted = AssetDatabase.LoadAssetAtPath<Material>(trailPath) != null;
            Material trail = EffectMaterial(trailPath, true, 1.2f, 0f);
            if (!trailExisted)
            {
                // The blade color, so the afterimages read as the same blades.
                trail.SetColor("_BaseColor", new Color(0.35f, 0.95f, 0.8f));
                EditorUtility.SetDirty(trail);
            }
            Mesh cube = BuiltinMesh(PrimitiveType.Cube);

            EffectDefinition confetti = Effect(folder + "/Confetti.asset", e => e.EditorSetup(cube, solid,
                new[] { new Color(1f, 0.35f, 0.5f), new Color(1f, 0.85f, 0.2f), new Color(0.3f, 0.8f, 1f), new Color(0.5f, 1f, 0.4f) },
                0f, new Vector3(0.12f, 0.02f, 0.08f), 1f, 0.6f, 0.7f, 0f, 720f,
                new Vector2Int(3, 5), new Vector2(0.6f, 0.9f), new Vector2(1f, 3f), new Vector2(3f, 5f),
                360f, 0.5f, 0.15f, 10f, 2.5f, true, 1000, null));

            // Stuffing bits in the enemy's color (tint strength 0.7), with confetti on top.
            EffectDefinition pop = Effect(folder + "/ToyPop.asset", e => e.EditorSetup(cube, solid,
                new[] { new Color(0.95f, 0.93f, 0.9f), Color.white },
                0.7f, new Vector3(0.14f, 0.14f, 0.14f), 1f, 0.2f, 0.6f, 0f, 540f,
                new Vector2Int(6, 9), new Vector2(0.35f, 0.6f), new Vector2(1.5f, 4f), new Vector2(2f, 4.5f),
                360f, 0.45f, 0.15f, 14f, 1.5f, true, 1500, new[] { confetti }));

            EffectDefinition nailSpark = Effect(folder + "/NailSpark.asset", e => e.EditorSetup(cube, glow,
                new[] { new Color(0.3f, 2.2f, 3f), new Color(3f, 2.2f, 0.4f) },
                0f, new Vector3(0.035f, 0.035f, 0.035f), 1f, 0.3f, 0.3f, 0.6f, 0f,
                new Vector2Int(3, 5), new Vector2(0.1f, 0.2f), new Vector2(5f, 9f), new Vector2(0.5f, 2.5f),
                130f, 0.7f, 0.05f, 6f, 4f, false, 600, null));

            EffectDefinition nailMuzzle = Effect(folder + "/NailMuzzle.asset", e => e.EditorSetup(cube, glow,
                new[] { new Color(3f, 2.4f, 0.6f), new Color(0.6f, 2.5f, 3f) },
                0f, new Vector3(0.05f, 0.05f, 0.05f), 1f, 0f, 0.2f, 0.5f, 0f,
                new Vector2Int(3, 4), new Vector2(0.06f, 0.11f), new Vector2(4f, 8f), new Vector2(0f, 0.6f),
                40f, 0.7f, 0.02f, 0f, 6f, false, 200, null));

            EffectDefinition pinwheelSpark = Effect(folder + "/PinwheelSpark.asset", e => e.EditorSetup(cube, glow,
                new[] { new Color(0.6f, 2.6f, 2.1f), new Color(2.6f, 2.6f, 2.6f) },
                0f, new Vector3(0.04f, 0.04f, 0.04f), 1f, 0.3f, 0.3f, 0.5f, 0f,
                new Vector2Int(2, 4), new Vector2(0.1f, 0.18f), new Vector2(3f, 6f), new Vector2(1f, 2.5f),
                160f, 0.6f, 0.05f, 8f, 3f, false, 400, null));

            return new Effects
            {
                ToyPop = pop,
                NailSpark = nailSpark,
                NailMuzzle = nailMuzzle,
                PinwheelSpark = pinwheelSpark,
                PinwheelTrail = trail,
            };
        }

        internal static EffectDefinition Effect(string path, System.Action<EffectDefinition> setup)
        {
            var effect = LoadOrCreate<EffectDefinition>(path, out bool created);
            if (created)
            {
                setup(effect);
                EditorUtility.SetDirty(effect);
            }

            return effect;
        }

        /// <summary>Fills the death effect of an enemy that has none yet; never replaces a chosen one.</summary>
        private static void AttachDeathEffect(EnemyDefinition enemy, EffectDefinition effect)
        {
            var so = new SerializedObject(enemy);
            if (so.FindProperty("deathEffect").objectReferenceValue != null)
            {
                return;
            }

            Set(so, "deathEffect", effect);
            Material material = enemy.Material;
            Set(so, "effectColor", material != null && material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Color.white);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Fills empty effect slots and an unset blade trail of a weapon; never replaces chosen values.</summary>
        private static void AttachWeaponEffects(WeaponDefinition weapon, EffectDefinition impact, EffectDefinition muzzle, BladeTrail trail)
        {
            var so = new SerializedObject(weapon);
            if (impact != null && so.FindProperty("impactEffect").objectReferenceValue == null)
            {
                Set(so, "impactEffect", impact);
            }

            if (muzzle != null && so.FindProperty("muzzleEffect").objectReferenceValue == null)
            {
                Set(so, "muzzleEffect", muzzle);
            }

            SerializedProperty trailProperty = so.FindProperty("bladeTrail");
            SerializedProperty trailMaterial = trailProperty.FindPropertyRelative(nameof(BladeTrail.Material));
            if (trail.Count > 0 && trailMaterial.objectReferenceValue == null)
            {
                trailProperty.FindPropertyRelative(nameof(BladeTrail.Count)).intValue = trail.Count;
                trailProperty.FindPropertyRelative(nameof(BladeTrail.TimeStep)).floatValue = trail.TimeStep;
                trailProperty.FindPropertyRelative(nameof(BladeTrail.Alpha)).floatValue = trail.Alpha;
                trailMaterial.objectReferenceValue = trail.Material;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static WeaponDefinition CreateNailVolley()
        {
            var weapon = LoadOrCreate<WeaponDefinition>(DataRoot + "/Weapons/NailVolley.asset", out bool created);
            if (!created)
            {
                return weapon;
            }

            var so = new SerializedObject(weapon);
            SetIdentity(so, "weapon.nail_volley", "Nail Volley", "Rivet fires volleys of electric nails where she aims. Each nail hits the first enemy.");
            Set(so, "behavior", WeaponBehaviorKind.Volley);
            Set(so, "isSignature", true);
            Set(so, "followsAim", true);
            Set(so, "inStartPool", false);

            int[] volleys = { 3, 4, 5, 6, 7 };
            SetLevels(so, level => new WeaponLevel
            {
                Cooldown = 2.5f,
                Damage = 20f,
                Count = volleys[level],
                Range = 1500f,
                Area = 45f,
                Speed = 3500f,
                Pierce = 0,
                Interval = 0.2f,
                Spread = 6f,
                Knockback = 150f,
            });

            Set(so, "projectileMesh", BuiltinMesh(PrimitiveType.Cube));
            // White material: the bundle tints color the nails (cyan and yellow tracers).
            Set(so, "projectileMaterial", InstancedMaterial(MaterialRoot + "/NailVolley.mat", Color.white, 2f, 0f));
            Set(so, "projectileScale", new Vector3(0.08f, 0.08f, 0.6f));
            Set(so, "projectileHeight", 0.7f);
            SetBundle(so, new ProjectileBundle
            {
                Count = 4,
                LaneOffset = 0.18f,
                // Speed 35 m/s x interval 0.2 s / 4 tracers: the tracers of one volley fill the gap to the next,
                // so a burst reads as one continuous stream like the reference.
                Spacing = 1.75f,
                Jitter = 0.04f,
                Tints = new[] { new Color(0.1f, 0.85f, 1f), new Color(1f, 0.8f, 0.1f) },
            });
            so.ApplyModifiedPropertiesWithoutUndo();
            return weapon;
        }

        private static WeaponDefinition CreatePinwheel()
        {
            var weapon = LoadOrCreate<WeaponDefinition>(DataRoot + "/Weapons/Pinwheel.asset", out bool created);
            if (!created)
            {
                return weapon;
            }

            var so = new SerializedObject(weapon);
            SetIdentity(so, "weapon.pinwheel", "Pinwheel", "Spinning blades circle you and knock enemies back.");
            Set(so, "behavior", WeaponBehaviorKind.Orbit);
            Set(so, "inStartPool", true);

            float[] damage = { 55f, 55f, 60f, 60f, 65f };
            int[] blades = { 2, 3, 4, 5, 6 };
            float[] duration = { 7f, 8f, 8f, 9f, 9f };
            SetLevels(so, level => new WeaponLevel
            {
                Cooldown = 7f,
                Damage = damage[level],
                Count = blades[level],
                Range = 250f,
                Area = 45f,
                Duration = duration[level],
                Speed = 220f,
                Pierce = -1,
                Interval = 0.5f,
                Knockback = 600f,
            });

            Set(so, "projectileMesh", BuiltinMesh(PrimitiveType.Cube));
            Set(so, "projectileMaterial", InstancedMaterial(MaterialRoot + "/Pinwheel.mat", new Color(0.35f, 0.95f, 0.8f), 0.6f, 0f));
            Set(so, "projectileScale", new Vector3(0.7f, 0.08f, 0.22f));
            Set(so, "projectileHeight", 0.6f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return weapon;
        }

        internal static void SetBundle(SerializedObject so, ProjectileBundle bundle)
        {
            SerializedProperty property = so.FindProperty("projectileBundle");
            property.FindPropertyRelative(nameof(ProjectileBundle.Count)).intValue = bundle.Count;
            property.FindPropertyRelative(nameof(ProjectileBundle.LaneOffset)).floatValue = bundle.LaneOffset;
            property.FindPropertyRelative(nameof(ProjectileBundle.Spacing)).floatValue = bundle.Spacing;
            property.FindPropertyRelative(nameof(ProjectileBundle.Jitter)).floatValue = bundle.Jitter;
            SerializedProperty tints = property.FindPropertyRelative(nameof(ProjectileBundle.Tints));
            tints.arraySize = bundle.Tints?.Length ?? 0;
            for (int i = 0; i < tints.arraySize; i++)
            {
                tints.GetArrayElementAtIndex(i).colorValue = bundle.Tints[i];
            }
        }

        private static void SetLevels(SerializedObject so, System.Func<int, WeaponLevel> levelAt)
        {
            SetLevels(so, WeaponDefinition.MaxLevel, levelAt);
        }

        /// <summary>Writes <paramref name="count"/> levels (5 for a weapon, 1 for an evolution).</summary>
        internal static void SetLevels(SerializedObject so, int count, System.Func<int, WeaponLevel> levelAt)
        {
            SerializedProperty levels = so.FindProperty("levels");
            levels.arraySize = count;
            for (int i = 0; i < count; i++)
            {
                WeaponLevel value = levelAt(i);
                SerializedProperty element = levels.GetArrayElementAtIndex(i);
                element.FindPropertyRelative(nameof(WeaponLevel.Cooldown)).floatValue = value.Cooldown;
                element.FindPropertyRelative(nameof(WeaponLevel.Damage)).floatValue = value.Damage;
                element.FindPropertyRelative(nameof(WeaponLevel.Count)).intValue = value.Count;
                element.FindPropertyRelative(nameof(WeaponLevel.Range)).floatValue = value.Range;
                element.FindPropertyRelative(nameof(WeaponLevel.Area)).floatValue = value.Area;
                element.FindPropertyRelative(nameof(WeaponLevel.Duration)).floatValue = value.Duration;
                element.FindPropertyRelative(nameof(WeaponLevel.Speed)).floatValue = value.Speed;
                element.FindPropertyRelative(nameof(WeaponLevel.Pierce)).intValue = value.Pierce;
                element.FindPropertyRelative(nameof(WeaponLevel.Extra)).floatValue = value.Extra;
                element.FindPropertyRelative(nameof(WeaponLevel.Interval)).floatValue = value.Interval;
                element.FindPropertyRelative(nameof(WeaponLevel.Spread)).floatValue = value.Spread;
                element.FindPropertyRelative(nameof(WeaponLevel.Knockback)).floatValue = value.Knockback;
                element.FindPropertyRelative(nameof(WeaponLevel.PierceDamageShare)).floatValue = value.PierceDamageShare;
                element.FindPropertyRelative(nameof(WeaponLevel.PierceDamageFlat)).floatValue = value.PierceDamageFlat;
            }
        }

        private static CharacterDefinition CreateRivet(WeaponDefinition signature)
        {
            var rivet = LoadOrCreate<CharacterDefinition>(DataRoot + "/Characters/Rivet.asset", out bool created);
            if (!created)
            {
                return rivet;
            }

            var so = new SerializedObject(rivet);
            SetIdentity(so, "character.rivet", "Rivet", "A wind-up rabbit with a nail gun and far too much energy.");
            Set(so, "maxHealth", 1000f);
            Set(so, "armor", 0f);
            Set(so, "signatureWeapon", signature);
            Set(so, "unlockedAtStart", true);
            Set(so, "selectOrder", 0);
            Set(so, "collisionRadius", 65f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return rivet;
        }

        private static EnemyDefinition CreateEnemy(string file, string id, string name, EnemyRole role,
            float health, float damage, float interval, float speed, float radius, PrimitiveType mesh, Color color)
        {
            var enemy = LoadOrCreate<EnemyDefinition>($"{DataRoot}/Enemies/{file}.asset", out bool created);
            if (!created)
            {
                return enemy;
            }

            var so = new SerializedObject(enemy);
            SetIdentity(so, id, name, "Placeholder enemy until the real cast is designed.");
            Set(so, "role", role);
            Set(so, "health", health);
            Set(so, "damage", damage);
            Set(so, "attackInterval", interval);
            Set(so, "moveSpeed", speed);
            Set(so, "radius", radius);
            Set(so, "mesh", BuiltinMesh(mesh));
            Set(so, "material", InstancedMaterial($"{MaterialRoot}/{file}.mat", color));
            Set(so, "visualScale", 1f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return enemy;
        }

        private static WaveTable CreateWaveTable(EnemyDefinition grunt, EnemyDefinition runner, EnemyDefinition brute)
        {
            var table = LoadOrCreate<WaveTable>(DataRoot + "/Levels/KidsRoomWaves.asset", out bool created);
            if (!created)
            {
                return table;
            }

            var so = new SerializedObject(table);
            SetIdentity(so, "wave.kids_room", "Kid's Room Waves", "Wave curve of the GDD (1 player); elites, mini-bosses and the boss follow in M3.");

            // Start, end, count start, count end, tier, weights grunt / runner / brute.
            float[,] rows =
            {
                { 0f, 120f, 40f, 120f, 0f, 3f, 1f, 0f },
                { 120f, 300f, 120f, 220f, 0f, 3f, 1.5f, 1f },
                { 300f, 480f, 220f, 320f, 0f, 3f, 2f, 1.5f },
                { 480f, 720f, 320f, 450f, 1f, 3f, 2f, 2f },
                { 720f, 900f, 450f, 550f, 2f, 3f, 2f, 2f },
            };

            EnemyDefinition[] enemies = { grunt, runner, brute };
            SerializedProperty segments = so.FindProperty("segments");
            segments.arraySize = rows.GetLength(0);
            for (int r = 0; r < rows.GetLength(0); r++)
            {
                SerializedProperty segment = segments.GetArrayElementAtIndex(r);
                segment.FindPropertyRelative(nameof(WaveSegment.StartTime)).floatValue = rows[r, 0];
                segment.FindPropertyRelative(nameof(WaveSegment.EndTime)).floatValue = rows[r, 1];
                segment.FindPropertyRelative(nameof(WaveSegment.TargetCountStart)).intValue = (int)rows[r, 2];
                segment.FindPropertyRelative(nameof(WaveSegment.TargetCountEnd)).intValue = (int)rows[r, 3];
                segment.FindPropertyRelative(nameof(WaveSegment.Tier)).intValue = (int)rows[r, 4];
                segment.FindPropertyRelative(nameof(WaveSegment.EliteInterval)).floatValue = 0f;

                SerializedProperty mix = segment.FindPropertyRelative(nameof(WaveSegment.Mix));
                int used = 0;
                for (int e = 0; e < enemies.Length; e++)
                {
                    used += rows[r, 5 + e] > 0f ? 1 : 0;
                }

                mix.arraySize = used;
                int slot = 0;
                for (int e = 0; e < enemies.Length; e++)
                {
                    if (rows[r, 5 + e] <= 0f)
                    {
                        continue;
                    }

                    SerializedProperty entry = mix.GetArrayElementAtIndex(slot++);
                    entry.FindPropertyRelative(nameof(WaveMixEntry.Enemy)).objectReferenceValue = enemies[e];
                    entry.FindPropertyRelative(nameof(WaveMixEntry.Weight)).floatValue = rows[r, 5 + e];
                }
            }

            so.FindProperty("events").arraySize = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
            return table;
        }

        private static LevelDefinition CreateLevel(ObstacleGrid grid, WaveTable waves)
        {
            var level = LoadOrCreate<LevelDefinition>(DataRoot + "/Levels/KidsRoom.asset", out bool created);
            if (!created)
            {
                return level;
            }

            var so = new SerializedObject(level);
            SetIdentity(so, "level.kids_room", "Kid's Room", "Carpet city, block towers and the bed mountains.");
            Set(so, "order", 0);
            Set(so, "sceneName", LevelSetup.KidsRoomSceneName);
            Set(so, "obstacleGrid", grid);
            Set(so, "waveTable", waves);
            Set(so, "boss", null);
            Set(so, "spawnRingMin", 14f);
            Set(so, "spawnRingMax", 18f);
            Set(so, "recycleDistance", 30f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return level;
        }
    }
}
