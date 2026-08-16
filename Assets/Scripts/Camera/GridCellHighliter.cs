using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Highlights whichever grid cell the mouse cursor is currently over, during actual
    /// gameplay (not the Editor tool - this runs in Play mode and in builds).
    ///
    /// HOW IT WORKS:
    /// Casts a ray from the camera through the mouse cursor using Physics.Raycast, finds
    /// the GridCellView on whatever it hits, and moves a highlight object onto that cell.
    /// This means cell prefabs need a Collider on them - GridManager adds one automatically
    /// by default (see its "Auto Add Collider" setting), so this should work out of the box.
    ///
    /// Works fine across multiple GridManager chunks too - it doesn't need a grid reference
    /// at all, it just asks whatever collider it hits "are you a grid cell?".
    ///
    /// SETUP:
    ///  1. Put this script on any GameObject in your gameplay scene (e.g. a "GameplaySystems" object).
    ///  2. Optional: assign your own "Highlight Object" (a decal/quad/ring prefab instance already
    ///     placed in the scene) for a custom look. If left empty, a simple flat yellow quad is
    ///     created automatically.
    ///  3. Optional: set "Grid Layer Mask" if your tiles are on a dedicated physics layer, so the
    ///     raycast ignores everything else (units, props, UI world objects, etc).
    /// </summary>
    public class GridCellHighlighter : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Camera used to cast the cursor ray. If left empty, Camera.main is used.")]
        public Camera targetCamera;

        [Tooltip("The object shown over the hovered cell. Leave empty to auto-create a simple flat quad.")]
        public GameObject highlightObject;

        [Header("Raycast")]
        [Tooltip("Only colliders on these layers count as grid cells. Leave as Everything if your tiles aren't on a dedicated layer.")]
        public LayerMask gridLayerMask = ~0;
        public float maxRayDistance = 500f;

        [Header("Appearance")]
        [Tooltip("How far above the cell's surface the highlight sits, to avoid it flickering/z-fighting with the tile.")]
        public float heightOffset = 0.05f;

        [Tooltip("Extra offset along the X axis, in case your tile's pivot isn't centered or you just want to nudge alignment.")]
        public float offsetX = 0f;

        [Tooltip("Extra offset along the Z axis, in case your tile's pivot isn't centered or you just want to nudge alignment.")]
        public float offsetZ = 0f;

        private void Awake()
        {
            if (targetCamera == null)
                targetCamera = Camera.main;

            if (highlightObject == null)
                highlightObject = CreateDefaultHighlight();

            highlightObject.SetActive(false);
        }

        private void Update()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera == null) return;
            }

            Ray ray = targetCamera.ScreenPointToRay(Input.mousePosition);

            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, gridLayerMask))
            {
                var view = hit.collider.GetComponentInParent<GridCellView>();
                if (view != null)
                {
                    ShowHighlight(view);
                    return;
                }
            }

            HideHighlight();
        }

        /// <summary>The cell currently under the cursor, or null if none. Handy for click-to-select logic elsewhere.</summary>
        public GridCellView CurrentCell { get; private set; }

        private void ShowHighlight(GridCellView view)
        {
            CurrentCell = view;

            if (highlightObject == null) return;

            if (!highlightObject.activeSelf)
                highlightObject.SetActive(true);

            highlightObject.transform.position = view.transform.position + new Vector3(offsetX, heightOffset, offsetZ);

            float size = view.CellSize > 0f ? view.CellSize : 1f;
            highlightObject.transform.localScale = new Vector3(size, 1f, size);
        }

        private void HideHighlight()
        {
            CurrentCell = null;

            if (highlightObject != null && highlightObject.activeSelf)
                highlightObject.SetActive(false);
        }

        private GameObject CreateDefaultHighlight()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "GridCellHighlight (Auto)";

            // Don't let the highlight itself block the raycast that positions it.
            Destroy(go.GetComponent<Collider>());

            // Lay the quad flat on the ground instead of standing upright.
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.SetParent(transform, worldPositionStays: false);

            var renderer = go.GetComponent<Renderer>();
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
            if (shader != null)
            {
                var mat = new Material(shader) { color = new Color(1f, 1f, 0f, 0.5f) };
                renderer.material = mat;
            }

            return go;
        }
    }
}