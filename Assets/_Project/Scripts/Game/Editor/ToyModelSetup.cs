using System.Collections.Generic;
using Toypocalypse.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static Toypocalypse.Game.Editor.SetupUtility;

namespace Toypocalypse.Game.Editor
{
    /// <summary>
    /// Turns a toy FBX from the Blender pipeline (Art/Blender~) into a playable model: palette texture and the
    /// two shared toy materials, import settings (generic rig, named and looping clips, material remap, scale
    /// check), an Animator Controller with locomotion, action, additive and key layers, the two masks and the
    /// model prefab with rig roles and animation driver. Fills the character's empty model slot.
    /// Existing assets and import settings are kept; delete them to rebuild.
    /// </summary>
    public static class ToyModelSetup
    {
        public const string PalettePath = "Assets/_Project/Art/Palette/ToyPalette.png";
        public const string ToyMaterialFolder = "Assets/_Project/Art/Materials/Toys";

        // Blender clip names; looping ones repeat in place.
        private static readonly HashSet<string> LoopingClips = new HashSet<string> { "Idle", "Run", "MegaNailCharge", "Wound" };

        /// <summary>Bone names of a toy rig by role (the Blender toykit convention).</summary>
        public struct RigRoles
        {
            public string Hips;
            public string UpperBody;
            public string[] Jiggle;
            public string Muzzle;
            public string BuffBone;
        }

        public struct ToyModelSpec
        {
            public string Name;
            public string Folder;
            public string FbxPath;
            public float ExpectedHeight;
            public RigRoles Roles;
        }

        public static RigRoles DefaultRoles => new RigRoles
        {
            // The root carries hips and feet, so turning it turns the whole lower body with the springs.
            Hips = "root",
            UpperBody = "spine",
            Jiggle = new[] { "ear_L1", "ear_R1" },
            Muzzle = "muzzle",
            BuffBone = "key",
        };

        public static void CreateRivet(CharacterDefinition rivet)
        {
            Create(rivet, new ToyModelSpec
            {
                Name = "Rivet",
                Folder = "Assets/_Project/Art/Characters/Rivet",
                FbxPath = "Assets/_Project/Art/Characters/Rivet/Rivet.fbx",
                // Height of the Blender model with ears, in meters.
                ExpectedHeight = 2.19f,
                Roles = DefaultRoles,
            });
        }

        public static GameObject Create(CharacterDefinition character, ToyModelSpec spec)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(spec.FbxPath) == null)
            {
                Debug.LogWarning($"Toy model: '{spec.FbxPath}' not found. Run the Blender script in Art/Blender~ first.");
                return null;
            }

            Texture2D palette = ConfigurePalette();
            Material toy = ToyMaterial(ToyMaterialFolder + "/Toy.mat", palette, 0f);
            Material glow = ToyMaterial(ToyMaterialFolder + "/ToyGlow.mat", palette, 3f);
            ConfigureImport(spec, toy, glow);

            string prefabPath = $"{spec.Folder}/{spec.Name}Model.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(spec.FbxPath);
                AvatarMask upper = CreateMask($"{spec.Folder}/{spec.Name}_UpperBody.mask", model, spec.Roles, true);
                AvatarMask buff = CreateMask($"{spec.Folder}/{spec.Name}_Buff.mask", model, spec.Roles, false);
                AnimatorController controller = CreateController($"{spec.Folder}/{spec.Name}.controller", spec.FbxPath, upper, buff);
                var profile = LoadOrCreate<ToyAnimationProfile>($"{ContentSetup.DataRoot}/Characters/{spec.Name}Animation.asset");
                prefab = CreatePrefab(prefabPath, model, controller, profile, spec.Roles);
            }

            if (character != null && prefab != null)
            {
                var so = new SerializedObject(character);
                SerializedProperty slot = so.FindProperty("modelPrefab");
                if (slot.objectReferenceValue == null)
                {
                    slot.objectReferenceValue = prefab;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(character);
                }
            }

            return prefab;
        }

        // -- textures and materials -------------------------------------------------------------------------------

        /// <summary>Palette cells must stay exact: no filtering, no mipmaps, no compression.</summary>
        private static Texture2D ConfigurePalette()
        {
            if (AssetImporter.GetAtPath(PalettePath) is TextureImporter importer
                && (importer.filterMode != FilterMode.Point || importer.mipmapEnabled
                    || importer.textureCompression != TextureImporterCompression.Uncompressed))
            {
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.sRGBTexture = true;
                importer.SaveAndReimport();
            }

            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(PalettePath);
            if (palette == null)
            {
                Debug.LogWarning($"Toy model: palette '{PalettePath}' not found; materials stay untextured.");
            }

            return palette;
        }

        private static Material ToyMaterial(string path, Texture2D palette, float emission)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }

            EnsureFolder(ToyMaterialFolder);
            Shader shader = Shader.Find(LitShaderName);
            material = new Material(shader) { enableInstancing = true };
            material.SetTexture("_BaseMap", palette);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.2f);
            if (emission > 0f)
            {
                // Glow faces (eyes) light up; bloom picks up the HDR emission.
                material.EnableKeyword("_EMISSION");
                material.SetTexture("_EmissionMap", palette);
                material.SetColor("_EmissionColor", Color.white * emission);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // -- import -------------------------------------------------------------------------------------------------

        private static void ConfigureImport(ToyModelSpec spec, Material toy, Material glow)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(spec.FbxPath);
            if (importer.clipAnimations != null && importer.clipAnimations.Length > 0)
            {
                return; // already configured (maybe tuned by hand)
            }

            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Toy"), toy);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "ToyGlow"), glow);

            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            for (int i = 0; i < clips.Length; i++)
            {
                // Blender names takes "Armature|Clip"; keep the clip name.
                string clipName = clips[i].name;
                int bar = clipName.LastIndexOf('|');
                clipName = bar >= 0 ? clipName.Substring(bar + 1) : clipName;
                clips[i].name = clipName;
                clips[i].loopTime = LoopingClips.Contains(clipName);
                clips[i].loopPose = false;
            }

            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            // Scale check: the FBX unit conversion differs between exporter versions; fix it once here.
            float height = MeasureHeight(AssetDatabase.LoadAssetAtPath<GameObject>(spec.FbxPath));
            if (height > 0f && Mathf.Abs(height / spec.ExpectedHeight - 1f) > 0.2f)
            {
                importer.globalScale *= spec.ExpectedHeight / height;
                importer.SaveAndReimport();
                Debug.Log($"Toy model: '{spec.Name}' was {height:0.##} m tall; scaled to {spec.ExpectedHeight} m.");
            }
        }

        private static float MeasureHeight(GameObject model)
        {
            if (model == null)
            {
                return 0f;
            }

            var instance = Object.Instantiate(model);
            float min = float.MaxValue;
            float max = float.MinValue;
            foreach (var renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (renderer.sharedMesh == null)
                {
                    continue;
                }

                Bounds bounds = renderer.sharedMesh.bounds;
                Matrix4x4 toWorld = renderer.transform.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    var local = new Vector3(
                        (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                        (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                    float y = toWorld.MultiplyPoint3x4(local).y;
                    min = Mathf.Min(min, y);
                    max = Mathf.Max(max, y);
                }
            }

            Object.DestroyImmediate(instance);
            return max > min ? max - min : 0f;
        }

        // -- animator -----------------------------------------------------------------------------------------------

        /// <summary>Upper body: the upper-body bone and everything below it except the buff bone (wind-up key).</summary>
        private static AvatarMask CreateMask(string path, GameObject model, RigRoles roles, bool upperBody)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
            if (existing != null)
            {
                return existing;
            }

            var mask = new AvatarMask();
            mask.AddTransformPath(model.transform, true);
            for (int i = 0; i < mask.transformCount; i++)
            {
                string transformPath = mask.GetTransformPath(i);
                string[] segments = transformPath.Split('/');
                string last = segments[segments.Length - 1];
                bool active;
                if (upperBody)
                {
                    active = System.Array.IndexOf(segments, roles.UpperBody) >= 0 && last != roles.BuffBone;
                }
                else
                {
                    active = last == roles.BuffBone;
                }

                mask.SetTransformActive(i, active);
            }

            AssetDatabase.CreateAsset(mask, path);
            return mask;
        }

        private static AnimatorController CreateController(string path, string fbxPath, AvatarMask upper, AvatarMask buff)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (existing != null)
            {
                return existing;
            }

            var clips = new Dictionary<string, AnimationClip>();
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    clips[clip.name] = clip;
                }
            }

            var defaults = ScriptableObject.CreateInstance<ToyAnimationProfile>();
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter(defaults.MoveSpeedParameter, AnimatorControllerParameterType.Float);
            controller.AddParameter(defaults.RunRateParameter, AnimatorControllerParameterType.Float);
            controller.AddParameter(defaults.AttackTrigger, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(defaults.Ability1Trigger, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(defaults.UltimateTrigger, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(defaults.HitTrigger, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(defaults.ChargingBool, AnimatorControllerParameterType.Bool);
            controller.AddParameter(defaults.DeadBool, AnimatorControllerParameterType.Bool);
            SetRunRateDefault(controller, defaults.RunRateParameter);

            // Layer 0: locomotion and death.
            AnimatorStateMachine locomotion = controller.layers[0].stateMachine;
            AnimatorState idle = locomotion.AddState("Idle");
            idle.motion = Clip(clips, "Idle");
            AnimatorState run = locomotion.AddState("Run");
            run.motion = Clip(clips, "Run");
            run.speedParameterActive = true;
            run.speedParameter = defaults.RunRateParameter;
            AnimatorState death = locomotion.AddState("Death");
            death.motion = Clip(clips, "Death");
            locomotion.defaultState = idle;
            Transition(idle.AddTransition(run), 0.1f).AddCondition(AnimatorConditionMode.Greater, 0.01f, defaults.MoveSpeedParameter);
            Transition(run.AddTransition(idle), 0.15f).AddCondition(AnimatorConditionMode.Less, 0.01f, defaults.MoveSpeedParameter);
            AnimatorStateTransition toDeath = Transition(locomotion.AddAnyStateTransition(death), 0.05f);
            toDeath.canTransitionToSelf = false;
            toDeath.AddCondition(AnimatorConditionMode.If, 0f, defaults.DeadBool);
            Transition(death.AddTransition(idle), 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0f, defaults.DeadBool);

            // Layer 1: ability poses override the upper body. Write defaults off, so the empty state leaves the
            // locomotion visible.
            AnimatorStateMachine actions = AddLayer(controller, "Actions", upper, AnimatorLayerBlendingMode.Override, 1f);
            AnimatorState actionsIdle = EmptyState(actions);
            AnimatorState earRockets = ClipState(actions, clips, "EarRockets");
            AnimatorState charge = ClipState(actions, clips, "MegaNailCharge");
            AnimatorState fire = ClipState(actions, clips, "MegaNailFire");
            Transition(actions.AddAnyStateTransition(earRockets), 0.05f).AddCondition(AnimatorConditionMode.If, 0f, defaults.Ability1Trigger);
            AnimatorStateTransition toCharge = Transition(actions.AddAnyStateTransition(charge), 0.08f);
            toCharge.canTransitionToSelf = false;
            toCharge.AddCondition(AnimatorConditionMode.If, 0f, defaults.ChargingBool);
            Transition(actions.AddAnyStateTransition(fire), 0.03f).AddCondition(AnimatorConditionMode.If, 0f, defaults.UltimateTrigger);
            ExitAtEnd(earRockets, actionsIdle, 0.15f);
            ExitAtEnd(fire, actionsIdle, 0.2f);
            Transition(charge.AddTransition(actionsIdle), 0.1f).AddCondition(AnimatorConditionMode.IfNot, 0f, defaults.ChargingBool);

            // Layer 2: recoil and hit reactions are added on top of whatever the body does.
            AnimatorStateMachine additive = AddLayer(controller, "Additive", null, AnimatorLayerBlendingMode.Additive, 1f);
            AnimatorState additiveIdle = EmptyState(additive);
            AnimatorState shoot = ClipState(additive, clips, "Shoot");
            AnimatorState hit = ClipState(additive, clips, "Hit");
            Transition(additive.AddAnyStateTransition(shoot), 0.02f).AddCondition(AnimatorConditionMode.If, 0f, defaults.AttackTrigger);
            Transition(additive.AddAnyStateTransition(hit), 0.02f).AddCondition(AnimatorConditionMode.If, 0f, defaults.HitTrigger);
            ExitAtEnd(shoot, additiveIdle, 0.05f);
            ExitAtEnd(hit, additiveIdle, 0.05f);

            // Layer 3: the buff spins the wind-up key fast; the driver fades the layer weight.
            AnimatorStateMachine buffLayer = AddLayer(controller, defaults.BuffLayer, buff, AnimatorLayerBlendingMode.Override, 0f);
            AnimatorState wound = ClipState(buffLayer, clips, "Wound");
            buffLayer.defaultState = wound;

            Object.DestroyImmediate(defaults);
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void SetRunRateDefault(AnimatorController controller, string parameter)
        {
            AnimatorControllerParameter[] parameters = controller.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].name == parameter)
                {
                    parameters[i].defaultFloat = 1f;
                }
            }

            controller.parameters = parameters;
        }

        private static AnimatorStateMachine AddLayer(AnimatorController controller, string name, AvatarMask mask,
            AnimatorLayerBlendingMode blending, float weight)
        {
            controller.AddLayer(name);
            AnimatorControllerLayer[] layers = controller.layers;
            int index = layers.Length - 1;
            layers[index].avatarMask = mask;
            layers[index].blendingMode = blending;
            layers[index].defaultWeight = weight;
            controller.layers = layers;
            return controller.layers[index].stateMachine;
        }

        private static AnimatorState EmptyState(AnimatorStateMachine machine)
        {
            AnimatorState state = machine.AddState("Empty");
            state.writeDefaultValues = false;
            machine.defaultState = state;
            return state;
        }

        private static AnimatorState ClipState(AnimatorStateMachine machine, Dictionary<string, AnimationClip> clips, string clip)
        {
            AnimatorState state = machine.AddState(clip);
            state.motion = Clip(clips, clip);
            state.writeDefaultValues = false;
            return state;
        }

        private static AnimationClip Clip(Dictionary<string, AnimationClip> clips, string name)
        {
            if (clips.TryGetValue(name, out AnimationClip clip))
            {
                return clip;
            }

            Debug.LogWarning($"Toy model: clip '{name}' is missing in the FBX.");
            return null;
        }

        private static AnimatorStateTransition Transition(AnimatorStateTransition transition, float duration)
        {
            transition.hasExitTime = false;
            transition.duration = duration;
            transition.hasFixedDuration = true;
            return transition;
        }

        private static void ExitAtEnd(AnimatorState from, AnimatorState to, float duration)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = true;
            transition.exitTime = 1f;
            transition.duration = duration;
            transition.hasFixedDuration = true;
        }

        // -- prefab -------------------------------------------------------------------------------------------------

        private static GameObject CreatePrefab(string path, GameObject model, AnimatorController controller,
            ToyAnimationProfile profile, RigRoles roles)
        {
            var root = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path));
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            var animator = instance.GetComponent<Animator>();
            if (animator == null)
            {
                animator = instance.AddComponent<Animator>();
            }

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            Transform muzzle = FindDeep(instance.transform, roles.Muzzle);
            FaceForward(root.transform, instance.transform, muzzle);

            var jiggle = new List<Transform>();
            foreach (string bone in roles.Jiggle)
            {
                Transform found = FindDeep(instance.transform, bone);
                if (found != null)
                {
                    jiggle.Add(found);
                }
            }

            var rig = root.AddComponent<ToyRig>();
            rig.EditorSetup(animator, FindDeep(instance.transform, roles.Hips), FindDeep(instance.transform, roles.UpperBody),
                jiggle.ToArray(), muzzle);
            var driver = root.AddComponent<ToyAnimationDriver>();
            driver.EditorSetup(rig, profile);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// The game expects models to look along +Z. Turns the imported model so its weapon points there, whatever
        /// axis conversion the FBX went through.
        /// </summary>
        private static void FaceForward(Transform root, Transform model, Transform muzzle)
        {
            if (muzzle == null)
            {
                Debug.LogWarning("Toy model: no muzzle bone; cannot check which way the model faces.");
                return;
            }

            // Only quarter turns: the gun sits a little off center, which is not a reason to turn the model.
            Vector3 local = root.InverseTransformPoint(muzzle.position);
            float yaw = Mathf.Round(-Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg / 90f) * 90f;
            if (Mathf.Abs(yaw) > 1f)
            {
                model.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            if (parent.name == name)
            {
                return parent;
            }

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindDeep(parent.GetChild(i), name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
