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
        [SerializeField] private int gridX;
        [SerializeField] private int gridZ;
        [SerializeField] private int elevation;
        [SerializeField] private GridLayerType layerType;
        [SerializeField] private float cellSize;
        [SerializeField] private GridManager ownerGrid;

        public int GridX => gridX;
        public int GridZ => gridZ;
        public int Elevation => elevation;
        public GridLayerType LayerType => layerType;
        public float CellSize => cellSize;
        public GridManager OwnerGrid => ownerGrid;

        public void Initialize(int x, int z, GridLayerType type, int elevation, float cellSize, GridManager ownerGrid)
        {
            gridX = x;
            gridZ = z;
            layerType = type;
            this.elevation = elevation;
            this.cellSize = cellSize;
            this.ownerGrid = ownerGrid;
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