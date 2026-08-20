using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Defines how a specific GridLayerType looks and behaves.
    /// Create one asset per layer via:
    /// Right-click in Project window -> Create -> Grid System -> Grid Layer Definition
    /// then assign your own prefab (ground tile, river tile, lava tile, cliff block, etc).
    /// </summary>
    [CreateAssetMenu(fileName = "New Grid Layer", menuName = "Grid System/Grid Layer Definition")]
    public class GridLayerDefinition : ScriptableObject
    {
        [Tooltip("Which layer this definition represents.")]
        public GridLayerType layerType;

        [Tooltip("Prefab instantiated on a cell painted with this layer.")]
        public GameObject prefab;

        [Header("Gameplay Properties")]
        [Tooltip("Can units walk on this layer?")]
        public bool walkable = true;

        [Tooltip("Movement cost for pathfinding (higher = more expensive to cross).")]
        public float movementCost = 1f;

        [Tooltip("Can Walls/Traps/Spells/Heroes be placed on this layer via GridObjectManager?")]
        public bool placeable = true;

        [Header("Editor")]
        [Tooltip("Color used for gizmos / editor highlighting for this layer.")]
        public Color editorColor = Color.white;
    }
}