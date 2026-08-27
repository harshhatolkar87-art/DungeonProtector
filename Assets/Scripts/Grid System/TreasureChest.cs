
using System.Collections.Generic;
using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Treasure chest placed manually in the scene.
    /// Automatically determines which GridManager and cell it belongs to.
    ///
    /// When looted, EnemyAI destroys this object and searches for
    /// another reachable chest.
    /// </summary>
    [ExecuteAlways]
    public class TreasureChest : MonoBehaviour
    {
        [Header("Grid")]
        [Tooltip("Grid containing this chest. Leave empty to automatically find the nearest grid.")]
        public GridManager grid;

        [Header("Loot")]
        public int goldAmount = 50;

        public int GridX { get; private set; }
        public int GridZ { get; private set; }

        private static readonly List<TreasureChest> allChests =
            new List<TreasureChest>();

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
        /// Recalculates this chest's grid and cell coordinates.
        /// </summary>
        public void RefreshGridCoordinates()
        {
            if (grid == null)
                grid = FindNearestGrid();

            if (grid == null)
                return;

            Vector3 local =
                transform.position - grid.gridOrigin;

            GridX =
                Mathf.FloorToInt(
                    local.x / grid.cellSize);

            GridZ =
                Mathf.FloorToInt(
                    local.z / grid.cellSize);
        }

        private GridManager FindNearestGrid()
        {
#if UNITY_2023_1_OR_NEWER
            GridManager[] grids =
                FindObjectsByType<GridManager>(
                    FindObjectsSortMode.None);
#else
            GridManager[] grids =
                FindObjectsOfType<GridManager>();
#endif

            GridManager closest = null;

            float bestDistance =
                float.MaxValue;

            foreach (GridManager candidate in grids)
            {
                if (candidate == null)
                    continue;

                Vector3 candidateCenter =
                    candidate.transform.position;

                float distance =
                    (transform.position -
                     candidateCenter).sqrMagnitude;

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    closest = candidate;
                }
            }

            return closest;
        }

        /// <summary>
        /// Snaps the chest to the center of its current cell.
        /// </summary>
        [ContextMenu("Snap To Nearest Cell")]
        public void SnapToNearestCell()
        {
            RefreshGridCoordinates();

            if (grid == null)
                return;

            GridCellData cell =
                grid.GetCell(
                    GridX,
                    GridZ);

            int elevation =
                cell != null
                    ? cell.elevation
                    : 0;

            transform.position =
                grid.GetCellCenterWorldPosition(
                    GridX,
                    GridZ,
                    elevation);
        }

        /// <summary>
        /// Returns the closest chest on a specific grid.
        /// </summary>
        public static TreasureChest FindNearestOnGrid(
            GridManager targetGrid,
            int x,
            int z)
        {
            TreasureChest nearest = null;

            int bestDistanceSqr =
                int.MaxValue;

            foreach (TreasureChest chest in allChests)
            {
                if (chest == null)
                    continue;

                if (chest.grid != targetGrid)
                    continue;

                int dx =
                    chest.GridX - x;

                int dz =
                    chest.GridZ - z;

                int distanceSqr =
                    dx * dx +
                    dz * dz;

                if (distanceSqr < bestDistanceSqr)
                {
                    bestDistanceSqr =
                        distanceSqr;

                    nearest =
                        chest;
                }
            }

            return nearest;
        }

        /// <summary>
        /// Loot and destroy this chest.
        /// </summary>
        public void Loot()
        {
            /*
             * Destroying the object automatically removes it
             * from allChests through OnDisable().
             */
            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                DestroyImmediate(gameObject);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color =
                Color.yellow;

            Gizmos.DrawWireSphere(
                transform.position,
                0.4f);
        }
    }
}
