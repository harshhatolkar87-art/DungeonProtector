using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Base data for anything that can be placed on a grid cell at runtime
    /// (walls, traps, spells, heroes...). Create one asset per specific
    /// object via the concrete subclasses (WallDefinition, TrapDefinition,
    /// SpellDefinition, HeroDefinition) - this class itself has no menu
    /// since it can't be placed directly.
    /// </summary>
    public abstract class GridObjectDefinition : ScriptableObject
    {
        /// <summary>Fixed per subclass so it can never be set to the wrong type by mistake.</summary>
        public abstract GridObjectType ObjectType { get; }

        [Header("Display")]
        public string displayName;
        public Sprite icon;

        [Header("Visual")]
        [Tooltip("Prefab spawned when this object is placed on a cell.")]
        public GameObject prefab;

        [Tooltip("Extra vertical offset applied on placement, e.g. to sit this object on top of a tall terrain tile.")]
        public float heightOffset = 0f;

        [Header("Placement Rules")]
        [Tooltip("If true, this object occupies its cell - nothing else that also blocks can be placed there until it's removed.")]
        public bool blocksCellForOtherObjects = true;

        [Tooltip("If greater than 0, this object is automatically removed this many seconds after being placed. 0 = stays until manually removed (e.g. use for temporary spell effects).")]
        public float autoRemoveAfterSeconds = 0f;

        /// <summary>
        /// Whether a placed instance of this object blocks grid pathfinding (e.g. enemy A*).
        /// False by default - only things meant to physically obstruct movement should override this true.
        /// </summary>
        public virtual bool BlocksMovement => false;
    }
}