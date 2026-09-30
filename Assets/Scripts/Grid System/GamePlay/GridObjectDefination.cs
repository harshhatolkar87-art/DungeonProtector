using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Base data for anything that can be placed on a grid cell at runtime
    /// (walls, traps, spells, heroes...).
    /// </summary>
    public abstract class GridObjectDefinition : ScriptableObject
    {
        /// <summary>
        /// Fixed per subclass so it can never be set to the wrong type by mistake.
        /// </summary>
        public abstract GridObjectType ObjectType { get; }

        [Header("Display")]
        public string displayName;
        public Sprite icon;

        [Header("Cost")]
        [Tooltip("Gold required to place/use this object.")]
        public int goldCost = 10;

        [Header("Visual")]
        [Tooltip("Prefab spawned when this object is placed.")]
        public GameObject prefab;

        [Tooltip("Extra vertical offset applied on placement.")]
        public float heightOffset = 0f;

        [Header("Placement Rules")]
        [Tooltip("If true, this object occupies its cell.")]
        public bool blocksCellForOtherObjects = true;

        [Tooltip("If greater than 0, this object is automatically removed this many seconds after being placed.")]
        public float autoRemoveAfterSeconds = 0f;

        /// <summary>
        /// Whether a placed instance of this object blocks grid pathfinding.
        /// </summary>
        public virtual bool BlocksMovement => false;
    }
}