using System;
using System.Collections.Generic;
using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Enemy AI that searches for TreasureChests using the custom
    /// grid + A* pathfinding system.
    ///
    /// Supports:
    /// - Multiple grids
    /// - Elevation
    /// - Climbing
    /// - Dropping
    /// - Walls
    /// - Terrain movement costs
    /// - Repathing
    /// - Stuck detection
    /// - Waiting at treasure
    /// - Cross-grid fallback (walk straight to a chest on another grid if no in-grid path exists)
    /// - Auto-corrected standing height (accounts for both the tile's real surface AND the enemy's own pivot)
    /// - Rotating to face its movement direction
    /// </summary>
    public class EnemyAI : MonoBehaviour
    {
        private enum State
        {
            Moving,
            MovingDirect,
            WaitingAtChest,
            NoPath
        }

        // =========================================================
        // GRIDS
        // =========================================================

        [Header("Grids")]

        [Tooltip(
            "Grids this enemy is allowed to use. " +
            "If empty, every grid is allowed.")]
        public GridManager[] grids;

        [Tooltip(
            "Optional GridObjectManager used to detect walls " +
            "and other blocking objects.")]
        public GridObjectManager objectManager;

        [Tooltip(
            "If no chest is reachable via A* on the enemy's current grid, " +
            "walk straight (ignoring grid cells) toward the closest chest " +
            "on any other allowed grid instead of standing still.")]
        public bool allowDirectMovementAcrossGrids = true;


        // =========================================================
        // MOVEMENT
        // =========================================================

        [Header("Movement")]

        [Min(0.01f)]
        public float moveSpeed = 3f;

        [Tooltip(
            "Maximum number of elevation levels the enemy can climb.")]
        public int maxClimbableElevation = 1;

        [Tooltip(
            "Maximum number of elevation levels the enemy can drop.")]
        public int maxDropElevation = 2;

        [Tooltip(
            "Distance from a waypoint before it is considered reached.")]
        public float waypointReachedThreshold = 0.05f;

        [Tooltip(
            "Extra manual vertical nudge on top of the automatically " +
            "measured tile-surface + enemy-pivot offset. Leave at 0 " +
            "unless something still looks slightly off after testing.")]
        public float agentHeightOffset = 0f;


        // =========================================================
        // ROTATION
        // =========================================================

        [Header("Rotation")]

        [Tooltip("Rotate to face the direction it's currently moving.")]
        public bool rotateTowardsMovement = true;

        [Tooltip("How fast (degrees/second) it turns to face its movement direction.")]
        public float rotationSpeedDegrees = 540f;


        // =========================================================
        // CHEST
        // =========================================================

        [Header("Treasure")]

        [Tooltip(
            "How long the enemy waits after reaching a chest.")]
        public float waitAtChestDuration = 3f;


        // =========================================================
        // PATHFINDING
        // =========================================================

        [Header("Pathfinding")]

        [Tooltip(
            "How often the enemy checks whether its current path " +
            "is still valid.")]
        public float repathInterval = 1f;

        [Tooltip(
            "If true, the enemy will calculate a new path when " +
            "the current path becomes invalid.")]
        public bool repathWhenBlocked = true;


        // =========================================================
        // STUCK DETECTION
        // =========================================================

        [Header("Stuck Detection")]

        [Tooltip(
            "How long the enemy can remain almost stationary " +
            "before recalculating its path.")]
        public float stuckCheckTime = 1.5f;

        [Tooltip(
            "Minimum movement during the stuck check period.")]
        public float minimumMovementWhileMoving = 0.05f;


        // =========================================================
        // DEBUG
        // =========================================================

        [Header("Debug")]

        public bool debugLogging = true;

        public bool drawPath = true;


        // =========================================================
        // EVENTS
        // =========================================================

        public event Action<TreasureChest> OnChestReached;

        public event Action<TreasureChest> OnLeavingChest;


        // =========================================================
        // PUBLIC STATE
        // =========================================================

        public TreasureChest CurrentTarget { get; private set; }

        public GridManager CurrentGrid { get; private set; }

        public IReadOnlyList<Vector2Int> CurrentPath =>
            currentPath;

        /// <summary>True while walking straight to a chest on another grid instead of following an A* path.</summary>
        public bool IsMovingDirect => state == State.MovingDirect;


        // =========================================================
        // INTERNAL STATE
        // =========================================================

        private State state = State.NoPath;

        private List<Vector2Int> currentPath;

        private int pathIndex;

        private float repathTimer;

        private float waitTimer;

        private TreasureChest lastVisitedChest;

        private float stuckTimer;

        private Vector3 lastPosition;

        /// <summary>
        /// Distance from this transform's own pivot down to the bottom of its
        /// collider/renderer, measured once automatically. A center-pivoted
        /// capsule needs this added on top of the tile's surface Y, or it
        /// sinks in by half its own height - a corner/feet-pivoted model
        /// measures out to ~0 and this has no effect.
        /// </summary>
        private float autoPivotToFeetOffset;


        // =========================================================
        // START
        // =========================================================

        private void Start()
        {
            lastPosition = transform.position;

            autoPivotToFeetOffset = ComputePivotToFeetOffset();

            FindAndPathToClosestReachableChest();

            // Correct an initial hand-placed position (floating/sunk) immediately,
            // instead of waiting for the first movement step to gradually fix it.
            SnapToCurrentCellSurface();
        }

        /// <summary>
        /// Measures how far this object's pivot sits above its own lowest point
        /// (collider bounds preferred, falls back to renderer bounds). Call once -
        /// if you swap the model/collider at runtime, call this again yourself.
        /// </summary>
        private float ComputePivotToFeetOffset()
        {
            var collider = GetComponentInChildren<Collider>();
            if (collider != null)
                return transform.position.y - collider.bounds.min.y;

            var renderer = GetComponentInChildren<Renderer>();
            if (renderer != null)
                return transform.position.y - renderer.bounds.min.y;

            return 0f;
        }

        /// <summary>Snaps the enemy exactly onto the surface of whichever cell it's currently over.</summary>
        private void SnapToCurrentCellSurface()
        {
            var grid = DetermineCurrentGrid();
            if (grid == null) return;

            var cell = WorldToGridCell(grid, transform.position);
            transform.position = CellToWorldPosition(grid, cell);
        }


        // =========================================================
        // UPDATE
        // =========================================================

        private void Update()
        {
            switch (state)
            {
                case State.WaitingAtChest:

                    UpdateWaiting();

                    break;


                case State.Moving:

                    UpdateMoving();

                    break;


                case State.MovingDirect:

                    UpdateMovingDirect();

                    break;


                case State.NoPath:

                    UpdateNoPath();

                    break;
            }
        }


        // =========================================================
        // WAITING
        // =========================================================

        private void UpdateWaiting()
        {
            waitTimer -= Time.deltaTime;

            if (waitTimer > 0f)
                return;

            TreasureChest leaving = CurrentTarget;

            FindAndPathToClosestReachableChest(
                excludeChest: lastVisitedChest);

            if (leaving != null)
                OnLeavingChest?.Invoke(leaving);
        }


        // =========================================================
        // MOVING (A* path on the current grid)
        // =========================================================

        private void UpdateMoving()
        {
            if (CurrentTarget == null ||
                currentPath == null ||
                CurrentGrid == null)
            {
                FindAndPathToClosestReachableChest();
                return;
            }

            /*
             * Check whether the current path should be recalculated.
             */
            repathTimer -= Time.deltaTime;

            if (repathTimer <= 0f)
            {
                repathTimer = repathInterval;

                if (repathWhenBlocked &&
                    !CurrentPathStillValid())
                {
                    if (debugLogging)
                    {
                        Debug.Log(
                            $"[EnemyAI] '{name}' current path became invalid. Recalculating.",
                            this);
                    }

                    FindAndPathToClosestReachableChest();
                    return;
                }
            }

            FollowCurrentPath();

            CheckIfStuck();
        }


        // =========================================================
        // MOVING DIRECT (straight line to a chest on another grid)
        // =========================================================

        private void UpdateMovingDirect()
        {
            if (CurrentTarget == null)
            {
                FindAndPathToClosestReachableChest();
                return;
            }

            /*
             * Periodically re-check - a real in-grid path might become
             * available (e.g. it wandered onto the target's own grid).
             */
            repathTimer -= Time.deltaTime;

            if (repathTimer <= 0f)
            {
                repathTimer = repathInterval;
                FindAndPathToClosestReachableChest();

                if (state != State.MovingDirect)
                    return;
            }

            FollowDirectMovement();

            CheckIfStuck();
        }


        // =========================================================
        // NO PATH
        // =========================================================

        private void UpdateNoPath()
        {
            repathTimer -= Time.deltaTime;

            if (repathTimer <= 0f)
            {
                repathTimer = repathInterval;

                FindAndPathToClosestReachableChest();
            }
        }


        // =========================================================
        // FIND TARGET
        // =========================================================

        public void FindAndPathToClosestReachableChest(
            TreasureChest excludeChest = null)
        {
            CurrentGrid = DetermineCurrentGrid();

            if (CurrentGrid != null)
            {
                Vector2Int startCell =
                    WorldToGridCell(
                        CurrentGrid,
                        transform.position);

                GridCellData startData =
                    CurrentGrid.GetCell(
                        startCell.x,
                        startCell.y);

                if (startData != null)
                {
                    // -----------------------------------------------------
                    // FIND CHESTS ON CURRENT GRID
                    // -----------------------------------------------------

                    var candidates =
                        new List<TreasureChest>();

                    foreach (TreasureChest chest in TreasureChest.All)
                    {
                        if (chest == null)
                            continue;

                        if (chest.grid != CurrentGrid)
                            continue;

                        if (chest == excludeChest)
                            continue;

                        candidates.Add(chest);
                    }

                    /*
                     * If we excluded the last chest and there are no
                     * alternatives, allow the enemy to revisit it.
                     */
                    if (candidates.Count == 0 &&
                        excludeChest != null &&
                        excludeChest.grid == CurrentGrid)
                    {
                        candidates.Add(excludeChest);
                    }

                    if (candidates.Count == 0)
                    {
                        if (debugLogging)
                        {
                            Debug.LogWarning(
                                $"[EnemyAI] '{name}' is on grid '{CurrentGrid.name}', but found ZERO TreasureChest(s) " +
                                $"whose 'grid' field is set to that exact GridManager. Check each chest's Grid field in " +
                                $"the Inspector - if this enemy's grid isn't where the chest actually is, this is expected " +
                                $"(the cross-grid fallback below will handle it); if you expect them to match, verify the " +
                                $"chest's Grid field points at the SAME GridManager component (not a duplicate/second one).",
                                this);
                        }
                    }
                    else
                    {
                        /*
                         * Try geographically closest chests first.
                         * A* still determines whether they are actually reachable.
                         */
                        candidates.Sort(
                            (a, b) =>
                                SqrDistance(a, startCell)
                                .CompareTo(
                                    SqrDistance(b, startCell)));

                        // -----------------------------------------------------
                        // TRY A*
                        // -----------------------------------------------------

                        bool foundPath = false;

                        foreach (TreasureChest chest in candidates)
                        {
                            Vector2Int goal =
                                new Vector2Int(
                                    chest.GridX,
                                    chest.GridZ);

                            List<Vector2Int> path =
                                GridPathfinder.FindPath(
                                    CurrentGrid,
                                    startCell,
                                    goal,
                                    out GridPathfinder.FailureReason failureReason,
                                    objectManager,
                                    maxClimbableElevation,
                                    maxDropElevation);

                            if (path == null)
                            {
                                if (debugLogging)
                                    LogPathFailure(chest, startCell, goal, failureReason);

                                continue;
                            }

                            /*
                             * Found a valid in-grid path.
                             */
                            CurrentTarget = chest;

                            currentPath = path;

                            pathIndex = 0;

                            state = State.Moving;

                            repathTimer = repathInterval;

                            stuckTimer = 0f;

                            lastPosition = transform.position;

                            if (debugLogging)
                            {
                                Debug.Log(
                                    $"[EnemyAI] '{name}' found A* path to '{chest.name}' " +
                                    $"with {path.Count} cells.",
                                    this);

                                LogPathElevationProfile(path);
                            }

                            foundPath = true;
                            break;
                        }

                        if (foundPath)
                            return;

                        if (debugLogging)
                        {
                            Debug.LogWarning(
                                $"[EnemyAI] '{name}' found {candidates.Count} chest(s) on its own grid " +
                                $"'{CurrentGrid.name}', but none are reachable via pathfinding. Trying cross-grid fallback...",
                                this);
                        }
                    }
                }
                else if (debugLogging)
                {
                    Debug.LogWarning(
                        $"[EnemyAI] '{name}' is standing outside any generated cell on '{CurrentGrid.name}'. Trying cross-grid fallback...",
                        this);
                }
            }
            else if (debugLogging)
            {
                Debug.LogWarning(
                    $"[EnemyAI] '{name}' is not standing on a valid grid cell. Trying cross-grid fallback...",
                    this);
            }

            // -----------------------------------------------------
            // CROSS-GRID FALLBACK
            // -----------------------------------------------------
            // No A*-reachable chest on our own grid (or no current grid at all).
            // Walk straight toward the nearest chest on ANY other allowed grid,
            // since real pathfinding can't bridge two separate grids.

            if (allowDirectMovementAcrossGrids)
            {
                TreasureChest nearest =
                    FindNearestChestOnAnyAllowedGrid(excludeChest);

                if (nearest != null)
                {
                    if (debugLogging)
                    {
                        Debug.Log(
                            $"[EnemyAI] '{name}' has no in-grid path - walking directly " +
                            $"(straight line, ignoring grid cells) to '{nearest.name}' on grid " +
                            $"'{(nearest.grid != null ? nearest.grid.name : "none")}'.",
                            this);
                    }

                    CurrentTarget = nearest;
                    currentPath = null;
                    pathIndex = 0;
                    state = State.MovingDirect;
                    repathTimer = repathInterval;
                    stuckTimer = 0f;
                    lastPosition = transform.position;
                    return;
                }
            }

            // -----------------------------------------------------
            // NO CHEST REACHABLE ANYWHERE
            // -----------------------------------------------------

            if (debugLogging)
            {
                Debug.LogWarning(
                    $"[EnemyAI] '{name}' found no treasure chest to target at all.",
                    this);
            }

            SetNoPath();
        }

        /// <summary>Closest chest (straight-line) across every grid this enemy is allowed to consider.</summary>
        private TreasureChest FindNearestChestOnAnyAllowedGrid(TreasureChest exclude)
        {
            TreasureChest nearest = null;
            float bestDistanceSqr = float.MaxValue;

            foreach (var chest in TreasureChest.All)
            {
                if (chest == null) continue;
                if (chest == exclude) continue;
                if (!IsGridAllowed(chest.grid)) continue;

                float distanceSqr = (chest.transform.position - transform.position).sqrMagnitude;
                if (distanceSqr < bestDistanceSqr)
                {
                    bestDistanceSqr = distanceSqr;
                    nearest = chest;
                }
            }

            // Only option was the excluded one? Revisit it rather than idling.
            if (nearest == null && exclude != null && IsGridAllowed(exclude.grid))
                nearest = exclude;

            return nearest;
        }

        /// <summary>If Grids is empty, no restriction applies - any grid/chest is allowed.</summary>
        private bool IsGridAllowed(GridManager chestGrid)
        {
            if (grids == null || grids.Length == 0) return true;
            if (chestGrid == null) return true;
            return Array.IndexOf(grids, chestGrid) >= 0;
        }

        /// <summary>
        /// Explains exactly why GridPathfinder rejected a route to a specific chest -
        /// this is the log to check when a path "should" exist (e.g. through elevated
        /// terrain) but the pathfinder disagrees.
        /// </summary>
        private void LogPathFailure(
            TreasureChest chest,
            Vector2Int startCell,
            Vector2Int goalCell,
            GridPathfinder.FailureReason reason)
        {
            var startData = CurrentGrid.GetCell(startCell.x, startCell.y);
            var goalData = CurrentGrid.GetCell(goalCell.x, goalCell.y);
            int startElevation = startData != null ? startData.elevation : 0;
            int goalElevation = goalData != null ? goalData.elevation : 0;

            switch (reason)
            {
                case GridPathfinder.FailureReason.StartNotWalkable:
                    Debug.LogWarning(
                        $"[EnemyAI] '{name}' can't path to '{chest.name}': its OWN cell ({startCell.x},{startCell.y}) " +
                        $"on '{CurrentGrid.name}' isn't walkable. Check that cell's terrain layer's 'Walkable' setting, " +
                        $"or whether a blocking object (e.g. a Wall) is sitting on it.", this);
                    break;

                case GridPathfinder.FailureReason.GoalNotWalkable:
                    Debug.LogWarning(
                        $"[EnemyAI] '{name}' can't path to '{chest.name}': the chest's cell ({goalCell.x},{goalCell.y}) " +
                        $"on '{CurrentGrid.name}' isn't walkable. Check that cell's terrain layer's 'Walkable' setting, " +
                        $"or whether a blocking object is sitting on the chest's cell.", this);
                    break;

                case GridPathfinder.FailureReason.NoRouteFound:
                    Debug.LogWarning(
                        $"[EnemyAI] '{name}' can't path to '{chest.name}': start ({startCell.x},{startCell.y}, elevation {startElevation}) " +
                        $"and goal ({goalCell.x},{goalCell.y}, elevation {goalElevation}) are both walkable, but no connected route " +
                        $"exists between them with Max Climbable Elevation={maxClimbableElevation} / Max Drop Elevation={maxDropElevation}. " +
                        $"Likely causes: (1) a step along the route rises/drops more than those limits in a single cell - e.g. a ramp/staircase " +
                        $"that jumps several elevation levels over too few cells, (2) a 'hole' - a cell with no terrain generated at all - splits " +
                        $"the walkable area in two, or (3) the route is blocked by a Wall or unwalkable terrain (river/lava) with no way around it.",
                        this);
                    break;
            }
        }


        /// <summary>
        /// Prints the actual stored elevation of every cell along a found path.
        /// If these are all the same number even across tiles that look visually
        /// raised/lowered, those tiles were likely made by painting a taller/shorter
        /// PREFAB rather than using the Sculpt Height tool - only Sculpt Height
        /// actually changes a cell's stored elevation value that pathfinding reads.
        /// </summary>
        private void LogPathElevationProfile(List<Vector2Int> path)
        {
            var elevations = new List<int>(path.Count);

            foreach (var step in path)
            {
                var stepData = CurrentGrid.GetCell(step.x, step.y);
                elevations.Add(stepData != null ? stepData.elevation : 0);
            }

            Debug.Log(
                $"[EnemyAI] '{name}' path elevation profile: [{string.Join(", ", elevations)}]. " +
                $"If every value here is the same even where tiles look raised/lowered, those cells " +
                $"were never actually Sculpted - use the Sculpt Height tool on them in the Editor.",
                this);
        }


        // =========================================================
        // DETERMINE CURRENT GRID
        // =========================================================

        public GridManager DetermineCurrentGrid()
        {
            if (grids == null ||
                grids.Length == 0)
            {
                return FindClosestGridInScene();
            }

            GridManager bestGrid = null;

            float bestDistanceSqr =
                float.MaxValue;


            foreach (GridManager candidate in grids)
            {
                if (candidate == null)
                    continue;

                Vector2Int cell =
                    WorldToGridCell(
                        candidate,
                        transform.position);

                if (!candidate.IsInsideGrid(
                    cell.x,
                    cell.y))
                {
                    continue;
                }

                GridCellData cellData =
                    candidate.GetCell(
                        cell.x,
                        cell.y);

                if (cellData == null)
                    continue;


                Vector3 cellCenter =
                    candidate.GetCellCenterWorldPosition(
                        cell.x,
                        cell.y,
                        cellData.elevation);


                float distance =
                    (transform.position -
                     cellCenter).sqrMagnitude;


                if (distance < bestDistanceSqr)
                {
                    bestDistanceSqr = distance;

                    bestGrid = candidate;
                }
            }

            return bestGrid;
        }


        // =========================================================
        // FALLBACK GRID SEARCH
        // =========================================================

        private GridManager FindClosestGridInScene()
        {
            GridManager[] allGrids =
                FindObjectsByType<GridManager>(
                    FindObjectsSortMode.None);

            GridManager best = null;

            float bestDistance =
                float.MaxValue;


            foreach (GridManager grid in allGrids)
            {
                if (grid == null)
                    continue;

                Vector2Int cell =
                    WorldToGridCell(
                        grid,
                        transform.position);

                if (!grid.IsInsideGrid(
                    cell.x,
                    cell.y))
                {
                    continue;
                }

                GridCellData data =
                    grid.GetCell(
                        cell.x,
                        cell.y);

                if (data == null)
                    continue;

                Vector3 center =
                    grid.GetCellCenterWorldPosition(
                        cell.x,
                        cell.y,
                        data.elevation);

                float distance =
                    (transform.position -
                     center).sqrMagnitude;

                if (distance < bestDistance)
                {
                    bestDistance = distance;

                    best = grid;
                }
            }

            return best;
        }


        // =========================================================
        // FOLLOW PATH
        // =========================================================

        private void FollowCurrentPath()
        {
            if (currentPath == null ||
                pathIndex >= currentPath.Count)
            {
                return;
            }


            Vector2Int currentWaypoint =
                currentPath[pathIndex];


            Vector3 targetWorldPosition =
                CellToWorldPosition(
                    CurrentGrid,
                    currentWaypoint);


            RotateTowards(targetWorldPosition);


            float effectiveSpeed = GetEffectiveMoveSpeed(CurrentGrid, transform.position);

            transform.position =
                Vector3.MoveTowards(
                    transform.position,
                    targetWorldPosition,
                    effectiveSpeed *
                    Time.deltaTime);


            if (Vector3.Distance(
                    transform.position,
                    targetWorldPosition)
                <= waypointReachedThreshold)
            {
                pathIndex++;


                if (pathIndex >= currentPath.Count)
                {
                    if (CurrentTarget != null)
                    {
                        ArriveAtChest(
                            CurrentTarget);
                    }
                }
            }
        }


        // =========================================================
        // FOLLOW DIRECT MOVEMENT (cross-grid fallback)
        // =========================================================

        private void FollowDirectMovement()
        {
            if (CurrentTarget == null)
                return;

            Vector3 targetPosition = CurrentTarget.transform.position;

            /*
             * Move in XZ toward the target first. Y is then corrected below based
             * on whichever grid (if any - could be this enemy's own grid, the
             * target's grid, or neither) actually has generated terrain under the
             * new XZ position, so it keeps respecting real elevation/height for
             * BOTH grids while crossing, not just a blind straight 3D line that
             * only happens to be correct at the very end.
             */
            Vector3 flatCurrent = new Vector3(transform.position.x, targetPosition.y, transform.position.z);

            GridManager currentStandingGrid = FindGridUnderPosition(transform.position);
            float effectiveSpeed = GetEffectiveMoveSpeed(currentStandingGrid, transform.position);

            Vector3 nextFlat = Vector3.MoveTowards(flatCurrent, targetPosition, effectiveSpeed * Time.deltaTime);

            // Default: hold the current height if no grid has terrain here (a true gap).
            float correctedY = transform.position.y;

            GridManager standingGrid = FindGridUnderPosition(nextFlat);
            if (standingGrid != null)
            {
                Vector2Int cell = WorldToGridCell(standingGrid, nextFlat);
                // Only take the height from this lookup - snapping the full XZ onto the
                // cell center too would fight the continuous MoveTowards step above and
                // make the enemy appear stuck oscillating in place.
                correctedY = CellToWorldPosition(standingGrid, cell).y;
            }

            Vector3 nextPosition = new Vector3(nextFlat.x, correctedY, nextFlat.z);

            RotateTowards(nextPosition);

            transform.position = nextPosition;

            if (Vector3.Distance(transform.position, targetPosition) <= waypointReachedThreshold)
            {
                ArriveAtChest(CurrentTarget);
            }
        }

        /// <summary>
        /// This enemy's move speed, scaled down by the current cell's terrain
        /// movementCost (from GridLayerDefinition). Cost 1 = normal speed,
        /// 2 = half speed, 0.5 = double speed. Falls back to normal moveSpeed
        /// if the grid/cell/layer definition isn't available.
        /// </summary>
        private float GetEffectiveMoveSpeed(GridManager grid, Vector3 worldPosition)
        {
            if (grid == null) return moveSpeed;

            Vector2Int cell = WorldToGridCell(grid, worldPosition);
            var cellData = grid.GetCell(cell.x, cell.y);
            if (cellData == null) return moveSpeed;

            var layerDef = grid.GetLayerDefinition(cellData.layerType);
            if (layerDef == null) return moveSpeed;

            float cost = Mathf.Max(0.01f, layerDef.movementCost);
            return moveSpeed / cost;
        }

        /// <summary>
        /// Finds whichever of this enemy's assigned Grids has a WALKABLE generated
        /// cell under the given XZ position (ignoring Y - used while crossing open
        /// space between grids, where we don't yet know what height to expect).
        /// Non-walkable terrain (river/lava/etc, or a cell with no data) is never
        /// treated as valid standing ground, even during the cross-grid fallback.
        /// Returns null if no assigned grid has walkable terrain there.
        /// </summary>
        private GridManager FindGridUnderPosition(Vector3 worldPosition)
        {
            if (grids == null || grids.Length == 0)
                return null;

            GridManager best = null;
            float bestDistanceSqr = float.MaxValue;
            Vector2 flatPos = new Vector2(worldPosition.x, worldPosition.z);

            foreach (var candidate in grids)
            {
                if (candidate == null) continue;

                Vector2Int cell = WorldToGridCell(candidate, worldPosition);
                if (!candidate.IsInsideGrid(cell.x, cell.y)) continue;

                var cellData = candidate.GetCell(cell.x, cell.y);
                if (cellData == null) continue;

                if (!GridPathfinder.IsCellWalkable(candidate, objectManager, cell))
                    continue;

                Vector3 cellCenter = candidate.GetCellCenterWorldPosition(cell.x, cell.y, cellData.elevation);
                Vector2 flatCenter = new Vector2(cellCenter.x, cellCenter.z);
                float distanceSqr = (flatPos - flatCenter).sqrMagnitude;

                if (distanceSqr < bestDistanceSqr)
                {
                    bestDistanceSqr = distanceSqr;
                    best = candidate;
                }
            }

            return best;
        }


        // =========================================================
        // ROTATION
        // =========================================================

        private void RotateTowards(Vector3 targetWorldPosition)
        {
            if (!rotateTowardsMovement)
                return;

            Vector3 direction = targetWorldPosition - transform.position;
            direction.y = 0f;

            if (direction.sqrMagnitude < 0.0001f)
                return;

            Quaternion targetRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);

            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRotation,
                rotationSpeedDegrees * Time.deltaTime);
        }


        // =========================================================
        // CHECK CURRENT PATH
        // =========================================================

        private bool CurrentPathStillValid()
        {
            if (currentPath == null)
                return false;

            if (CurrentGrid == null)
                return false;

            if (pathIndex >= currentPath.Count)
                return false;


            /*
             * Check the remaining path.
             *
             * If a wall gets placed after the enemy
             * calculated its path, this catches it.
             */
            for (int i = pathIndex;
                 i < currentPath.Count;
                 i++)
            {
                Vector2Int cell =
                    currentPath[i];

                if (!IsCellWalkable(
                    CurrentGrid,
                    cell))
                {
                    return false;
                }
            }


            return true;
        }


        private bool IsCellWalkable(
            GridManager grid,
            Vector2Int cell)
        {
            if (!grid.IsInsideGrid(
                cell.x,
                cell.y))
            {
                return false;
            }

            GridCellData data =
                grid.GetCell(
                    cell.x,
                    cell.y);

            if (data == null)
                return false;


            GridLayerDefinition definition =
                grid.GetLayerDefinition(
                    data.layerType);

            if (definition != null &&
                !definition.walkable)
            {
                return false;
            }


            if (objectManager != null)
            {
                var placed =
                    objectManager.GetObjectAt(
                        grid,
                        cell.x,
                        cell.y);

                if (placed != null &&
                    placed.definition != null &&
                    placed.definition.BlocksMovement)
                {
                    return false;
                }
            }

            return true;
        }


        // =========================================================
        // STUCK DETECTION
        // =========================================================

        private void CheckIfStuck()
        {
            stuckTimer += Time.deltaTime;


            if (stuckTimer < stuckCheckTime)
                return;


            float distanceMoved =
                Vector3.Distance(
                    transform.position,
                    lastPosition);


            if (distanceMoved <
                minimumMovementWhileMoving)
            {
                if (debugLogging)
                {
                    Debug.LogWarning(
                        $"[EnemyAI] '{name}' appears stuck. Recalculating path.",
                        this);
                }

                stuckTimer = 0f;

                lastPosition =
                    transform.position;

                FindAndPathToClosestReachableChest();

                return;
            }


            stuckTimer = 0f;

            lastPosition =
                transform.position;
        }


        // =========================================================
        // ARRIVE AT CHEST
        // =========================================================

        private void ArriveAtChest(
            TreasureChest chest)
        {
            if (chest == null)
                return;

            lastVisitedChest = chest;

            currentPath = null;

            pathIndex = 0;

            state = State.WaitingAtChest;

            waitTimer =
                waitAtChestDuration;

            OnChestReached?.Invoke(chest);


            if (debugLogging)
            {
                Debug.Log(
                    $"[EnemyAI] '{name}' reached chest '{chest.name}'.",
                    this);
            }
        }


        // =========================================================
        // NO PATH
        // =========================================================

        private void SetNoPath()
        {
            CurrentTarget = null;

            currentPath = null;

            pathIndex = 0;

            state = State.NoPath;

            repathTimer = repathInterval;
        }


        // =========================================================
        // DISTANCE
        // =========================================================

        private static int SqrDistance(
            TreasureChest chest,
            Vector2Int from)
        {
            int dx =
                chest.GridX -
                from.x;

            int dz =
                chest.GridZ -
                from.y;

            return dx * dx +
                   dz * dz;
        }


        // =========================================================
        // WORLD -> GRID
        // =========================================================

        private static Vector2Int WorldToGridCell(
            GridManager grid,
            Vector3 worldPosition)
        {
            Vector3 local =
                worldPosition -
                grid.gridOrigin;


            int x =
                Mathf.FloorToInt(
                    local.x /
                    grid.cellSize);

            int z =
                Mathf.FloorToInt(
                    local.z /
                    grid.cellSize);


            return new Vector2Int(x, z);
        }


        // =========================================================
        // GRID -> WORLD
        // =========================================================

        private Vector3 CellToWorldPosition(
            GridManager grid,
            Vector2Int cell)
        {
            GridCellData cellData =
                grid.GetCell(
                    cell.x,
                    cell.y);


            if (cellData == null)
            {
                return grid.GetCellCenterWorldPosition(
                    cell.x,
                    cell.y,
                    0);
            }


            Vector3 basePosition =
                grid.GetCellCenterWorldPosition(
                    cell.x,
                    cell.y,
                    cellData.elevation);


            float surfaceY =
                basePosition.y;


            /*
             * Find the actual top of the tile.
             *
             * This prevents the enemy from being
             * halfway inside a thick terrain prefab.
             */
            if (cellData.instance != null)
            {
                GridCellView view =
                    cellData.instance
                        .GetComponent<GridCellView>();


                if (view != null &&
                    view.TryGetWorldBounds(
                        out Bounds bounds))
                {
                    surfaceY =
                        bounds.max.y;
                }
            }


            /*
             * Add the enemy's own pivot-to-feet offset on top of the tile's
             * surface, plus any manual fine-tune - otherwise a center-pivoted
             * character model still sinks in by half its own height even
             * though the tile surface itself was found correctly.
             */
            return new Vector3(
                basePosition.x,
                surfaceY +
                autoPivotToFeetOffset +
                agentHeightOffset,
                basePosition.z);
        }


        // =========================================================
        // DEBUG GIZMOS
        // =========================================================

        private void OnDrawGizmosSelected()
        {
            if (!drawPath)
                return;

            if (state == State.MovingDirect && CurrentTarget != null)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawLine(transform.position, CurrentTarget.transform.position);
            }
            else if (CurrentGrid != null && currentPath != null)
            {
                Gizmos.color =
                    Color.cyan;


                for (int i = 0;
                     i < currentPath.Count - 1;
                     i++)
                {
                    Vector3 a =
                        CellToWorldPosition(
                            CurrentGrid,
                            currentPath[i]);

                    Vector3 b =
                        CellToWorldPosition(
                            CurrentGrid,
                            currentPath[i + 1]);


                    Gizmos.DrawLine(a, b);

                    Gizmos.DrawSphere(
                        a,
                        0.05f);
                }
            }


            if (CurrentTarget != null)
            {
                Gizmos.color =
                    state == State.WaitingAtChest ? Color.green
                    : state == State.MovingDirect ? Color.magenta
                    : Color.red;

                Gizmos.DrawWireSphere(
                    CurrentTarget.transform.position,
                    0.5f);
            }
        }
    }
}