using System.Collections.Generic;
using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// A treasure chest you place directly in the Scene view by hand (drag the prefab
    /// in, position it) - NOT through GridObjectManager/GridObjectDefinition. It figures
    /// out its own grid cell automatically from its position, and registers itself in a
    /// static list so enemy AI (or anything else) can find it.
    ///
    /// Usage from enemy AI:
    ///   var chest = TreasureChest.FindNearestOnGrid(myGrid, enemyX, enemyZ);
    ///   if (chest != null) { /* path toward chest.GridX, chest.GridZ or chest.transform.position */ }
    /// </summary>
    [ExecuteAlways]
    public class TreasureChest : MonoBehaviour
    {
        [Header("Grid")]
        [Tooltip("Which grid this chest sits on. Leave empty to auto-find the nearest GridManager in the scene.")]
        public GridManager grid;

        [Header("Loot")]
        [Tooltip("Placeholder for whatever loot data you want later.")]
        public int goldAmount = 50;

        /// <summary>This chest's cell coordinates on its grid, kept up to date automatically.</summary>
        public int GridX { get; private set; }
        public int GridZ { get; private set; }

        private static readonly List<TreasureChest> allChests = new List<TreasureChest>();

        /// <summary>Every treasure chest currently in the scene.</summary>
        public static IReadOnlyList<TreasureChest> All => allChests;

        private void OnEnable()
        {
            if (!allChests.Contains(this))
                allChests.Add(this);

            RefreshGridCoordinates();
        }

        private void OnDisable()
        {
            allChests.Remove(this);
        }

        private void OnValidate()
        {
            RefreshGridCoordinates();
        }

        /// <summary>
        /// Recalculates which cell this chest is standing on, based on its current
        /// world position. Called automatically whenever you move it in the editor.
        /// </summary>
        public void RefreshGridCoordinates()
        {
            if (grid == null)
                grid = FindNearestGrid();

            if (grid == null)
                return;

            Vector3 local = transform.position - grid.gridOrigin;
            GridX = Mathf.FloorToInt(local.x / grid.cellSize);
            GridZ = Mathf.FloorToInt(local.z / grid.cellSize);
        }

        private GridManager FindNearestGrid()
        {
#if UNITY_2023_1_OR_NEWER
            var grids = FindObjectsByType<GridManager>(FindObjectsSortMode.None);
#else
            var grids = FindObjectsOfType<GridManager>();
#endif
            GridManager closest = null;
            float bestDistance = float.MaxValue;

            foreach (var candidate in grids)
            {
                float distance = Vector3.Distance(transform.position, candidate.transform.position);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    closest = candidate;
                }
            }

            return closest;
        }

        /// <summary>
        /// Optional convenience: snaps this chest exactly onto the center of the cell
        /// it's closest to (matching that cell's elevation). Right-click the component
        /// header in the Inspector and choose this from the context menu.
        /// </summary>
        [ContextMenu("Snap To Nearest Cell")]
        public void SnapToNearestCell()
        {
            RefreshGridCoordinates();
            if (grid == null) return;

            var cell = grid.GetCell(GridX, GridZ);
            int elevation = cell != null ? cell.elevation : 0;

            transform.position = grid.GetCellCenterWorldPosition(GridX, GridZ, elevation);
        }

        /// <summary>Finds the closest chest (by grid distance) to a cell on a specific grid.</summary>
        public static TreasureChest FindNearestOnGrid(GridManager targetGrid, int x, int z)
        {
            TreasureChest nearest = null;
            int bestDistanceSqr = int.MaxValue;

            foreach (var chest in allChests)
            {
                if (chest.grid != targetGrid) continue;

                int dx = chest.GridX - x;
                int dz = chest.GridZ - z;
                int distanceSqr = dx * dx + dz * dz;

                if (distanceSqr < bestDistanceSqr)
                {
                    bestDistanceSqr = distanceSqr;
                    nearest = chest;
                }
            }

            return nearest;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, 0.4f);
        }
    }
}