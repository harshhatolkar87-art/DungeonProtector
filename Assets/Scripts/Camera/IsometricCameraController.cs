using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Isometric gameplay camera controller.
    ///  - WASD (or arrow keys) pans the camera across the ground.
    ///  - Mouse scroll wheel zooms in/out, capped between minZoom and maxZoom.
    ///  - The camera is clamped so its visible ground area never shows outside the grid.
    ///
    /// SETUP:
    ///  1. Create an empty GameObject, name it "CameraRig", put this script on it.
    ///  2. Put your actual Camera as a CHILD of CameraRig.
    ///  3. Position/rotate the child Camera to the isometric angle you want relative to
    ///     the rig (e.g. rotation (30, 45, 0), pulled back along -Z / +Y). You can also
    ///     right-click this component's header and choose "Apply Standard Isometric Angle"
    ///     for a common 30/45 starting point, then nudge distance/height to taste.
    ///  4. Assign your GridManager(s) to the "Grids" list so bounds are computed automatically
    ///     as the combined area of all of them - this supports a world split into multiple
    ///     grid chunks (e.g. for streaming/optimization), not just a single grid. If you'd
    ///     rather not use GridManager at all, leave Grids empty and set Manual Bounds instead.
    ///
    /// This script moves/clamps the RIG (this.transform), not the camera directly - the
    /// camera keeps its fixed local offset, which is what keeps the isometric look consistent.
    /// </summary>
    public class IsometricCameraController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The camera being controlled. If left empty, the first Camera found in children is used.")]
        public Camera targetCamera;

        [Tooltip("Optional. If any grids are assigned, camera bounds are computed automatically as the combined area of ALL of them (useful when the world is split into multiple GridManager chunks for optimization). Leave empty to use Manual Bounds instead.")]
        public GridManager[] grids;

        [Header("Manual Bounds (used only if no Grids are assigned)")]
        public Vector2 manualMinBounds = Vector2.zero;
        public Vector2 manualMaxBounds = new Vector2(10f, 10f);

        [Header("Movement")]
        [Tooltip("Base pan speed. Actual speed scales with current zoom level so panning feels consistent whether zoomed in or out.")]
        public float moveSpeed = 2f;

        [Header("Zoom")]
        [Tooltip("Orthographic camera: world-space orthographic size. Perspective camera: field-of-view degrees.")]
        public float minZoom = 3f;
        [Tooltip("Orthographic camera: world-space orthographic size. Perspective camera: field-of-view degrees.")]
        public float maxZoom = 12f;
        public float zoomSpeed = 5f;

        [Header("Bounds")]
        [Tooltip("Extra margin (world units) pulled in from the grid edges before clamping, in case you want a small buffer.")]
        public float boundsPadding = 0f;

        private void Reset()
        {
            targetCamera = GetComponentInChildren<Camera>();
        }

        private void Update()
        {
            if (targetCamera == null)
                targetCamera = GetComponentInChildren<Camera>();

            if (targetCamera == null)
                return;

            HandleZoom();
            HandleMovement();
            ClampToGridBounds();
        }

        private void HandleZoom()
        {
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Approximately(scroll, 0f))
                return;

            if (targetCamera.orthographic)
            {
                float size = targetCamera.orthographicSize - scroll * zoomSpeed;
                targetCamera.orthographicSize = Mathf.Clamp(size, minZoom, maxZoom);
            }
            else
            {
                float fov = targetCamera.fieldOfView - scroll * zoomSpeed;
                targetCamera.fieldOfView = Mathf.Clamp(fov, minZoom, maxZoom);
            }
        }

        private void HandleMovement()
        {
            // "Horizontal"/"Vertical" map to A/D and W/S (and arrow keys) by default in Unity's Input Manager.
            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");

            if (h == 0f && v == 0f)
                return;

            // Move along the camera's screen-relative forward/right, flattened onto the ground,
            // so WASD always feels correct for an isometric view regardless of its rotation.
            Vector3 forward = targetCamera.transform.forward;
            forward.y = 0f;
            forward.Normalize();

            Vector3 right = targetCamera.transform.right;
            right.y = 0f;
            right.Normalize();

            Vector3 moveDir = forward * v + right * h;
            if (moveDir.sqrMagnitude > 1f)
                moveDir.Normalize();

            // Scale speed with zoom level so panning feels equally fast on-screen at any zoom.
            float zoomFactor = targetCamera.orthographic ? targetCamera.orthographicSize : targetCamera.fieldOfView / 60f;
            float speed = moveSpeed * zoomFactor;

            transform.position += moveDir * speed * Time.deltaTime;
        }

        private void GetGridBounds(out float minX, out float maxX, out float minZ, out float maxZ)
        {
            if (grids != null && grids.Length > 0)
            {
                minX = float.MaxValue;
                minZ = float.MaxValue;
                maxX = float.MinValue;
                maxZ = float.MinValue;
                bool any = false;

                foreach (var g in grids)
                {
                    if (g == null) continue;

                    float gMinX = g.gridOrigin.x;
                    float gMinZ = g.gridOrigin.z;
                    float gMaxX = g.gridOrigin.x + g.width * g.cellSize;
                    float gMaxZ = g.gridOrigin.z + g.height * g.cellSize;

                    minX = Mathf.Min(minX, gMinX);
                    minZ = Mathf.Min(minZ, gMinZ);
                    maxX = Mathf.Max(maxX, gMaxX);
                    maxZ = Mathf.Max(maxZ, gMaxZ);
                    any = true;
                }

                if (!any)
                {
                    minX = manualMinBounds.x;
                    minZ = manualMinBounds.y;
                    maxX = manualMaxBounds.x;
                    maxZ = manualMaxBounds.y;
                }
            }
            else
            {
                minX = manualMinBounds.x;
                minZ = manualMinBounds.y;
                maxX = manualMaxBounds.x;
                maxZ = manualMaxBounds.y;
            }

            minX += boundsPadding;
            minZ += boundsPadding;
            maxX -= boundsPadding;
            maxZ -= boundsPadding;
        }

        /// <summary>
        /// Casts the camera's 4 viewport corners onto a ground-height plane to find how far
        /// the visible area extends past the rig's position, in each direction. Used to clamp
        /// the rig so the camera never shows ground outside the grid.
        /// </summary>
        private bool TryComputeGroundFootprint(out Vector2 minOffset, out Vector2 maxOffset)
        {
            minOffset = Vector2.zero;
            maxOffset = Vector2.zero;

            float groundY = (grids != null && grids.Length > 0 && grids[0] != null) ? grids[0].gridOrigin.y : transform.position.y;
            Plane groundPlane = new Plane(Vector3.up, new Vector3(0f, groundY, 0f));

            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            bool any = false;

            Vector2[] viewportCorners =
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 1f), new Vector2(1f, 1f)
            };

            foreach (var vp in viewportCorners)
            {
                Ray ray = targetCamera.ViewportPointToRay(new Vector3(vp.x, vp.y, 0f));
                if (!groundPlane.Raycast(ray, out float dist))
                    continue;

                Vector3 worldPoint = ray.GetPoint(dist);
                Vector2 offset = new Vector2(worldPoint.x - transform.position.x, worldPoint.z - transform.position.z);

                min = Vector2.Min(min, offset);
                max = Vector2.Max(max, offset);
                any = true;
            }

            if (!any)
                return false;

            minOffset = min;
            maxOffset = max;
            return true;
        }

        private void ClampToGridBounds()
        {
            GetGridBounds(out float minX, out float maxX, out float minZ, out float maxZ);

            if (!TryComputeGroundFootprint(out Vector2 minOffset, out Vector2 maxOffset))
                return;

            float lowerX = minX - minOffset.x;
            float upperX = maxX - maxOffset.x;
            float lowerZ = minZ - minOffset.y;
            float upperZ = maxZ - maxOffset.y;

            Vector3 pos = transform.position;

            // If the visible area is wider/taller than the grid itself (e.g. zoomed all
            // the way out on a small grid), just center on the grid instead of jittering.
            pos.x = lowerX <= upperX ? Mathf.Clamp(pos.x, lowerX, upperX) : (minX + maxX) * 0.5f;
            pos.z = lowerZ <= upperZ ? Mathf.Clamp(pos.z, lowerZ, upperZ) : (minZ + maxZ) * 0.5f;

            transform.position = pos;
        }

        [ContextMenu("Apply Standard Isometric Angle (30, 45, 0)")]
        private void ApplyStandardIsometricAngle()
        {
            if (targetCamera == null)
                targetCamera = GetComponentInChildren<Camera>();

            if (targetCamera == null)
                return;

            targetCamera.transform.localRotation = Quaternion.Euler(30f, 45f, 0f);
        }

        private void OnDrawGizmosSelected()
        {
            GetGridBounds(out float minX, out float maxX, out float minZ, out float maxZ);

            Gizmos.color = Color.green;
            Vector3 center = new Vector3((minX + maxX) * 0.5f, transform.position.y, (minZ + maxZ) * 0.5f);
            Vector3 size = new Vector3(maxX - minX, 0.1f, maxZ - minZ);
            Gizmos.DrawWireCube(center, size);
        }
    }
}