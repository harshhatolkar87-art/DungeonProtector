using System;
using System.Collections.Generic;
using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Simple grid-based enemy AI: finds every TreasureChest on whichever grid it's
    /// currently standing on, checks them closest-first, and paths to the first one
    /// it can actually reach via A* (straight-line "closest" isn't always true-closest
    /// once walls are in the way). After reaching a chest, it pauses there for a bit,
    /// then moves on to a different chest.
    ///
    /// Cross-grid fallback: A* can only path within a single grid (two separate
    /// GridManagers have no bridge between their coordinate spaces). If the closest
    /// chest lives on a different grid than the one this enemy is standing on - or no
    /// chest on its own grid is reachable at all - it walks straight (ignoring grid
    /// cells) toward the nearest chest on any other assigned grid instead of freezing.
    /// </summary>
    public class EnemyAI : MonoBehaviour
    {
        private enum State { Moving, MovingDirect, WaitingAtChest }

        [Header("Grids")]
        [Tooltip("Every grid this enemy is allowed to consider. It auto-detects which one it's actually standing on based on its position. Leave empty to allow ANY grid/chest in the scene with no restriction.")]
        public GridManager[] grids;

        [Tooltip("Optional - assign so placed Walls (or anything with BlocksMovement) are treated as obstacles.")]
        public GridObjectManager objectManager;

        [Header("Movement")]
        public float moveSpeed = 3f;
        [Tooltip("Max elevation difference (in steps) the enemy can climb between adjacent cells.")]
        public int maxClimbableElevation = 1;
        [Tooltip("Distance to a waypoint/target at which it's considered 'reached'.")]
        public float waypointReachedThreshold = 0.05f;
        [Tooltip("How far above the tile's actual top surface the enemy's pivot should sit. 0 if your enemy prefab's pivot is at its feet; roughly half its height if the pivot is at its center.")]
        public float agentHeightOffset = 0f;

        [Header("Cross-Grid Fallback")]
        [Tooltip("If no chest is reachable via A* on the current grid, walk straight (ignoring grid cells/pathing) toward the closest chest on any other assigned grid instead of standing still.")]
        public bool allowDirectMovementAcrossGrids = true;

        [Header("At The Chest")]
        [Tooltip("How many seconds to pause after reaching a chest before moving to the next one.")]
        public float waitAtChestDuration = 3f;

        [Header("Re-pathing")]
        [Tooltip("How often (seconds) to re-scan for the closest reachable chest while moving. Lower = more responsive to new obstacles/chests, higher = cheaper.")]
        public float repathInterval = 1f;

        [Header("Debug")]
        [Tooltip("Logs exactly why this enemy isn't finding/reaching a chest. Turn this on while troubleshooting, off once things work.")]
        public bool debugLogging = true;

        /// <summary>Raised the moment this enemy arrives at its target chest.</summary>
        public event Action<TreasureChest> OnChestReached;
        /// <summary>Raised when the wait-at-chest pause ends and it sets off again.</summary>
        public event Action<TreasureChest> OnLeavingChest;

        public TreasureChest CurrentTarget { get; private set; }
        public GridManager CurrentGrid { get; private set; }
        public IReadOnlyList<Vector2Int> CurrentPath => currentPath;
        /// <summary>True while walking straight to a chest on another grid instead of following an A* path.</summary>
        public bool IsMovingDirect => state == State.MovingDirect;

        private State state = State.Moving;
        private List<Vector2Int> currentPath;
        private int pathIndex;
        private float repathTimer;
        private float waitTimer;
        private TreasureChest lastVisitedChest;

        private void Start()
        {
            FindAndPathToClosestReachableChest();
        }

        private void Update()
        {
            if (state == State.WaitingAtChest)
            {
                waitTimer -= Time.deltaTime;
                if (waitTimer <= 0f)
                {
                    var leaving = CurrentTarget;
                    repathTimer = 0f;
                    FindAndPathToClosestReachableChest(excludeChest: lastVisitedChest);
                    if (leaving != null) OnLeavingChest?.Invoke(leaving);
                }
                return;
            }

            repathTimer -= Time.deltaTime;
            if (repathTimer <= 0f)
            {
                repathTimer = repathInterval;
                FindAndPathToClosestReachableChest();
            }

            if (state == State.MovingDirect)
                FollowDirectMovement();
            else
                FollowCurrentPath();
        }

        /// <summary>
        /// Works out which of the assigned Grids this enemy is actually standing on
        /// right now, based on its world position. Handles overlapping/adjacent grids
        /// by picking whichever grid's cell center is closest to the enemy.
        /// </summary>
        public GridManager DetermineCurrentGrid()
        {
            if (grids == null || grids.Length == 0)
                return null;

            GridManager best = null;
            float bestDistanceSqr = float.MaxValue;

            foreach (var candidateGrid in grids)
            {
                if (candidateGrid == null) continue;

                Vector2Int cell = WorldToGridCell(candidateGrid, transform.position);
                if (!candidateGrid.IsInsideGrid(cell.x, cell.y)) continue;

                var cellData = candidateGrid.GetCell(cell.x, cell.y);
                if (cellData == null) continue; // grid exists but no cell generated at this spot

                Vector3 cellCenter = candidateGrid.GetCellCenterWorldPosition(cell.x, cell.y, cellData.elevation);
                float distanceSqr = (transform.position - cellCenter).sqrMagnitude;

                if (distanceSqr < bestDistanceSqr)
                {
                    bestDistanceSqr = distanceSqr;
                    best = candidateGrid;
                }
            }

            return best;
        }

        /// <summary>
        /// Tries, in order: (1) an A*-reachable chest on the grid the enemy is currently
        /// standing on, (2) if none exists, a straight-line walk toward the nearest chest
        /// on any other assigned grid (see allowDirectMovementAcrossGrids).
        /// </summary>
        /// <param name="excludeChest">Skip this chest (e.g. the one just visited), unless it's the only option available.</param>
        public void FindAndPathToClosestReachableChest(TreasureChest excludeChest = null)
        {
            CurrentGrid = DetermineCurrentGrid();

            if (CurrentGrid != null)
            {
                Vector2Int myCell = WorldToGridCell(CurrentGrid, transform.position);

                var candidates = new List<TreasureChest>();
                foreach (var chest in TreasureChest.All)
                {
                    if (chest.grid == CurrentGrid && chest != excludeChest)
                        candidates.Add(chest);
                }

                if (candidates.Count == 0 && excludeChest != null && excludeChest.grid == CurrentGrid)
                    candidates.Add(excludeChest);

                candidates.Sort((a, b) => SqrDistance(a, myCell).CompareTo(SqrDistance(b, myCell)));

                foreach (var chest in candidates)
                {
                    var goal = new Vector2Int(chest.GridX, chest.GridZ);
                    var path = GridPathfinder.FindPath(CurrentGrid, myCell, goal, objectManager, maxClimbableElevation);

                    if (path != null)
                    {
                        if (debugLogging) Debug.Log($"[EnemyAI] '{name}' pathing (A*) to chest '{chest.name}' at ({goal.x},{goal.y}) on '{CurrentGrid.name}' - {path.Count} steps.", this);
                        CurrentTarget = chest;
                        currentPath = path;
                        pathIndex = 0;
                        state = State.Moving;
                        return;
                    }
                }

                if (debugLogging && candidates.Count > 0)
                    Debug.LogWarning($"[EnemyAI] '{name}' found {candidates.Count} chest(s) on its own grid '{CurrentGrid.name}', but none are reachable via pathfinding (walls/unwalkable terrain/too steep). Trying cross-grid fallback...", this);
            }
            else if (debugLogging)
            {
                Debug.LogWarning($"[EnemyAI] '{name}' isn't standing on any assigned grid's cell. Trying cross-grid fallback...", this);
            }

            // Fallback: no A*-reachable chest on our own grid (or no current grid at all).
            // Walk straight toward the nearest chest on ANY other allowed grid.
            if (allowDirectMovementAcrossGrids)
            {
                var nearest = FindNearestChestOnAnyAllowedGrid(excludeChest);
                if (nearest != null)
                {
                    if (debugLogging) Debug.Log($"[EnemyAI] '{name}' has no in-grid path - walking directly (straight line, ignoring grid cells) to '{nearest.name}' on grid '{(nearest.grid != null ? nearest.grid.name : "none")}'.", this);
                    CurrentTarget = nearest;
                    currentPath = null;
                    state = State.MovingDirect;
                    return;
                }
            }

            if (debugLogging) Debug.LogWarning($"[EnemyAI] '{name}' found no treasure chest to target at all.", this);
            CurrentTarget = null;
            currentPath = null;
            state = State.Moving;
        }

        /// <summary>Closest chest (straight-line) across every grid this enemy is allowed to consider.</summary>
        private TreasureChest FindNearestChestOnAnyAllowedGrid(TreasureChest exclude)
        {
            TreasureChest nearest = null;
            float bestDistanceSqr = float.MaxValue;

            foreach (var chest in TreasureChest.All)
            {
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

        private void FollowCurrentPath()
        {
            if (currentPath == null || pathIndex >= currentPath.Count || CurrentGrid == null)
                return;

            Vector3 targetWorldPos = CellToWorldPosition(CurrentGrid, currentPath[pathIndex]);
            transform.position = Vector3.MoveTowards(transform.position, targetWorldPos, moveSpeed * Time.deltaTime);

            if (Vector3.Distance(transform.position, targetWorldPos) <= waypointReachedThreshold)
            {
                pathIndex++;

                if (pathIndex >= currentPath.Count && CurrentTarget != null)
                {
                    ArriveAtChest(CurrentTarget);
                }
            }
        }

        private void FollowDirectMovement()
        {
            if (CurrentTarget == null) return;

            Vector3 targetPos = CurrentTarget.transform.position;
            transform.position = Vector3.MoveTowards(transform.position, targetPos, moveSpeed * Time.deltaTime);

            if (Vector3.Distance(transform.position, targetPos) <= waypointReachedThreshold)
            {
                ArriveAtChest(CurrentTarget);
            }
        }

        private void ArriveAtChest(TreasureChest chest)
        {
            lastVisitedChest = chest;
            currentPath = null;
            state = State.WaitingAtChest;
            waitTimer = waitAtChestDuration;
            OnChestReached?.Invoke(chest);
        }

        private static int SqrDistance(TreasureChest chest, Vector2Int from)
        {
            int dx = chest.GridX - from.x;
            int dz = chest.GridZ - from.y;
            return dx * dx + dz * dz;
        }

        private static Vector2Int WorldToGridCell(GridManager targetGrid, Vector3 worldPos)
        {
            Vector3 local = worldPos - targetGrid.gridOrigin;
            int x = Mathf.FloorToInt(local.x / targetGrid.cellSize);
            int z = Mathf.FloorToInt(local.z / targetGrid.cellSize);
            return new Vector2Int(x, z);
        }

        /// <summary>
        /// World position the enemy should actually stand at for a given cell: the tile's
        /// real rendered top surface (read from its collider/renderer bounds), not its
        /// center - otherwise a tile with any thickness leaves the enemy clipped inside it.
        /// </summary>
        private Vector3 CellToWorldPosition(GridManager targetGrid, Vector2Int cell)
        {
            var cellData = targetGrid.GetCell(cell.x, cell.y);
            int elevation = cellData != null ? cellData.elevation : 0;
            Vector3 basePos = targetGrid.GetCellCenterWorldPosition(cell.x, cell.y, elevation);

            float surfaceY = basePos.y;

            if (cellData != null && cellData.instance != null)
            {
                var view = cellData.instance.GetComponent<GridCellView>();
                if (view != null && view.TryGetWorldBounds(out Bounds bounds))
                {
                    surfaceY = bounds.max.y;
                }
            }

            return new Vector3(basePos.x, surfaceY + agentHeightOffset, basePos.z);
        }

        private void OnDrawGizmosSelected()
        {
            if (state == State.MovingDirect && CurrentTarget != null)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawLine(transform.position, CurrentTarget.transform.position);
            }
            else if (CurrentGrid != null && currentPath != null)
            {
                Gizmos.color = Color.cyan;
                for (int i = 0; i < currentPath.Count - 1; i++)
                {
                    Gizmos.DrawLine(
                        CellToWorldPosition(CurrentGrid, currentPath[i]),
                        CellToWorldPosition(CurrentGrid, currentPath[i + 1]));
                }
            }

            if (CurrentTarget != null)
            {
                Gizmos.color = state == State.WaitingAtChest ? Color.green
                              : state == State.MovingDirect ? Color.magenta
                              : Color.red;
                Gizmos.DrawWireSphere(CurrentTarget.transform.position, 0.5f);
            }
        }
    }
}