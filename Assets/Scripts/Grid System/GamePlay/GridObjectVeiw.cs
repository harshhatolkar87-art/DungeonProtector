using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Auto-added to every spawned Wall/Trap/Spell/Hero instance so it knows
    /// its own grid coordinates and which Definition spawned it. Useful for
    /// gameplay logic later - e.g. clicking a hero to check its stats, or a
    /// trap checking what's standing on its own cell.
    /// </summary>
    public class GridObjectView : MonoBehaviour
    {
        public int GridX { get; private set; }
        public int GridZ { get; private set; }
        public GridObjectDefinition Definition { get; private set; }

        public void Initialize(int x, int z, GridObjectDefinition definition)
        {
            GridX = x;
            GridZ = z;
            Definition = definition;
        }
    }
}