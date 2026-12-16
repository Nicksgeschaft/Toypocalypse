using System.Reflection;
using Toypocalypse.Player;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using static Toypocalypse.Game.Editor.SetupUtility;

namespace Toypocalypse.Game.Editor
{
    /// <summary>
    /// Builds the networked player prefab: NetworkObject, owner-authoritative NetworkTransform (x/z position and
    /// yaw only) and PlayerAvatar, with a graybox wind-up rabbit as the visual.
    /// </summary>
    public static class PlayerPrefabSetup
    {
        public const string PrefabPath = "Assets/_Project/Prefabs/Player.prefab";

        public static GameObject CreateIfMissing()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null)
            {
                return existing;
            }

            EnsureFolder("Assets/_Project/Prefabs");
            string materials = ContentSetup.MaterialRoot + "/Player";
            EnsureFolder(materials);
            Material body = LitMaterial(materials + "/RivetBody.mat", new Color(0.95f, 0.62f, 0.78f), 0.4f);
            Material accent = LitMaterial(materials + "/RivetKey.mat", new Color(1f, 0.82f, 0.3f), 0.7f);
            Material aim = LitMaterial(materials + "/AimIndicator.mat", new Color(1f, 0.95f, 0.5f), 0.1f);

            var root = new GameObject("Player");
            root.AddComponent<NetworkObject>();
            var transformSync = root.AddComponent<NetworkTransform>();
            transformSync.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            transformSync.SyncPositionY = false;
            transformSync.SyncRotAngleX = false;
            transformSync.SyncRotAngleZ = false;
            transformSync.SyncScaleX = false;
            transformSync.SyncScaleY = false;
            transformSync.SyncScaleZ = false;
            var avatar = root.AddComponent<PlayerAvatar>();

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            Primitive(PrimitiveType.Capsule, "Body", visual, new Vector3(0f, 0.7f, 0f), new Vector3(1.1f, 0.7f, 1.1f), body);
            Primitive(PrimitiveType.Sphere, "Head", visual, new Vector3(0f, 1.45f, 0.1f), new Vector3(0.75f, 0.7f, 0.7f), body);
            GameObject earLeft = Primitive(PrimitiveType.Cube, "EarLeft", visual, new Vector3(-0.2f, 2f, 0.05f), new Vector3(0.16f, 0.7f, 0.08f), body);
            earLeft.transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
            GameObject earRight = Primitive(PrimitiveType.Cube, "EarRight", visual, new Vector3(0.2f, 2f, 0.05f), new Vector3(0.16f, 0.7f, 0.08f), body);
            earRight.transform.localRotation = Quaternion.Euler(0f, 0f, -12f);
            Primitive(PrimitiveType.Cube, "WindUpKey", visual, new Vector3(0f, 0.9f, -0.65f), new Vector3(0.6f, 0.12f, 0.08f), accent);
            Primitive(PrimitiveType.Cube, "WindUpStem", visual, new Vector3(0f, 0.9f, -0.58f), new Vector3(0.08f, 0.08f, 0.2f), accent);

            var aimPivot = new GameObject("Aim").transform;
            aimPivot.SetParent(root.transform, false);
            Primitive(PrimitiveType.Cube, "Arrow", aimPivot, new Vector3(0f, 0.05f, 1.25f), new Vector3(0.14f, 0.03f, 0.7f), aim);

            avatar.EditorSetup(visual, aimPivot);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);

            AssignGlobalObjectIdHash(prefab);
            return prefab;
        }

        /// <summary>
        /// Netcode identifies prefabs by a hash it creates in NetworkObject.OnValidate. Prefabs saved from code
        /// may not have been validated yet, so run it once explicitly.
        /// </summary>
        private static void AssignGlobalObjectIdHash(GameObject prefab)
        {
            var networkObject = prefab.GetComponent<NetworkObject>();
            MethodInfo onValidate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (onValidate == null)
            {
                Debug.LogWarning("Player prefab: NetworkObject.OnValidate not found; the prefab hash is created on the next import.");
                return;
            }

            onValidate.Invoke(networkObject, null);
            EditorUtility.SetDirty(prefab);
            AssetDatabase.SaveAssets();
        }
    }
}
