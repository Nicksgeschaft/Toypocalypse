using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Toypocalypse.Game.Editor
{
    /// <summary>Small helpers for the setup tool: folders, assets, serialized fields, materials, primitive meshes.</summary>
    public static class SetupUtility
    {
        public const string InstancedShaderName = "Toypocalypse/InstancedToy";
        public const string EffectShaderName = "Toypocalypse/InstancedEffect";
        public const string LitShaderName = "Universal Render Pipeline/Lit";

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Loads the asset, or creates it and lets the caller fill it once (created = true).</summary>
        public static T LoadOrCreate<T>(string path, out bool created) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            created = asset == null;
            if (created)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }

            return asset;
        }

        public static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            return LoadOrCreate<T>(path, out _);
        }

        /// <summary>The mesh Unity uses for its primitives (1 m wide; the capsule is 2 m tall).</summary>
        public static Mesh BuiltinMesh(PrimitiveType type)
        {
            GameObject primitive = GameObject.CreatePrimitive(type);
            Mesh mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(primitive);
            return mesh;
        }

        /// <summary>Material for instanced drawing with the InstancedToy shader.</summary>
        public static Material InstancedMaterial(string path, Color color, float emission = 0f, float wobble = 0.1f)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }

            Shader shader = Shader.Find(InstancedShaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"Shader '{InstancedShaderName}' not found.");
            }

            material = new Material(shader) { enableInstancing = true };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Emission", emission);
            material.SetFloat("_WobbleAmount", wobble);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>
        /// Material for instanced particles and trails (InstancedEffect shader). Additive glows and adds up;
        /// otherwise the material is alpha blended (solid pieces like stuffing and confetti).
        /// </summary>
        public static Material EffectMaterial(string path, bool additive, float brightness, float shading)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }

            Shader shader = Shader.Find(EffectShaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"Shader '{EffectShaderName}' not found.");
            }

            material = new Material(shader) { enableInstancing = true, renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent };
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Emission", brightness);
            material.SetFloat("_Shading", shading);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>URP Lit material for level geometry and the player.</summary>
        public static Material LitMaterial(string path, Color color, float smoothness = 0.2f)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }

            Shader shader = Shader.Find(LitShaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"Shader '{LitShaderName}' not found.");
            }

            material = new Material(shader);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>Sets a serialized field by name; supports the value types the setup needs.</summary>
        public static void Set(SerializedObject target, string path, object value)
        {
            SerializedProperty property = target.FindProperty(path);
            if (property == null)
            {
                throw new ArgumentException($"{target.targetObject.GetType().Name} has no serialized field '{path}'.");
            }

            Assign(property, value);
        }

        public static void Assign(SerializedProperty property, object value)
        {
            switch (value)
            {
                case null:
                    property.objectReferenceValue = null;
                    break;
                case Object reference:
                    property.objectReferenceValue = reference;
                    break;
                case bool b:
                    property.boolValue = b;
                    break;
                case int i:
                    property.intValue = i;
                    break;
                case float f:
                    property.floatValue = f;
                    break;
                case string s:
                    property.stringValue = s;
                    break;
                case Enum e:
                    property.intValue = Convert.ToInt32(e);
                    break;
                case Vector3 v:
                    property.vector3Value = v;
                    break;
                case Color c:
                    property.colorValue = c;
                    break;
                case float[] array:
                    property.arraySize = array.Length;
                    for (int n = 0; n < array.Length; n++)
                    {
                        property.GetArrayElementAtIndex(n).floatValue = array[n];
                    }

                    break;
                default:
                    throw new ArgumentException($"Unsupported value type {value.GetType().Name} for '{property.propertyPath}'.");
            }
        }

        public static void SetIdentity(SerializedObject target, string id, string displayName, string description)
        {
            Set(target, "id", id);
            Set(target, "displayName", displayName);
            Set(target, "description", description);
        }

        public static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material, bool keepCollider = false)
        {
            GameObject primitive = GameObject.CreatePrimitive(type);
            primitive.name = name;
            primitive.transform.SetParent(parent, false);
            primitive.transform.localPosition = localPosition;
            primitive.transform.localScale = localScale;
            primitive.GetComponent<Renderer>().sharedMaterial = material;
            if (!keepCollider)
            {
                Object.DestroyImmediate(primitive.GetComponent<Collider>());
            }

            return primitive;
        }
    }
}
