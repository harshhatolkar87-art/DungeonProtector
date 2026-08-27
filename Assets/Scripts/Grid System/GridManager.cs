using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GridSystem
{
    /// <summary>
    /// Core grid controller.
    ///  - Grid Modifiers: width, height, cell size, origin.
    ///  - Layer Definitions: list of GridLayerDefinition assets (Ground/River/Lava/Cliff/...),
    ///    each pointing at your own prefab.
    ///  - Generates the grid (one prefab instance per cell) and lets you
    ///    change an individual cell's layer at runtime or in the Editor
    ///    (via the custom inspector / scene-view paint tool).
    /// </summary>
    [ExecuteAlways]
    public class GridManager : MonoBehaviour
    {
        [Header("Grid Modifiers")]
        [Min(1)] public int width = 10;
        [Min(1)] public int height = 10;
        [Min(0.01f)] public float cellSize = 1f;
        public Vector3 gridOrigin = Vector3.zero;

        [Header("Elevation (Rise & Fall)")]
        [Tooltip("World-space height of ONE elevation step. A cell at elevation 2 sits this many units x2 above elevation 0.")]
        [Min(0.01f)] public float heightStep = 1f;
        [Tooltip("Lowest elevation level a cell is allowed to sink to.")]
        public int minElevation = -5;
        [Tooltip("Highest elevation level a cell is allowed to rise to.")]
        public int maxElevation = 5;

        [Header("Tile Alignment")]
        [Tooltip("Enable if your tile/object prefabs are pivoted at their CENTER (the default for Unity's Cube/Plane/Quad, and most modeling tools). Disable if your prefabs are pivoted at a corner instead. This only affects where spawned visuals are positioned within their cell - grid math and coordinates are unaffected either way.")]
        public bool tilePivotIsCenter = true;

        [Header("Layer Definitions")]
        [Tooltip("One entry per GridLayerType you want to use. Assign your own prefab on each.")]
        public List<GridLayerDefinition> layerDefinitions = new List<GridLayerDefinition>();
        public GridLayerType defaultLayer = GridLayerType.Ground;

        [Header("Hierarchy")]
        [Tooltip("Parent transform that spawned cell instances are placed under. Auto-created if left empty.")]
        public Transform gridParent;

        [Header("Runtime Interaction")]
        [Tooltip("If a spawned cell prefab has no Collider anywhere on it, add a BoxCollider fitted to its visuals automatically. Needed for runtime systems (e.g. cursor highlighting, click-to-select) that use Physics.Raycast to detect cells.")]
        public bool autoAddCollider = true;

        [SerializeField, HideInInspector]
        private List<GridCellData> cellList = new List<GridCellData>();

        private Dictionary<Vector2Int, GridCellData> cellLookup;

        public IReadOnlyList<GridCellData> Cells => cellList;

        private void OnEnable()
        {
            RebuildLookup();
        }

        public void RebuildLookup()
        {
            cellLookup = new Dictionary<Vector2Int, GridCellData>();
            foreach (var cell in cellList)
            {
                cellLookup[new Vector2Int(cell.x, cell.z)] = cell;
            }
        }

        public bool IsInsideGrid(int x, int z)
        {
            return x >= 0 && x < width && z >= 0 && z < height;
        }

        public GridCellData GetCell(int x, int z)
        {
            if (cellLookup == null) RebuildLookup();
            cellLookup.TryGetValue(new Vector2Int(x, z), out var cell);
            return cell;
        }

        /// <summary>Flat (elevation 0) world position for a grid coordinate.</summary>
        public Vector3 GetWorldPosition(int x, int z)
        {
            return gridOrigin + new Vector3(x * cellSize, 0f, z * cellSize);
        }

        /// <summary>World position for a grid coordinate at a specific elevation level.</summary>
        public Vector3 GetWorldPosition(int x, int z, int elevation)
        {
            Vector3 flat = GetWorldPosition(x, z);
            return flat + Vector3.up * (elevation * heightStep);
        }

        /// <summary>
        /// The position a cell's CONTENTS (tile visual, or an object placed on it) should
        /// actually be spawned at - the middle of the cell footprint, not its corner.
        /// GetWorldPosition() deliberately returns the corner (used for grid-line gizmos and
        /// coordinate math); this is the one to use for anything with a center-pivoted prefab.
        /// Respects the tilePivotIsCenter setting, so it also does the right thing for
        /// corner-pivoted prefabs.
        /// </summary>
        public Vector3 GetCellCenterWorldPosition(int x, int z, int elevation)
        {
            Vector3 corner = GetWorldPosition(x, z, elevation);
            if (!tilePivotIsCenter) return corner;
            return corner + new Vector3(cellSize * 0.5f, 0f, cellSize * 0.5f);
        }

        /// <summary>
        /// The position anything STANDING on a cell (a hero, an enemy, a placed wall)
        /// should actually be positioned at: the tile's real rendered TOP SURFACE
        /// (read from its collider/renderer bounds), not the tile's center. A tile
        /// with any thickness leaves anything placed at GetCellCenterWorldPosition()
        /// clipped halfway inside it. Falls back to the cell's center position if no
        /// tile instance/bounds are available (e.g. an empty cell with no prefab).
        /// This does NOT include any offset for the standing object's own pivot -
        /// add that yourself on top if your prefab isn't pivoted at its feet.
        /// </summary>
        public Vector3 GetCellSurfaceWorldPosition(int x, int z)
        {
            var cell = GetCell(x, z);
            int elevation = cell != null ? cell.elevation : 0;
            Vector3 basePosition = GetCellCenterWorldPosition(x, z, elevation);

            if (cell != null && cell.instance != null)
            {
                var view = cell.instance.GetComponent<GridCellView>();
                if (view != null && view.TryGetWorldBounds(out Bounds bounds))
                {
                    return new Vector3(basePosition.x, bounds.max.y, basePosition.z);
                }
            }

            return basePosition;
        }

        public GridLayerDefinition GetLayerDefinition(GridLayerType type)
        {
            return layerDefinitions.Find(l => l != null && l.layerType == type);
        }

        /// <summary>
        /// Checks every layer type actually in use on this grid against the Layer
        /// Definitions list. If a cell's layer type has NO matching entry there,
        /// GetLayerDefinition() silently returns null for it - which means Walkable,
        /// MovementCost, and Placeable all quietly fall back to their permissive
        /// defaults (walkable, normal speed, placeable) for those cells instead of
        /// erroring. This makes that gap loud instead of silent. Runs automatically
        /// after Generate Grid; also available via the right-click context menu.
        /// </summary>
        [ContextMenu("Validate Layer Definitions")]
        public void ValidateLayerDefinitions()
        {
            var usedTypes = new HashSet<GridLayerType>();
            foreach (var cell in cellList)
                usedTypes.Add(cell.layerType);

            bool anyMissing = false;

            foreach (var type in usedTypes)
            {
                if (GetLayerDefinition(type) == null)
                {
                    anyMissing = true;
                    Debug.LogError(
                        $"[GridManager] '{name}': cells exist with layer type '{type}', but no GridLayerDefinition " +
                        $"in this grid's 'Layer Definitions' list has that Layer Type set. Walkable/MovementCost/Placeable " +
                        $"for those cells are silently defaulting to permissive (walkable, normal speed, placeable) - " +
                        $"add a matching entry to the list, or check for a duplicate/unassigned asset if you already made one.",
                        this);
                }
            }

            if (!anyMissing)
                Debug.Log($"[GridManager] '{name}': every layer type in use has a matching Layer Definition. OK.", this);
        }

        /// <summary>
        /// Prints the ACTUAL current Walkable/MovementCost/Placeable values this
        /// GridManager sees for every layer type in use, straight from the exact
        /// GridLayerDefinition asset GetLayerDefinition() resolves to. Use this when
        /// a setting "should" be working but isn't - it'll immediately reveal if
        /// you're editing a different/duplicate asset than the one actually assigned
        /// in this grid's Layer Definitions list.
        /// </summary>
        [ContextMenu("Debug: Log Layer Definition Values")]
        public void DebugLogLayerDefinitionValues()
        {
            // Unconditional - if you don't see even THIS line, the method isn't
            // running at all (check Console filter toggles, or that you right-clicked
            // this exact GridManager component and not a different one).
            Debug.Log($"[GridManager] '{name}': DebugLogLayerDefinitionValues() called. Cells generated: {cellList.Count}.", this);

            var usedTypes = new HashSet<GridLayerType>();
            foreach (var cell in cellList)
                usedTypes.Add(cell.layerType);

            if (usedTypes.Count == 0)
            {
                Debug.LogWarning($"[GridManager] '{name}': no cells generated yet - nothing to check. Click Generate Grid first.", this);
                return;
            }

            foreach (var type in usedTypes)
            {
                var def = GetLayerDefinition(type);

                if (def == null)
                {
                    Debug.LogWarning($"[GridManager] '{name}' - {type}: NO GridLayerDefinition found for this type at all.", this);
                    continue;
                }

                Debug.Log(
                    $"[GridManager] '{name}' - {type}: asset='{def.name}', walkable={def.walkable}, " +
                    $"movementCost={def.movementCost}, placeable={def.placeable}, " +
                    $"prefab={(def.prefab != null ? def.prefab.name : "NONE")}",
                    this);
            }
        }

        /// <summary>
        /// Builds the full grid from scratch using current width/height/defaultLayer.
        /// Destroys any previously spawned cells first.
        /// </summary>
        public void GenerateGrid()
        {
            ClearGrid();

            if (gridParent == null)
            {
                var parentGO = new GameObject("GridCells");
                parentGO.transform.SetParent(transform);
                parentGO.transform.localPosition = Vector3.zero;
                gridParent = parentGO.transform;
            }

            cellList = new List<GridCellData>(width * height);

            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    var cellData = new GridCellData { x = x, z = z, layerType = defaultLayer };
                    SpawnCellVisual(cellData);
                    cellList.Add(cellData);
                }
            }

            RebuildLookup();
            ValidateLayerDefinitions();
        }

        /// <summary>
        /// Destroys all spawned cell instances and clears grid data.
        /// </summary>
        public void ClearGrid()
        {
            if (gridParent != null)
            {
                for (int i = gridParent.childCount - 1; i >= 0; i--)
                {
                    var child = gridParent.GetChild(i).gameObject;
#if UNITY_EDITOR
                    if (!Application.isPlaying) DestroyImmediate(child);
                    else Destroy(child);
#else
                    Destroy(child);
#endif
                }
            }

            cellList.Clear();
            RebuildLookup();
        }

        /// <summary>
        /// Changes a single cell's layer (e.g. paint a River tile onto cell 3,4).
        /// Respawns that cell's visual using the new layer's prefab.
        /// </summary>
        public void SetCellLayer(int x, int z, GridLayerType newType)
        {
            var cell = GetCell(x, z);
            if (cell == null) return;
            if (cell.layerType == newType && cell.instance != null) return;

            cell.layerType = newType;
            SpawnCellVisual(cell, destroyExisting: true);
        }

        /// <summary>
        /// Sets a cell's height level directly (e.g. raise cell 3,4 to elevation 2)
        /// and repositions its spawned instance. Terrain type is unchanged.
        /// </summary>
        public void SetCellElevation(int x, int z, int elevation)
        {
            var cell = GetCell(x, z);
            if (cell == null) return;

            cell.elevation = Mathf.Clamp(elevation, minElevation, maxElevation);
            SpawnCellVisual(cell, destroyExisting: true);
        }

        /// <summary>
        /// Raises (positive delta) or lowers (negative delta) a cell by the given
        /// number of elevation steps. Use +1 / -1 for a single "sculpt" click.
        /// </summary>
        public void AdjustCellElevation(int x, int z, int delta)
        {
            var cell = GetCell(x, z);
            if (cell == null) return;

            SetCellElevation(x, z, cell.elevation + delta);
        }

        private void SpawnCellVisual(GridCellData cellData, bool destroyExisting = false)
        {
            if (destroyExisting && cellData.instance != null)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying) DestroyImmediate(cellData.instance);
                else Destroy(cellData.instance);
#else
                Destroy(cellData.instance);
#endif
            }

            var def = GetLayerDefinition(cellData.layerType);
            if (def == null || def.prefab == null)
            {
                cellData.instance = null;
                return;
            }

            var worldPos = GetCellCenterWorldPosition(cellData.x, cellData.z, cellData.elevation);
            GameObject instance;

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(def.prefab, gridParent);
                instance.transform.position = worldPos;
                instance.transform.rotation = Quaternion.identity;
            }
            else
            {
                instance = Instantiate(def.prefab, worldPos, Quaternion.identity, gridParent);
            }
#else
            instance = Instantiate(def.prefab, worldPos, Quaternion.identity, gridParent);
#endif

            instance.name = $"Cell_{cellData.x}_{cellData.z}_{cellData.layerType}";

            var view = instance.GetComponent<GridCellView>();
            if (view == null) view = instance.AddComponent<GridCellView>();
            view.Initialize(cellData.x, cellData.z, cellData.layerType, cellData.elevation, cellSize, this);
            EnsureCollider(instance);

            cellData.instance = instance;
        }

        private void EnsureCollider(GameObject instance)
        {
            if (!autoAddCollider) return;
            if (instance.GetComponentInChildren<Collider>() != null) return;

            var renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            var box = instance.AddComponent<BoxCollider>();
            box.center = instance.transform.InverseTransformPoint(bounds.center);
            box.size = bounds.size; // Axis-aligned approximation; fine for typical flat/box-ish tiles.
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 1f, 1f, 0.25f);

            for (int x = 0; x <= width; x++)
            {
                Vector3 start = gridOrigin + new Vector3(x * cellSize, 0f, 0f);
                Vector3 end = gridOrigin + new Vector3(x * cellSize, 0f, height * cellSize);
                Gizmos.DrawLine(start, end);
            }

            for (int z = 0; z <= height; z++)
            {
                Vector3 start = gridOrigin + new Vector3(0f, 0f, z * cellSize);
                Vector3 end = gridOrigin + new Vector3(width * cellSize, 0f, z * cellSize);
                Gizmos.DrawLine(start, end);
            }
        }
    }
}