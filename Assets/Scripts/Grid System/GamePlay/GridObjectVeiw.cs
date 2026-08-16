using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Auto-added to every spawned Wall/Trap/Spell/Hero instance so it knows
    /// which GridManager it belongs to, its own grid coordinates, and which
    /// Definition spawned it. Useful for gameplay logic later - e.g. clicking
    /// a hero to check its stats, or a trap checking what's standing on its cell.
    /// </summary>
    public class GridObjectView : MonoBehaviour
    {
        [SerializeField] private GridManager ownerGrid;
        [SerializeField] private int gridX;
        [SerializeField] private int gridZ;
        [SerializeField] private GridObjectDefinition definition;

        public GridManager OwnerGrid => ownerGrid;
        public int GridX => gridX;
        public int GridZ => gridZ;
        public GridObjectDefinition Definition => definition;

        public void Initialize(GridManager ownerGrid, int x, int z, GridObjectDefinition definition)
        {
            this.ownerGrid = ownerGrid;
            gridX = x;
            gridZ = z;
            this.definition = definition;
        }
    }
}