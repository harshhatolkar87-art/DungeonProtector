using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Auto-added to every spawned cell prefab instance so the instance
    /// knows its own grid coordinates and layer type. Useful later for
    /// click-to-select, pathfinding lookups, gameplay logic, etc.
    /// </summary>
    public class GridCellView : MonoBehaviour
    {
        public int GridX { get; private set; }
        public int GridZ { get; private set; }
        public int Elevation { get; private set; }
        public GridLayerType LayerType { get; private set; }
        public float CellSize { get; private set; }
        public GridManager OwnerGrid { get; private set; }

        public void Initialize(int x, int z, GridLayerType type, int elevation, float cellSize, GridManager ownerGrid)
        {
            GridX = x;
            GridZ = z;
            LayerType = type;
            Elevation = elevation;
            CellSize = cellSize;
            OwnerGrid = ownerGrid;
        }

        private Renderer[] cachedRenderers;

        /// <summary>
        /// Combined world-space bounds of this cell's visuals, used by the editor
        /// paint/sculpt tool for precise, render-independent cursor picking.
        /// </summary>
        public bool TryGetWorldBounds(out Bounds bounds)
        {
            if (cachedRenderers == null || cachedRenderers.Length == 0)
                cachedRenderers = GetComponentsInChildren<Renderer>();

            if (cachedRenderers == null || cachedRenderers.Length == 0)
            {
                bounds = default;
                return false;
            }

            bounds = cachedRenderers[0].bounds;
            for (int i = 1; i < cachedRenderers.Length; i++)
                bounds.Encapsulate(cachedRenderers[i].bounds);

            return true;
        }
    }
}