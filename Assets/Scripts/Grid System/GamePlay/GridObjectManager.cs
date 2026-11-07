
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GridSystem
{
    public class GridObjectManager : MonoBehaviour
    {
        [Header("Grids")]
        [Tooltip("Every GridManager objects can be placed on. Add one entry per grid/chunk in your scene.")]
        public GridManager[] grids;

        [Header("Cursor Raycast")]
        [Tooltip("Only colliders on these layers count as grid cells. Leave as Everything if your tiles aren't on a dedicated layer.")]
        public LayerMask gridLayerMask = ~0;
        public float maxRayDistance = 500f;

        [Header("Resources")]
        [Tooltip("Resource manager used to check and charge placement costs.")]
        public LevelResourceManager resourceManager;

        [Header("Debug")]
        [Tooltip("Logs exactly why a placement or raycast failed. Turn this on while troubleshooting, off once things work.")]
        public bool debugLogging = true;

        [SerializeField, HideInInspector]
        private List<PlacedObjectData> placedList = new List<PlacedObjectData>();

        private Dictionary<(GridManager, Vector2Int), PlacedObjectData> placedLookup;

        public IReadOnlyList<PlacedObjectData> PlacedObjects => placedList;

        private void Awake()
        {
            RebuildLookup();

            if (resourceManager == null)
                resourceManager = FindObjectOfType<LevelResourceManager>();

            if (resourceManager == null)
            {
                Debug.LogWarning(
                    "[GridObjectManager] No LevelResourceManager found. " +
                    "Objects with a cost greater than zero cannot be placed.",
                    this
                );
            }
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

        public IEnumerable<PlacedObjectData> GetObjectsOfType(GridObjectType type)
        {
            foreach (var data in placedList)
            {
                if (data.definition != null && data.definition.ObjectType == type)
                    yield return data;
            }
        }

        public bool TryFindNearestObjectOfType(
            GridObjectType type,
            Vector3 fromPosition,
            float maxDistance,
            out PlacedObjectData nearest)
        {
            nearest = null;
            float bestDistanceSqr = maxDistance * maxDistance;

            foreach (var data in GetObjectsOfType(type))
            {
                if (data.instance == null) continue;

                float distanceSqr =
                    (data.instance.transform.position - fromPosition).sqrMagnitude;

                if (distanceSqr <= bestDistanceSqr)
                {
                    bestDistanceSqr = distanceSqr;
                    nearest = data;
                }
            }

            return nearest != null;
        }

        public PlacedObjectData GetObjectAt(GridManager grid, int x, int z)
        {
            if (placedLookup == null)
                RebuildLookup();

            placedLookup.TryGetValue((grid, new Vector2Int(x, z)), out var data);

            return data;
        }

        public bool TryPlaceObject(
            GridManager grid,
            int x,
            int z,
            GridObjectDefinition definition)
        {
            if (grid == null)
            {
                if (debugLogging)
                    Debug.LogWarning("[GridObjectManager] Placement failed: grid is null.");

                return false;
            }

            if (definition == null)
            {
                if (debugLogging)
                    Debug.LogWarning("[GridObjectManager] Placement failed: definition is null (nothing selected/assigned?).");

                return false;
            }

            if (definition.prefab == null)
            {
                if (debugLogging)
                    Debug.LogWarning($"[GridObjectManager] Placement failed: '{definition.name}' has no Prefab assigned.");

                return false;
            }

            if (!grid.IsInsideGrid(x, z))
            {
                if (debugLogging)
                    Debug.LogWarning($"[GridObjectManager] Placement failed: ({x},{z}) is outside grid '{grid.name}' (width {grid.width}, height {grid.height}).");

                return false;
            }

            var terrainCell = grid.GetCell(x, z);

            if (terrainCell == null)
            {
                if (debugLogging)
                    Debug.LogWarning($"[GridObjectManager] Placement failed: no terrain cell data at ({x},{z}) on '{grid.name}'. Did you click 'Generate Grid' on this GridManager?");

                return false;
            }

            var terrainLayerDef = grid.GetLayerDefinition(terrainCell.layerType);

            if (terrainLayerDef != null && !terrainLayerDef.placeable)
            {
                if (debugLogging)
                    Debug.LogWarning($"[GridObjectManager] Placement failed: terrain layer '{terrainCell.layerType}' at ({x},{z}) on '{grid.name}' is marked not placeable.");

                return false;
            }

            var existing = GetObjectAt(grid, x, z);

            if (existing != null &&
                (existing.definition == null || existing.definition.blocksCellForOtherObjects))
            {
                if (debugLogging)
                    Debug.LogWarning($"[GridObjectManager] Placement failed: ({x},{z}) on '{grid.name}' is already occupied by '{existing.definition?.name}'.");

                return false;
            }

            // Check affordability before creating the object.
            // Spells use mana; other objects use gold.
            int requiredCost = definition is SpellDefinition spell
                ? Mathf.Max(0, spell.manaCost)
                : Mathf.Max(0, definition.goldCost);

            if (resourceManager == null)
            {
                if (requiredCost > 0)
                {
                    if (debugLogging)
                    {
                        Debug.LogWarning(
                            $"[GridObjectManager] Cannot place '{definition.name}': " +
                            "no LevelResourceManager is assigned or found.",
                            this
                        );
                    }

                    return false;
                }
            }
            else if (!resourceManager.CanAfford(definition))
            {
                if (debugLogging)
                {
                    string resourceName =
                        definition is SpellDefinition ? "mana" : "gold";

                    Debug.LogWarning(
                        $"[GridObjectManager] Cannot place '{definition.name}': " +
                        $"not enough {resourceName}. Required: {requiredCost}.",
                        this
                    );
                }

                return false;
            }

            Vector3 worldPos =
                grid.GetCellSurfaceWorldPosition(x, z) +
                Vector3.up * definition.heightOffset;

            GameObject instance =
                Instantiate(definition.prefab, worldPos, Quaternion.identity, transform);

            instance.name = $"{definition.ObjectType}_{grid.name}_{x}_{z}";

            var view = instance.GetComponent<GridObjectView>();

            if (view == null)
                view = instance.AddComponent<GridObjectView>();

            view.Initialize(grid, x, z, definition);

            var placed = new PlacedObjectData
            {
                grid = grid,
                x = x,
                z = z,
                definition = definition,
                instance = instance
            };

            placedList.Add(placed);
            placedLookup[(grid, new Vector2Int(x, z))] = placed;

            // Charge only after the object has been created and registered.
            // If spending unexpectedly fails, remove the new object and reject placement.
            if (resourceManager != null &&
                !resourceManager.TrySpendForObject(definition))
            {
                RemoveObjectAt(grid, x, z);

                if (debugLogging)
                {
                    Debug.LogWarning(
                        $"[GridObjectManager] Placement of '{definition.name}' " +
                        "was cancelled because its cost could not be paid.",
                        this
                    );
                }

                return false;
            }

            if (debugLogging)
                Debug.Log($"[GridObjectManager] Placed '{definition.name}' at ({x},{z}) on '{grid.name}'.");

            // Activate spells immediately after successful placement.
            if (definition is SpellDefinition spellDefinition)
            {
                SpellAreaDamage spellAreaDamage =
                    instance.GetComponent<SpellAreaDamage>();

                // Automatically add the behaviour if the prefab doesn't have it.
                if (spellAreaDamage == null)
                    spellAreaDamage = instance.AddComponent<SpellAreaDamage>();

                spellAreaDamage.Activate(spellDefinition);
            }

            if (definition.autoRemoveAfterSeconds > 0f)
                StartCoroutine(AutoRemoveAfterDelay(
                    grid, x, z, definition.autoRemoveAfterSeconds));

            return true;
        }

        /// <summary>
        /// Removes whatever object is on this grid's cell, if any.
        /// </summary>
        public bool RemoveObjectAt(GridManager grid, int x, int z)
        {
            var data = GetObjectAt(grid, x, z);

            if (data == null)
                return false;

            if (data.instance != null)
                Destroy(data.instance);

            placedList.Remove(data);
            placedLookup.Remove((grid, new Vector2Int(x, z)));

            return true;
        }

        /// <summary>
        /// Removes a placed object using its GameObject reference.
        /// </summary>
        public bool RemoveObject(GameObject instance)
        {
            if (instance == null)
                return false;

            foreach (var data in placedList)
            {
                if (data.instance == instance)
                {
                    return RemoveObjectAt(data.grid, data.x, data.z);
                }
            }

            return false;
        }

        private IEnumerator AutoRemoveAfterDelay(
            GridManager grid,
            int x,
            int z,
            float seconds)
        {
            yield return new WaitForSeconds(seconds);

            RemoveObjectAt(grid, x, z);
        }

        public bool TryGetCellUnderRay(
            Ray ray,
            out GridManager hitGrid,
            out int x,
            out int z)
        {
            hitGrid = null;
            x = 0;
            z = 0;

            if (!Physics.Raycast(
                ray,
                out RaycastHit hit,
                maxRayDistance,
                gridLayerMask))
            {
                if (debugLogging)
                    Debug.LogWarning("[GridObjectManager] Raycast hit nothing. Check: does the tile prefab have a Collider? Is 'Auto Add Collider' enabled on GridManager? Is the tile on a layer excluded by Grid Layer Mask?");

                return false;
            }

            var view = hit.collider.GetComponentInParent<GridCellView>();

            if (view == null)
            {
                if (debugLogging)
                    Debug.LogWarning($"[GridObjectManager] Raycast hit '{hit.collider.name}' but it has no GridCellView anywhere on it or its parents - this collider isn't one of your grid's cells.");

                return false;
            }

            if (view.OwnerGrid == null)
            {
                if (debugLogging)
                    Debug.LogWarning($"[GridObjectManager] Raycast hit '{hit.collider.name}' which has a GridCellView, but its OwnerGrid is null. Try Clear Grid + Generate Grid again on that GridManager.");

                return false;
            }

            // If a grids list was assigned, only accept hits on one of those grids.
            if (grids != null &&
                grids.Length > 0 &&
                System.Array.IndexOf(grids, view.OwnerGrid) < 0)
            {
                if (debugLogging)
                    Debug.LogWarning($"[GridObjectManager] Raycast hit grid '{view.OwnerGrid.name}', but it isn't in this GridObjectManager's Grids array - add it there, or clear the array to accept any grid.");

                return false;
            }

            hitGrid = view.OwnerGrid;
            x = view.GridX;
            z = view.GridZ;

            return true;
        }
    }
}
