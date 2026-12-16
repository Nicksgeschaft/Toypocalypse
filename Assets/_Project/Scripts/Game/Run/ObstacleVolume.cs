using Toypocalypse.Core;
using UnityEngine;

namespace Toypocalypse.Game
{
    /// <summary>Marks level geometry for the obstacle grid bake. The bounds of the renderer are rasterized.</summary>
    [DisallowMultipleComponent]
    public sealed class ObstacleVolume : MonoBehaviour
    {
        [SerializeField, Tooltip("Structure: furniture, blocks walking, projectiles pass. Barrier: blocks everything.")]
        private CellFlags kind = CellFlags.Structure;

        public CellFlags Kind => kind;

#if UNITY_EDITOR
        public void EditorSetKind(CellFlags value)
        {
            kind = value;
        }
#endif
    }
}
