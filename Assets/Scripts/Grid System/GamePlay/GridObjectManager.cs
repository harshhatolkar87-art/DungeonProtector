using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Handles placing and removing gameplay objects (walls, traps, spells, heroes)
    /// on top of a GridManager's cells at runtime. Put this on a GameObject in your
    /// scene alongside your GridManager and assign it in the inspector.
    /// </summary>
    public class GridObjectManager : MonoBehaviour
    {
        [Tooltip("The GridManager this object manager places things on top of.")]
        public GridManager grid;

        [SerializeField, HideInInspector]
        private List<PlacedObjectData> placedList = new List<PlacedObjectData>();

        private Dictionary<Vector2Int, PlacedObjectData> placedLookup;

        public IReadOnlyList<PlacedObjectData> PlacedObjects => placedList;

        private void Awake()
        {
            RebuildLookup();
        }

        private void RebuildLookup()
        {
            placedLookup = new Dictionary<Vector2Int, PlacedObjectData>();
            foreach (var data in placedList)
            {
                placedLookup[new Vector2Int(data.x, data.z)] = data;
            }
        }

        public bool IsCellOccupied(int x, int z)
        {
            return GetObjectAt(x, z) != null;
        }

        public PlacedObjectData GetObjectAt(int x, int z)
        {
            if (placedLookup == null) RebuildLookup();
            placedLookup.TryGetValue(new Vector2Int(x, z), out var data);
            return data;
        }

        /// <summary>
        /// Attempts to place a Wall/Trap/Spell/Hero (or any GridObjectDefinition) on a cell.
        /// Fails if the cell doesn't exist, or is already occupied by something blocking.
        /// </summary>
        public bool TryPlaceObject(int x, int z, GridObjectDefinition definition)
        {
            if (grid == null || definition == null || definition.prefab == null)
                return false;

            if (!grid.IsInsideGrid(x, z))
                return false;

            var terrainCell = grid.GetCell(x, z);
            if (terrainCell == null)
                return false;

            var existing = GetObjectAt(x, z);
            if (existing != null && (existing.definition == null || existing.definition.blocksCellForOtherObjects))
                return false;

            Vector3 worldPos = grid.GetWorldPosition(x, z, terrainCell.elevation) + Vector3.up * definition.heightOffset;

            GameObject instance = Instantiate(definition.prefab, worldPos, Quaternion.identity, transform);
            instance.name = $"{definition.ObjectType}_{x}_{z}";

            var view = instance.GetComponent<GridObjectView>();
            if (view == null) view = instance.AddComponent<GridObjectView>();
            view.Initialize(x, z, definition);

            var placed = new PlacedObjectData { x = x, z = z, definition = definition, instance = instance };
            placedList.Add(placed);
            placedLookup[new Vector2Int(x, z)] = placed;

            if (definition.autoRemoveAfterSeconds > 0f)
                StartCoroutine(AutoRemoveAfterDelay(x, z, definition.autoRemoveAfterSeconds));

            return true;
        }

        /// <summary>Removes whatever object is on this cell, if any.</summary>
        public bool RemoveObjectAt(int x, int z)
        {
            var data = GetObjectAt(x, z);
            if (data == null) return false;

            if (data.instance != null) Destroy(data.instance);

            placedList.Remove(data);
            placedLookup.Remove(new Vector2Int(x, z));
            return true;
        }

        private IEnumerator AutoRemoveAfterDelay(int x, int z, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            RemoveObjectAt(x, z);
        }

        /// <summary>
        /// Finds which grid cell a world-space ray (e.g. from Camera.ScreenPointToRay
        /// on the mouse position) is currently pointing at, by testing against the
        /// terrain tiles' real visual bounds. Works at any elevation/camera angle and
        /// doesn't require your terrain prefabs to have colliders.
        /// </summary>
        public bool TryGetCellUnderRay(Ray ray, out int x, out int z)
        {
            x = 0;
            z = 0;

            if (grid == null) return false;

            GridCellData best = null;
            float bestDistance = float.MaxValue;

            foreach (var cell in grid.Cells)
            {
                if (cell.instance == null) continue;

                var view = cell.instance.GetComponent<GridCellView>();
                if (view == null || !view.TryGetWorldBounds(out Bounds bounds))
                    continue;

                if (bounds.IntersectRay(ray, out float distance) && distance < bestDistance)
                {
                    bestDistance = distance;
                    best = cell;
                }
            }

            if (best == null) return false;

            x = best.x;
            z = best.z;
            return true;
        }
    }
}