using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Handles placing and removing gameplay objects (walls, traps, spells, heroes)
    /// on top of grid cells at runtime. Supports multiple GridManager instances at
    /// once (e.g. separate chunks/rooms/battle maps in the same scene) - every
    /// placement/lookup is keyed by (grid, x, z), not just (x, z), since coordinates
    /// alone are ambiguous once more than one grid exists.
    /// </summary>
    public class GridObjectManager : MonoBehaviour
    {
        [Header("Grids")]
        [Tooltip("Every GridManager objects can be placed on. Add one entry per grid/chunk in your scene.")]
        public GridManager[] grids;

        [Header("Cursor Raycast")]
        [Tooltip("Only colliders on these layers count as grid cells. Leave as Everything if your tiles aren't on a dedicated layer.")]
        public LayerMask gridLayerMask = ~0;
        public float maxRayDistance = 500f;

        [SerializeField, HideInInspector]
        private List<PlacedObjectData> placedList = new List<PlacedObjectData>();

        private Dictionary<(GridManager, Vector2Int), PlacedObjectData> placedLookup;

        public IReadOnlyList<PlacedObjectData> PlacedObjects => placedList;

        private void Awake()
        {
            RebuildLookup();
        }

        private void RebuildLookup()
        {
            placedLookup = new Dictionary<(GridManager, Vector2Int), PlacedObjectData>();
            foreach (var data in placedList)
            {
                if (data.grid == null) continue;
                placedLookup[(data.grid, new Vector2Int(data.x, data.z))] = data;
            }
        }

        public bool IsCellOccupied(GridManager grid, int x, int z)
        {
            return GetObjectAt(grid, x, z) != null;
        }

        public PlacedObjectData GetObjectAt(GridManager grid, int x, int z)
        {
            if (placedLookup == null) RebuildLookup();
            placedLookup.TryGetValue((grid, new Vector2Int(x, z)), out var data);
            return data;
        }

        /// <summary>
        /// Attempts to place a Wall/Trap/Spell/Hero (or any GridObjectDefinition) on a
        /// specific grid's cell. Fails if that grid/cell doesn't exist, or the cell is
        /// already occupied by something blocking.
        /// </summary>
        public bool TryPlaceObject(GridManager grid, int x, int z, GridObjectDefinition definition)
        {
            if (grid == null || definition == null || definition.prefab == null)
                return false;

            if (!grid.IsInsideGrid(x, z))
                return false;

            var terrainCell = grid.GetCell(x, z);
            if (terrainCell == null)
                return false;

            var existing = GetObjectAt(grid, x, z);
            if (existing != null && (existing.definition == null || existing.definition.blocksCellForOtherObjects))
                return false;

            Vector3 worldPos = grid.GetWorldPosition(x, z, terrainCell.elevation) + Vector3.up * definition.heightOffset;

            GameObject instance = Instantiate(definition.prefab, worldPos, Quaternion.identity, transform);
            instance.name = $"{definition.ObjectType}_{grid.name}_{x}_{z}";

            var view = instance.GetComponent<GridObjectView>();
            if (view == null) view = instance.AddComponent<GridObjectView>();
            view.Initialize(grid, x, z, definition);

            var placed = new PlacedObjectData { grid = grid, x = x, z = z, definition = definition, instance = instance };
            placedList.Add(placed);
            placedLookup[(grid, new Vector2Int(x, z))] = placed;

            if (definition.autoRemoveAfterSeconds > 0f)
                StartCoroutine(AutoRemoveAfterDelay(grid, x, z, definition.autoRemoveAfterSeconds));

            return true;
        }

        /// <summary>Removes whatever object is on this grid's cell, if any.</summary>
        public bool RemoveObjectAt(GridManager grid, int x, int z)
        {
            var data = GetObjectAt(grid, x, z);
            if (data == null) return false;

            if (data.instance != null) Destroy(data.instance);

            placedList.Remove(data);
            placedLookup.Remove((grid, new Vector2Int(x, z)));
            return true;
        }

        private IEnumerator AutoRemoveAfterDelay(GridManager grid, int x, int z, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            RemoveObjectAt(grid, x, z);
        }

        /// <summary>
        /// Finds which grid + cell a world-space ray (e.g. from Camera.ScreenPointToRay on
        /// the mouse) is currently pointing at. Uses Physics.Raycast against cell colliders
        /// (GridManager adds these automatically via its "Auto Add Collider" setting), so it
        /// works across as many grids as are in the scene without iterating them manually -
        /// each cell already knows which GridManager it belongs to.
        /// </summary>
        public bool TryGetCellUnderRay(Ray ray, out GridManager hitGrid, out int x, out int z)
        {
            hitGrid = null;
            x = 0;
            z = 0;

            if (!Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, gridLayerMask))
                return false;

            var view = hit.collider.GetComponentInParent<GridCellView>();
            if (view == null || view.OwnerGrid == null)
                return false;

            // If a grids list was assigned, only accept hits on one of those grids -
            // leave it empty to allow any GridManager found in the scene.
            if (grids != null && grids.Length > 0 && System.Array.IndexOf(grids, view.OwnerGrid) < 0)
                return false;

            hitGrid = view.OwnerGrid;
            x = view.GridX;
            z = view.GridZ;
            return true;
        }
    }
}