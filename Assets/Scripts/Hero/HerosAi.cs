using System.Collections.Generic;
using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Hero AI.
    ///
    /// The Hero is normally spawned as a prefab by GridObjectManager, so
    /// this script does NOT require GridManager or GridObjectManager to be
    /// assigned on the prefab.
    ///
    /// At runtime it:
    /// - Finds the GridObjectManager in the scene.
    /// - Finds the GridManager this hero belongs to.
    /// - Finds an EnemyAI target.
    /// - Converts the enemy's LIVE world position into a grid cell.
    /// - Uses the existing GridPathfinder to create a path.
    /// - Recalculates the path periodically as the enemy moves.
    /// - Respects elevation, climbing, dropping, terrain and blocking objects.
    /// </summary>
    public class HeroAI : MonoBehaviour
    {
        // =========================================================
        // TARGET
        // =========================================================

        [Header("Target")]

        [Tooltip(
            "If assigned, the hero will chase this specific enemy. " +
            "Leave empty to automatically find the closest EnemyAI.")]
        [SerializeField]
        private EnemyAI targetEnemy;

        [Tooltip(
            "Automatically search for an enemy when there is no target.")]
        public bool automaticallyFindEnemy = true;

        [Tooltip(
            "How far away the hero can search for enemies. " +
            "Use Infinity to search the whole scene.")]
        public float enemySearchRange = Mathf.Infinity;


        // =========================================================
        // GRID
        // =========================================================

        [Header("Grid")]

        [Tooltip(
            "Normally found automatically. Leave empty because the Hero " +
            "is instantiated from a prefab.")]
        private GridManager grid;

        [Tooltip(
            "Normally found automatically in the scene.")]
        private GridObjectManager objectManager;


        // =========================================================
        // MOVEMENT
        // =========================================================

        [Header("Movement")]

        [Min(0.01f)]
        public float moveSpeed = 3f;

        [Tooltip(
            "Maximum elevation difference the hero can climb in one step.")]
        public int maxClimbableElevation = 1;

        [Tooltip(
            "Maximum elevation difference the hero can drop in one step.")]
        public int maxDropElevation = 2;

        [Tooltip(
            "Distance from a waypoint before the hero considers it reached.")]
        public float waypointReachedThreshold = 0.05f;

        [Tooltip(
            "Distance from the enemy at which the hero stops moving.")]
        public float attackDistance = 1.5f;


        // =========================================================
        // REPATHE
        // =========================================================

        [Header("Repathing")]

        [Tooltip(
            "How often the hero recalculates the path to the enemy.")]
        [Min(0.05f)]
        public float repathInterval = 0.25f;

        [Tooltip(
            "Also recalculate when the enemy changes grid cell.")]
        public bool repathWhenEnemyChangesCell = true;


        // =========================================================
        // ROTATION
        // =========================================================

        [Header("Rotation")]

        public bool rotateTowardsMovement = true;

        public float rotationSpeedDegrees = 540f;


        // =========================================================
        // STUCK
        // =========================================================

        [Header("Stuck Detection")]

        public bool useStuckDetection = true;

        public float stuckCheckTime = 1.5f;

        public float minimumMovementWhileMoving = 0.05f;


        // =========================================================
        // DEBUG
        // =========================================================

        [Header("Debug")]

        public bool debugLogging = true;

        public bool drawPath = true;


        // =========================================================
        // STATE
        // =========================================================

        private enum State
        {
            FindingTarget,
            Moving,
            Attacking,
            NoPath
        }

        private State state = State.FindingTarget;

        private List<Vector2Int> currentPath;

        private int pathIndex;

        private float repathTimer;

        private float stuckTimer;

        private Vector3 lastPosition;

        private Vector2Int lastEnemyCell;

        private bool hasLastEnemyCell;

        private GridManager lastKnownGrid;


        // =========================================================
        // PUBLIC ACCESS
        // =========================================================

        /// <summary>
        /// Current enemy being chased.
        /// </summary>
        public EnemyAI CurrentTarget => targetEnemy;

        /// <summary>
        /// Current path calculated by GridPathfinder.
        /// </summary>
        public IReadOnlyList<Vector2Int> CurrentPath => currentPath;

        /// <summary>
        /// Current grid the hero is using.
        /// </summary>
        public GridManager CurrentGrid => grid;


        // =========================================================
        // START
        // =========================================================

        private void Start()
        {
            lastPosition = transform.position;

            FindSceneManagers();

            FindHeroGrid();

            if (grid == null)
            {
                Debug.LogError(
                    $"[HeroAI] '{name}' could not find the GridManager it belongs to.",
                    this);

                state = State.NoPath;
                return;
            }

            if (automaticallyFindEnemy && targetEnemy == null)
            {
                FindClosestEnemy();
            }

            if (targetEnemy != null)
            {
                RecalculatePath();
            }
            else
            {
                state = State.FindingTarget;
            }
        }


        // =========================================================
        // UPDATE
        // =========================================================

        private void Update()
        {
            switch (state)
            {
                case State.FindingTarget:
                    UpdateFindingTarget();
                    break;

                case State.Moving:
                    UpdateMoving();
                    break;

                case State.Attacking:
                    UpdateAttacking();
                    break;

                case State.NoPath:
                    UpdateNoPath();
                    break;
            }
        }


        // =========================================================
        // FIND SCENE MANAGERS
        // =========================================================

        private void FindSceneManagers()
        {
            objectManager =
                FindFirstObjectByType<GridObjectManager>();

            if (objectManager == null && debugLogging)
            {
                Debug.LogWarning(
                    $"[HeroAI] '{name}' could not find GridObjectManager in the scene.",
                    this);
            }
        }


        // =========================================================
        // FIND HERO GRID
        // =========================================================

        private void FindHeroGrid()
        {
            /*
             * First try to identify the GridObjectView that was added
             * when GridObjectManager spawned this Hero.
             */

            GridObjectView view =
                GetComponent<GridObjectView>();

            if (view == null)
            {
                view =
                    GetComponentInChildren<GridObjectView>();
            }

            if (view != null)
            {
                grid = view.OwnerGrid;

                if (grid != null)
                {
                    lastKnownGrid = grid;

                    if (debugLogging)
                    {
                        Debug.Log(
                            $"[HeroAI] '{name}' belongs to grid '{grid.name}' " +
                            $"through GridObjectView.",
                            this);
                    }

                    return;
                }
            }


            /*
             * Fallback:
             *
             * If the Hero prefab doesn't have GridObjectView for some reason,
             * find the closest valid grid cell.
             */

            GridManager[] allGrids =
                FindObjectsByType<GridManager>(
                    FindObjectsSortMode.None);

            float bestDistance =
                float.MaxValue;

            GridManager bestGrid = null;

            foreach (GridManager candidate in allGrids)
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

                GridCellData data =
                    candidate.GetCell(
                        cell.x,
                        cell.y);

                if (data == null)
                    continue;

                Vector3 center =
                    candidate.GetCellCenterWorldPosition(
                        cell.x,
                        cell.y,
                        data.elevation);

                float distance =
                    (transform.position - center).sqrMagnitude;

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestGrid = candidate;
                }
            }

            grid = bestGrid;
            lastKnownGrid = grid;

            if (debugLogging && grid != null)
            {
                Debug.Log(
                    $"[HeroAI] '{name}' found grid '{grid.name}' " +
                    $"using fallback detection.",
                    this);
            }
        }


        // =========================================================
        // FIND ENEMY
        // =========================================================

        private void UpdateFindingTarget()
        {
            if (targetEnemy != null)
            {
                RecalculatePath();
                return;
            }

            if (!automaticallyFindEnemy)
                return;

            FindClosestEnemy();

            if (targetEnemy != null)
            {
                RecalculatePath();
            }
        }


        private void FindClosestEnemy()
        {
            EnemyAI[] enemies =
                FindObjectsByType<EnemyAI>(
                    FindObjectsSortMode.None);

            EnemyAI closest = null;

            float bestDistanceSqr =
                enemySearchRange == Mathf.Infinity
                    ? float.MaxValue
                    : enemySearchRange * enemySearchRange;

            foreach (EnemyAI enemy in enemies)
            {
                if (enemy == null)
                    continue;

                float distanceSqr =
                    (enemy.transform.position -
                     transform.position).sqrMagnitude;

                if (distanceSqr < bestDistanceSqr)
                {
                    bestDistanceSqr = distanceSqr;
                    closest = enemy;
                }
            }

            targetEnemy = closest;

            if (targetEnemy != null)
            {
                if (debugLogging)
                {
                    Debug.Log(
                        $"[HeroAI] '{name}' targeting enemy '{targetEnemy.name}'.",
                        this);
                }
            }
        }


        // =========================================================
        // MOVEMENT UPDATE
        // =========================================================

        private void UpdateMoving()
        {
            if (targetEnemy == null)
            {
                state = State.FindingTarget;
                return;
            }

            /*
             * IMPORTANT:
             *
             * Always use targetEnemy.transform.position here.
             *
             * We do NOT store the enemy's position permanently.
             */

            Vector3 liveEnemyPosition =
                targetEnemy.transform.position;

            float distanceToEnemy =
                Vector3.Distance(
                    transform.position,
                    liveEnemyPosition);

            if (distanceToEnemy <= attackDistance)
            {
                state = State.Attacking;
                currentPath = null;
                pathIndex = 0;
                return;
            }


            /*
             * Repath timer.
             */

            repathTimer -= Time.deltaTime;

            if (repathTimer <= 0f)
            {
                repathTimer = repathInterval;

                if (ShouldRecalculateBecauseEnemyMoved())
                {
                    RecalculatePath();

                    if (state != State.Moving)
                        return;
                }
                else
                {
                    /*
                     * Even if the enemy stayed in the same cell,
                     * recalculate periodically. This handles things like
                     * newly placed walls.
                     */
                    RecalculatePath();

                    if (state != State.Moving)
                        return;
                }
            }


            FollowCurrentPath();


            if (useStuckDetection)
            {
                CheckIfStuck();
            }
        }


        // =========================================================
        // ENEMY MOVED CHECK
        // =========================================================

        private bool ShouldRecalculateBecauseEnemyMoved()
        {
            if (targetEnemy == null || grid == null)
                return true;

            Vector2Int enemyCell =
                WorldToGridCell(
                    grid,
                    targetEnemy.transform.position);

            if (!hasLastEnemyCell)
            {
                lastEnemyCell = enemyCell;
                hasLastEnemyCell = true;
                return true;
            }

            if (enemyCell != lastEnemyCell)
            {
                lastEnemyCell = enemyCell;
                return true;
            }

            return false;
        }


        // =========================================================
        // PATH CALCULATION
        // =========================================================

        private void RecalculatePath()
        {
            if (targetEnemy == null)
            {
                state = State.FindingTarget;
                return;
            }

            /*
             * Check whether the hero still belongs to the same grid.
             */

            GridManager detectedGrid =
                FindGridAtHeroPosition();

            if (detectedGrid != null)
            {
                grid = detectedGrid;
                lastKnownGrid = detectedGrid;
            }

            if (grid == null)
            {
                FindHeroGrid();
            }

            if (grid == null)
            {
                state = State.NoPath;
                return;
            }


            /*
             * Get the Hero's CURRENT cell.
             */

            Vector2Int startCell =
                WorldToGridCell(
                    grid,
                    transform.position);


            /*
             * Get the Enemy's CURRENT cell.
             *
             * This is the important difference from your old version.
             */

            Vector2Int goalCell =
                WorldToGridCell(
                    grid,
                    targetEnemy.transform.position);


            GridCellData startData =
                grid.GetCell(
                    startCell.x,
                    startCell.y);

            GridCellData goalData =
                grid.GetCell(
                    goalCell.x,
                    goalCell.y);


            /*
             * Enemy might currently be on another grid.
             *
             * Your current GridPathfinder intentionally works on one
             * GridManager at a time, so don't try to feed a cell from
             * another grid into this grid's A*.
             */

            GridManager enemyGrid =
                FindGridAtWorldPosition(
                    targetEnemy.transform.position);

            if (enemyGrid != grid)
            {
                /*
                 * Hero and enemy are on different grids.
                 *
                 * We cannot use the existing GridPathfinder to cross
                 * between them because it only receives one GridManager.
                 *
                 * Instead, move toward the nearest point of the enemy's
                 * grid, then once the Hero enters that grid, normal A*
                 * takes over.
                 */

                MoveTowardOtherGrid(enemyGrid);
                return;
            }


            if (startData == null)
            {
                if (debugLogging)
                {
                    Debug.LogWarning(
                        $"[HeroAI] '{name}' start cell ({startCell.x},{startCell.y}) " +
                        $"doesn't contain GridCellData.",
                        this);
                }

                state = State.NoPath;
                return;
            }

            if (goalData == null)
            {
                if (debugLogging)
                {
                    Debug.LogWarning(
                        $"[HeroAI] '{name}' enemy cell ({goalCell.x},{goalCell.y}) " +
                        $"doesn't contain GridCellData.",
                        this);
                }

                state = State.NoPath;
                return;
            }


            /*
             * Existing GridPathfinder.
             *
             * DO NOT CHANGE GridPathfinder.cs.
             */

            List<Vector2Int> path =
                GridPathfinder.FindPath(
                    grid,
                    startCell,
                    goalCell,
                    objectManager,
                    maxClimbableElevation,
                    maxDropElevation);


            if (path == null)
            {
                if (debugLogging)
                {
                    Debug.LogWarning(
                        $"[HeroAI] '{name}' could not find a path to " +
                        $"enemy '{targetEnemy.name}' " +
                        $"from ({startCell.x},{startCell.y}) to " +
                        $"({goalCell.x},{goalCell.y}).",
                        this);
                }

                currentPath = null;
                pathIndex = 0;
                state = State.NoPath;
                return;
            }


            currentPath = path;

            /*
             * If the first path cell is the cell we're currently standing
             * on, skip it.
             */
            pathIndex = 0;

            if (currentPath.Count > 1 &&
                currentPath[0] == startCell)
            {
                pathIndex = 1;
            }


            lastEnemyCell = goalCell;
            hasLastEnemyCell = true;

            repathTimer = repathInterval;

            stuckTimer = 0f;
            lastPosition = transform.position;

            state = State.Moving;


            if (debugLogging)
            {
                Debug.Log(
                    $"[HeroAI] '{name}' calculated path to live enemy position. " +
                    $"Path length: {path.Count}. " +
                    $"Hero cell: ({startCell.x},{startCell.y}), " +
                    $"Enemy cell: ({goalCell.x},{goalCell.y}).",
                    this);
            }
        }


        // =========================================================
        // DIFFERENT GRID
        // =========================================================

        private void MoveTowardOtherGrid(
            GridManager enemyGrid)
        {
            if (enemyGrid == null)
            {
                state = State.NoPath;
                return;
            }

            /*
             * Find the closest cell of the enemy's grid to the Hero.
             */

            Vector2Int closestCell =
                FindClosestCellOnGrid(
                    enemyGrid,
                    transform.position);


            GridCellData cell =
                enemyGrid.GetCell(
                    closestCell.x,
                    closestCell.y);

            if (cell == null)
            {
                state = State.NoPath;
                return;
            }


            Vector3 targetPosition =
                enemyGrid.GetCellCenterWorldPosition(
                    closestCell.x,
                    closestCell.y,
                    cell.elevation);


            /*
             * Don't use the enemy's old position.
             *
             * We are only using this point to get onto the enemy's grid.
             */

            RotateTowards(targetPosition);

            transform.position =
                Vector3.MoveTowards(
                    transform.position,
                    targetPosition,
                    moveSpeed * Time.deltaTime);


            /*
             * Once we're physically close enough to the enemy grid,
             * detect our new grid and normal A* will take over.
             */

            GridManager currentGrid =
                FindGridAtHeroPosition();

            if (currentGrid == enemyGrid)
            {
                grid = enemyGrid;
                lastKnownGrid = enemyGrid;

                currentPath = null;
                pathIndex = 0;

                RecalculatePath();
            }
        }


        // =========================================================
        // FOLLOW PATH
        // =========================================================

        private void FollowCurrentPath()
        {
            if (currentPath == null)
                return;

            if (pathIndex >= currentPath.Count)
            {
                RecalculatePath();
                return;
            }


            Vector2Int waypoint =
                currentPath[pathIndex];


            GridCellData cell =
                grid.GetCell(
                    waypoint.x,
                    waypoint.y);

            if (cell == null)
            {
                RecalculatePath();
                return;
            }


            Vector3 targetPosition =
                grid.GetCellCenterWorldPosition(
                    waypoint.x,
                    waypoint.y,
                    cell.elevation);


            RotateTowards(targetPosition);


            transform.position =
                Vector3.MoveTowards(
                    transform.position,
                    targetPosition,
                    moveSpeed * Time.deltaTime);


            if (Vector3.Distance(
                    transform.position,
                    targetPosition)
                <= waypointReachedThreshold)
            {
                pathIndex++;


                if (pathIndex >= currentPath.Count)
                {
                    /*
                     * We reached the enemy's last known CELL.
                     *
                     * Don't attack yet unless we're actually close
                     * to the enemy's LIVE position.
                     */

                    if (targetEnemy != null)
                    {
                        float distance =
                            Vector3.Distance(
                                transform.position,
                                targetEnemy.transform.position);

                        if (distance <= attackDistance)
                        {
                            state = State.Attacking;
                        }
                        else
                        {
                            /*
                             * Enemy moved while we were travelling.
                             * Immediately calculate a new path.
                             */
                            RecalculatePath();
                        }
                    }
                }
            }
        }


        // =========================================================
        // ATTACKING
        // =========================================================

        private void UpdateAttacking()
        {
            if (targetEnemy == null)
            {
                state = State.FindingTarget;
                return;
            }


            /*
             * Enemy's LIVE position.
             */

            Vector3 enemyPosition =
                targetEnemy.transform.position;


            float distance =
                Vector3.Distance(
                    transform.position,
                    enemyPosition);


            if (distance > attackDistance)
            {
                state = State.Moving;
                RecalculatePath();
                return;
            }


            /*
             * Keep looking at the enemy.
             */

            RotateTowards(enemyPosition);


            /*
             * Put your actual Hero attack code here later.
             *
             * Example:
             *
             * Attack();
             */
        }


        // =========================================================
        // NO PATH
        // =========================================================

        private void UpdateNoPath()
        {
            if (targetEnemy == null)
            {
                state = State.FindingTarget;
                return;
            }

            repathTimer -= Time.deltaTime;

            if (repathTimer <= 0f)
            {
                repathTimer = repathInterval;

                RecalculatePath();
            }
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
                        $"[HeroAI] '{name}' appears stuck. Recalculating path.",
                        this);
                }

                stuckTimer = 0f;
                lastPosition = transform.position;

                RecalculatePath();
                return;
            }


            stuckTimer = 0f;
            lastPosition = transform.position;
        }


        // =========================================================
        // FIND GRID AT POSITION
        // =========================================================

        private GridManager FindGridAtHeroPosition()
        {
            return FindGridAtWorldPosition(
                transform.position);
        }


        private GridManager FindGridAtWorldPosition(
            Vector3 worldPosition)
        {
            GridManager[] allGrids =
                FindObjectsByType<GridManager>(
                    FindObjectsSortMode.None);

            GridManager closest = null;

            float bestDistance =
                float.MaxValue;


            foreach (GridManager candidate in allGrids)
            {
                if (candidate == null)
                    continue;


                Vector2Int cell =
                    WorldToGridCell(
                        candidate,
                        worldPosition);


                if (!candidate.IsInsideGrid(
                    cell.x,
                    cell.y))
                {
                    continue;
                }


                GridCellData data =
                    candidate.GetCell(
                        cell.x,
                        cell.y);


                if (data == null)
                    continue;


                Vector3 center =
                    candidate.GetCellCenterWorldPosition(
                        cell.x,
                        cell.y,
                        data.elevation);


                float distance =
                    (worldPosition -
                     center).sqrMagnitude;


                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    closest = candidate;
                }
            }


            return closest;
        }


        // =========================================================
        // CLOSEST CELL ON GRID
        // =========================================================

        private Vector2Int FindClosestCellOnGrid(
            GridManager targetGrid,
            Vector3 worldPosition)
        {
            Vector2Int approximate =
                WorldToGridCell(
                    targetGrid,
                    worldPosition);


            Vector2Int best =
                approximate;


            float bestDistance =
                float.MaxValue;


            /*
             * Search the whole grid.
             *
             * This is only used when entering another grid, so it isn't
             * called every frame.
             */

            for (int x = 0;
                 x < targetGrid.width;
                 x++)
            {
                for (int z = 0;
                     z < targetGrid.height;
                     z++)
                {
                    GridCellData cell =
                        targetGrid.GetCell(x, z);


                    if (cell == null)
                        continue;


                    Vector3 center =
                        targetGrid.GetCellCenterWorldPosition(
                            x,
                            z,
                            cell.elevation);


                    float distance =
                        (worldPosition -
                         center).sqrMagnitude;


                    if (distance < bestDistance)
                    {
                        bestDistance = distance;

                        best =
                            new Vector2Int(
                                x,
                                z);
                    }
                }
            }


            return best;
        }


        // =========================================================
        // ROTATION
        // =========================================================

        private void RotateTowards(
            Vector3 targetPosition)
        {
            if (!rotateTowardsMovement)
                return;


            Vector3 direction =
                targetPosition -
                transform.position;


            direction.y = 0f;


            if (direction.sqrMagnitude <
                0.0001f)
            {
                return;
            }


            Quaternion targetRotation =
                Quaternion.LookRotation(
                    direction.normalized,
                    Vector3.up);


            transform.rotation =
                Quaternion.RotateTowards(
                    transform.rotation,
                    targetRotation,
                    rotationSpeedDegrees *
                    Time.deltaTime);
        }


        // =========================================================
        // WORLD -> GRID
        // =========================================================

        private static Vector2Int WorldToGridCell(
            GridManager targetGrid,
            Vector3 worldPosition)
        {
            Vector3 local =
                worldPosition -
                targetGrid.gridOrigin;


            int x =
                Mathf.FloorToInt(
                    local.x /
                    targetGrid.cellSize);


            int z =
                Mathf.FloorToInt(
                    local.z /
                    targetGrid.cellSize);


            return new Vector2Int(
                x,
                z);
        }


        // =========================================================
        // DEBUG GIZMOS
        // =========================================================

        private void OnDrawGizmosSelected()
        {
            if (!drawPath)
                return;


            if (currentPath != null &&
                grid != null)
            {
                Gizmos.color =
                    Color.cyan;


                for (int i = 0;
                     i < currentPath.Count - 1;
                     i++)
                {
                    Vector2Int aCell =
                        currentPath[i];

                    Vector2Int bCell =
                        currentPath[i + 1];


                    GridCellData aData =
                        grid.GetCell(
                            aCell.x,
                            aCell.y);


                    GridCellData bData =
                        grid.GetCell(
                            bCell.x,
                            bCell.y);


                    if (aData == null ||
                        bData == null)
                    {
                        continue;
                    }


                    Vector3 a =
                        grid.GetCellCenterWorldPosition(
                            aCell.x,
                            aCell.y,
                            aData.elevation);


                    Vector3 b =
                        grid.GetCellCenterWorldPosition(
                            bCell.x,
                            bCell.y,
                            bData.elevation);


                    Gizmos.DrawLine(
                        a,
                        b);


                    Gizmos.DrawSphere(
                        a,
                        0.05f);
                }
            }


            /*
             * Draw line to the enemy's LIVE position.
             */

            if (targetEnemy != null)
            {
                Gizmos.color =
                    Color.red;


                Gizmos.DrawLine(
                    transform.position,
                    targetEnemy.transform.position);


                Gizmos.DrawWireSphere(
                    targetEnemy.transform.position,
                    attackDistance);
            }
        }
    }
}