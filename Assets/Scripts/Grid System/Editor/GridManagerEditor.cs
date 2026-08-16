using UnityEditor;
using UnityEngine;

namespace GridSystem.Editor
{
    /// <summary>
    /// Custom inspector for GridManager. Adds:
    ///  - Generate / Clear Grid buttons.
    ///  - A layer picker + "Paint Mode" toggle that lets you left-click
    ///    cells directly in the Scene view to assign a layer to them.
    /// </summary>
    [CustomEditor(typeof(GridManager))]
    public class GridManagerEditor : UnityEditor.Editor
    {
        private enum ToolMode { None, PaintTerrain, SculptHeight }

        private GridManager grid;
        private ToolMode toolMode = ToolMode.None;
        private int selectedLayerIndex;

        private void OnEnable()
        {
            grid = (GridManager)target;
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Grid Actions", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Generate Grid"))
            {
                Undo.RegisterFullObjectHierarchyUndo(grid.gameObject, "Generate Grid");
                grid.GenerateGrid();
                EditorUtility.SetDirty(grid);
            }
            if (GUILayout.Button("Clear Grid"))
            {
                Undo.RegisterFullObjectHierarchyUndo(grid.gameObject, "Clear Grid");
                grid.ClearGrid();
                EditorUtility.SetDirty(grid);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Paint Layers", EditorStyles.boldLabel);

            if (grid.layerDefinitions == null || grid.layerDefinitions.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "Add at least one Grid Layer Definition (with a prefab assigned) to paint cells.",
                    MessageType.Info);
                toolMode = ToolMode.None;
            }
            else
            {
                string[] names = new string[grid.layerDefinitions.Count];
                for (int i = 0; i < names.Length; i++)
                {
                    var def = grid.layerDefinitions[i];
                    names[i] = def != null ? def.layerType.ToString() : "(missing)";
                }

                selectedLayerIndex = Mathf.Clamp(selectedLayerIndex, 0, names.Length - 1);
                selectedLayerIndex = GUILayout.SelectionGrid(selectedLayerIndex, names, 2);

                EditorGUILayout.Space();
                EditorGUILayout.BeginHorizontal();

                bool paintOn = GUILayout.Toggle(toolMode == ToolMode.PaintTerrain, "Paint Terrain", "Button");
                if (paintOn && toolMode != ToolMode.PaintTerrain)
                {
                    toolMode = ToolMode.PaintTerrain;
                    SceneView.RepaintAll();
                }
                else if (!paintOn && toolMode == ToolMode.PaintTerrain)
                {
                    toolMode = ToolMode.None;
                }

                bool sculptOn = GUILayout.Toggle(toolMode == ToolMode.SculptHeight, "Sculpt Height", "Button");
                if (sculptOn && toolMode != ToolMode.SculptHeight)
                {
                    toolMode = ToolMode.SculptHeight;
                    SceneView.RepaintAll();
                }
                else if (!sculptOn && toolMode == ToolMode.SculptHeight)
                {
                    toolMode = ToolMode.None;
                }

                EditorGUILayout.EndHorizontal();

                if (toolMode == ToolMode.PaintTerrain)
                {
                    EditorGUILayout.HelpBox(
                        "Left-click a cell in the Scene view to paint it with the selected layer.\n" +
                        "Press Escape or toggle the tool off to stop.",
                        MessageType.Info);
                }
                else if (toolMode == ToolMode.SculptHeight)
                {
                    EditorGUILayout.HelpBox(
                        "Left-click a cell to raise it by 1 step.\n" +
                        "Shift + left-click to lower it by 1 step.\n" +
                        "Press Escape or toggle the tool off to stop.",
                        MessageType.Info);
                }
            }

            if (GUI.changed)
            {
                EditorUtility.SetDirty(grid);
            }
        }

        private void OnSceneGUI()
        {
            if (toolMode == ToolMode.None || grid.layerDefinitions == null || grid.layerDefinitions.Count == 0)
                return;

            // Make sure we get MouseMove events even when no mouse button is held,
            // so the hover highlight updates as you move the cursor around.
            if (SceneView.currentDrawingSceneView != null)
                SceneView.currentDrawingSceneView.wantsMouseMove = true;

            int controlID = GUIUtility.GetControlID(FocusType.Passive);
            Event e = Event.current;

            // Grab the mouse so orbit/pan doesn't fight with the tool while it's active.
            HandleUtility.AddDefaultControl(controlID);

            // Finds and highlights whichever cell is actually under the cursor
            // (accurate at any elevation/camera angle), and handles clicks on it.
            HandleCellInput(e);

            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                toolMode = ToolMode.None;
                e.Use();
                Repaint();
            }
        }

        private void HandleCellInput(Event e)
        {
            if (!TryGetHoveredCell(e.mousePosition, out int x, out int z, out int elevation))
                return;

            // Highlight the hovered cell at its actual (possibly raised/lowered) height.
            Vector3 cellCenter = grid.GetWorldPosition(x, z, elevation)
                                  + new Vector3(grid.cellSize * 0.5f, 0f, grid.cellSize * 0.5f);
            Handles.color = toolMode == ToolMode.SculptHeight ? Color.cyan : Color.yellow;
            Handles.DrawWireCube(cellCenter + Vector3.up * 0.05f, new Vector3(grid.cellSize, 0.05f, grid.cellSize));

            if (e.type == EventType.MouseDown && e.button == 0)
            {
                if (toolMode == ToolMode.PaintTerrain)
                {
                    var layerDef = grid.layerDefinitions[selectedLayerIndex];
                    if (layerDef != null)
                    {
                        Undo.RegisterFullObjectHierarchyUndo(grid.gameObject, "Paint Grid Cell");
                        grid.SetCellLayer(x, z, layerDef.layerType);
                        EditorUtility.SetDirty(grid);
                    }
                }
                else if (toolMode == ToolMode.SculptHeight)
                {
                    int delta = e.shift ? -1 : 1;
                    Undo.RegisterFullObjectHierarchyUndo(grid.gameObject, "Sculpt Grid Cell Height");
                    grid.AdjustCellElevation(x, z, delta);
                    EditorUtility.SetDirty(grid);
                }

                e.Use();
            }

            HandleUtility.Repaint();
        }

        /// <summary>
        /// Finds the grid cell actually under the cursor using pure ray-vs-bounds math
        /// against each spawned tile's real visual bounds. Deliberately avoids
        /// HandleUtility.PickGameObject: its internal picking buffer is only valid right
        /// after a Repaint pass, so calling it on other event types (which we must, to
        /// avoid a separate recursive-rendering error) returns stale/incorrect results.
        /// This approach is accurate on every event type and at any elevation or camera angle.
        /// </summary>
        private bool TryGetHoveredCell(Vector2 mousePosition, out int x, out int z, out int elevation)
        {
            x = 0;
            z = 0;
            elevation = 0;

            Ray ray = HandleUtility.GUIPointToWorldRay(mousePosition);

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

            if (best != null)
            {
                x = best.x;
                z = best.z;
                elevation = best.elevation;
                return true;
            }

            // Fallback: cells with no spawned instance (e.g. missing prefab) have no bounds to
            // test against, so approximate using a flat plane at base ground level instead.
            Plane plane = new Plane(Vector3.up, new Vector3(0f, grid.gridOrigin.y, 0f));
            if (!plane.Raycast(ray, out float planeDistance))
                return false;

            Vector3 hitPoint = ray.GetPoint(planeDistance);
            Vector3 local = hitPoint - grid.gridOrigin;

            x = Mathf.FloorToInt(local.x / grid.cellSize);
            z = Mathf.FloorToInt(local.z / grid.cellSize);

            if (!grid.IsInsideGrid(x, z))
                return false;

            var fallbackCell = grid.GetCell(x, z);
            elevation = fallbackCell != null ? fallbackCell.elevation : 0;
            return true;
        }
    }
}