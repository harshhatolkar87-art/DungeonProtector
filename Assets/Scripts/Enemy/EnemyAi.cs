using System;
using System.Collections.Generic;
using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Enemy AI for the custom dungeon grid.
    ///
    /// Behaviour:
    ///
    /// 1. Look for the highest-priority Hero.
    /// 2. If no Hero is available, find the closest reachable TreasureChest.
    /// 3. Use A* while travelling on a grid.
    /// 4. If the target is on another grid, find a safe grid-to-grid transition.
    /// 5. Never freely travel through void.
    /// 6. Loot the chest and destroy it.
    /// 7. Find the closest remaining chest.
    ///
    /// Multiple grids are supported. Grid-to-grid transitions are walked at normal
    /// speed (not an instant teleport): the enemy paths to the local "jump-off"
    /// cell via A*, then physically walks across the gap to the matching cell on
    /// the other grid, and only THEN switches CurrentGrid and resumes real
    /// pathfinding there.
    /// </summary>
    public class EnemyAI : MonoBehaviour
    {
        // =========================================================
        // STATE
        // =========================================================

        private enum State
        {
            MovingToHero,
            MovingToChest,
            MovingToGridTransition,
             MovingToWall,
    AttackingWall,
            CrossingGridGap,
            WaitingAtChest,
            NoPath
        }

        // =========================================================
        // GRID
        // =========================================================

        [Header("Grids")]

        [Tooltip(
            "Grids this enemy can use. " +
            "Leave empty to allow every grid in the scene.")]
        public GridManager[] grids;

        [Tooltip(
            "GridObjectManager containing Heroes, Walls, Traps, etc.")]
        public GridObjectManager objectManager;

        [Tooltip(
            "Maximum physical distance between two grid cells " +
            "for them to be considered a safe grid transition.")]
        [Min(0.1f)]
        public float maxGridTransitionDistance = 1.25f;

        // =========================================================
        // HERO
        // =========================================================

        [Header("Hero Priorities")]

        public HeroPriority[] priorities;

        public bool allowUnlistedHeroes = false;

        public float unlistedHeroRange = 8f;

        // =========================================================
        // MOVEMENT
        // =========================================================

        [Header("Movement")]

        [Min(0.01f)]
        public float moveSpeed = 3f;

        [Min(0)]
        public int maxClimbableElevation = 1;

        [Min(0)]
        public int maxDropElevation = 2;

        [Min(0.001f)]
        public float waypointReachedThreshold = 0.05f;

        public float agentHeightOffset = 0f;

        [Header("Hero Approach Distance")]

        [Tooltip("0 = move directly to the hero. 2 = stop approximately 2-3 cells away.")]
        [Min(0)]
        public int heroStoppingDistanceInCells = 0;

        // =========================================================
        // ROTATION
        // =========================================================

        [Header("Rotation")]

        public bool rotateTowardsMovement = true;

        public float rotationSpeedDegrees = 540f;

        // =========================================================
        // TREASURE
        // =========================================================

        [Header("Treasure")]

        public float waitAtChestDuration = 3f;

        // =========================================================
        // PATHFINDING
        // =========================================================

        [Header("Pathfinding")]

        public float repathInterval = 0.25f;

        public bool repathWhenBlocked = true;

        // =========================================================
        // STUCK
        // =========================================================

        [Header("Stuck Detection")]

        public float stuckCheckTime = 1.5f;

        public float minimumMovementWhileMoving = 0.05f;


        [Header("Wall Breaking")]
public bool canBreakWalls = true;

[Min(0)]
public int wallDamage = 10;

[Min(0.05f)]
public float wallAttackCooldown = 1f;

[Min(0.1f)]
public float wallAttackRange = 1.25f;

private PlacedObjectData currentWallTarget;
private float wallAttackTimer;
private Vector2Int wallApproachCell;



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

        public TreasureChest CurrentChestTarget
        {
            get;
            private set;
        }

        public PlacedObjectData CurrentHeroTarget
        {
            get;
            private set;
        }

        public GridManager CurrentGrid
        {
            get;
            private set;
        }

        public IReadOnlyList<Vector2Int> CurrentPath
        {
            get { return currentPath; }
        }

        public bool IsFollowingHero
        {
            get
            {
                return state == State.MovingToHero;
            }
        }

        // =========================================================
        // HERO PRIORITY
        // =========================================================

        [Serializable]
        public class HeroPriority
        {
            public GridObjectDefinition heroDefinition;

            [Min(0f)]
            public float effectiveRange = 10f;
        }

        // =========================================================
        // INTERNAL STATE
        // =========================================================

        private State state = State.NoPath;

        private List<Vector2Int> currentPath;

        private int pathIndex;

        private float repathTimer;
        private float heroRepathInterval = 1f;

        private float waitTimer;

        private float stuckTimer;

        private Vector3 lastPosition;

        private float autoPivotToFeetOffset;

        private float lastSteerAngle;

        // =========================================================
        // HERO TRACKING
        // =========================================================

        private Vector2Int lastHeroTargetCell;

        private bool hasLastHeroTargetCell;

        // =========================================================
        // GRID TRANSITION
        // =========================================================

        private GridManager transitionTargetGrid;

        private Vector2Int transitionCurrentCell;

        private Vector2Int transitionTargetCell;

        private bool hasGridTransition;

        private float transitionRecheckTimer;

        private PlacedObjectData unreachableHero;
private float unreachableHeroCooldown;

        // =========================================================
        // START
        // =========================================================

        private void Start()
        {
            lastPosition =
                transform.position;

            autoPivotToFeetOffset =
                ComputePivotToFeetOffset();

if (objectManager == null)
{
    objectManager = FindFirstObjectByType<GridObjectManager>();

    if (objectManager == null && debugLogging)
    {
        Debug.LogWarning($"[EnemyAI] '{name}' has no Object Manager assigned and none found in the scene - Walls and other blocking objects will be ignored.", this);
    }
}

            CurrentGrid =
                DetermineCurrentGrid();

            SnapToCurrentCellSurface();

            FindBestTarget();
        }

        // =========================================================
        // UPDATE
        // =========================================================

        private void Update()
        {

            if (unreachableHeroCooldown > 0f)
    unreachableHeroCooldown -= Time.deltaTime;


            switch (state)
            {
                case State.MovingToHero:
                    UpdateMovingToHero();
                    break;

                case State.MovingToChest:
                    UpdateMovingToChest();
                    break;

                case State.MovingToGridTransition:
                    UpdateMovingToGridTransition();
                    break;

                case State.MovingToWall:
    UpdateMovingToWall();
    break;


case State.AttackingWall:
Debug.Log(
    $"[EnemyAI] Applying wall damage: {wallDamage}",
    this);
    UpdateAttackingWall();
    break;

                case State.CrossingGridGap:
                    UpdateCrossingGridGap();
                    break;

                case State.WaitingAtChest:
                    UpdateWaiting();
                    break;


                case State.NoPath:
                    UpdateNoPath();
                    break;
            }
        }

        // =========================================================
        // TARGET SELECTION
        // =========================================================

        private void FindBestTarget()
        {
            PlacedObjectData hero =
                FindHighestPriorityHero();

            if (hero != null)
            {
                StartFollowingHero(hero);
                return;
            }

            FindAndPathToClosestChest();
        }

        // =========================================================
        // HERO SEARCH
        // =========================================================

        private PlacedObjectData FindHighestPriorityHero()
        {
            if (objectManager == null)
                return null;

            if (priorities != null)
            {
                for (int i = 0; i < priorities.Length; i++)
                {
                    HeroPriority priority =
                        priorities[i];

                    if (priority == null)
                        continue;

                    if (priority.heroDefinition == null)
                        continue;

                    PlacedObjectData hero =
                        FindClosestHeroOfDefinition(
                            priority.heroDefinition,
                            priority.effectiveRange);

                    if (hero != null)
                        return hero;
                }
            }

            if (allowUnlistedHeroes)
            {
                return FindClosestAnyHero(
                    unlistedHeroRange);
            }

            return null;
        }

        // =========================================================
        // SPECIFIC HERO
        // =========================================================

        private PlacedObjectData FindClosestHeroOfDefinition(
            GridObjectDefinition definition,
            float range)
        {
            PlacedObjectData closest = null;

          float bestDistanceSqr = float.MaxValue;

            foreach (PlacedObjectData data
                     in objectManager.GetObjectsOfType(
                         GridObjectType.Hero))
            {
                if (data == null)
                    continue;

                if (data.instance == null)
                    continue;

                if (data.definition != definition)
                    continue;

                if (!IsGridAllowed(data.grid))
                    continue;

                if (data == unreachableHero && unreachableHeroCooldown > 0f)
    continue;

                float distance =
                    (data.instance.transform.position -
                     transform.position).sqrMagnitude;

                if (distance <= bestDistanceSqr)
                {
                    bestDistanceSqr =
                        distance;

                    closest =
                        data;
                }
            }

            return closest;
        }

        // =========================================================
        // ANY HERO
        // =========================================================

        private PlacedObjectData FindClosestAnyHero(
            float range)
        {
            PlacedObjectData closest = null;

            float bestDistanceSqr =
                range * range;

            foreach (PlacedObjectData data
                     in objectManager.GetObjectsOfType(
                         GridObjectType.Hero))
            {
                if (data == null ||
                    data.instance == null)
                    continue;

                if (!IsGridAllowed(data.grid))
                    continue;

                if (data == unreachableHero && unreachableHeroCooldown > 0f)
    continue;

                float distance =
                    (data.instance.transform.position -
                     transform.position).sqrMagnitude;

                if (distance <= bestDistanceSqr)
                {
                    bestDistanceSqr =
                        distance;

                    closest =
                        data;
                }
            }

            return closest;
        }

        // =========================================================
        // HERO START
        // =========================================================

        private void StartFollowingHero(
            PlacedObjectData hero)
        {
            if (hero == null ||
                hero.instance == null)
            {
                FindAndPathToClosestChest();
                return;
            }

            CurrentHeroTarget =
                hero;

            CurrentChestTarget =
                null;

            hasLastHeroTargetCell =
                false;

            RecalculateHeroPath();
        }

        // =========================================================
        // HERO UPDATE
        // =========================================================

     private void UpdateMovingToHero()
{
            if (CurrentHeroTarget == null ||
      CurrentHeroTarget.instance == null ||
      !CurrentHeroTarget.instance.activeInHierarchy)
            {
                CurrentHeroTarget = null;
                CurrentChestTarget = null;

                hasLastHeroTargetCell = false;

                FindBestTarget();
                return;
            }


            repathTimer -= Time.deltaTime;

    if (repathTimer <= 0f)
    {
        repathTimer = heroRepathInterval;

        // Always recalculate the path to the hero.
        // This also handles walls appearing on the current path.
        RecalculateHeroPath();

        // RecalculateHeroPath can change the state to:
        // MovingToGridTransition, CrossingGridGap, NoPath, etc.
        if (state != State.MovingToHero)
            return;
    }

    FollowCurrentPath();
    CheckIfStuck();
}
        // =========================================================
        // HERO GRID
        // =========================================================

        private GridManager GetHeroGrid()
        {
            if (CurrentHeroTarget == null)
                return null;

            if (CurrentHeroTarget.grid != null)
                return CurrentHeroTarget.grid;

            return FindGridAtWorldPosition(
                CurrentHeroTarget.instance.transform.position);
        }

        // =========================================================
        // HERO RANGE
        // =========================================================

        private bool IsCurrentHeroStillInRange()
        {
            if (CurrentHeroTarget == null ||
                CurrentHeroTarget.instance == null)
                return false;

            float range =
                GetPriorityRange(
                    CurrentHeroTarget.definition);

            if (range < 0f)
            {
                return allowUnlistedHeroes &&
                       Vector3.Distance(
                           transform.position,
                           CurrentHeroTarget.instance.transform.position)
                       <= unlistedHeroRange;
            }

            return Vector3.Distance(
                       transform.position,
                       CurrentHeroTarget.instance.transform.position)
                   <= range;
        }

        // =========================================================
        // PRIORITY RANGE
        // =========================================================

        private float GetPriorityRange(
            GridObjectDefinition definition)
        {
            if (priorities == null)
                return -1f;

            foreach (HeroPriority priority in priorities)
            {
                if (priority == null)
                    continue;

                if (priority.heroDefinition == definition)
                    return priority.effectiveRange;
            }

            return -1f;
        }


private Vector2Int FindClosestCellOnGrid(
    GridManager targetGrid,
    Vector3 worldPosition)
{
    Vector2Int approximate =
        WorldToGridCell(
            targetGrid,
            worldPosition);

    Vector2Int best = approximate;

    float bestDistance = float.MaxValue;

    for (int x = 0; x < targetGrid.width; x++)
    {
        for (int z = 0; z < targetGrid.height; z++)
        {
            GridCellData cell =
                targetGrid.GetCell(x, z);

            if (cell == null)
                continue;

            // Only use cells that the enemy can actually walk onto.
            if (!GridPathfinder.IsCellWalkable(
                    targetGrid,
                    objectManager,
                    new Vector2Int(x, z)))
            {
                continue;
            }

            Vector3 center =
                targetGrid.GetCellCenterWorldPosition(
                    x,
                    z,
                    cell.elevation);

            float distance =
                (worldPosition - center).sqrMagnitude;

            if (distance < bestDistance)
            {
                bestDistance = distance;

                best =
                    new Vector2Int(x, z);
            }
        }
    }

    return best;
}


private bool IsDefiniteNonWalkable(
    Vector3 worldPosition,
    GridManager gridA,
    GridManager gridB)
{
    if (CheckGrid(gridA))
        return true;

    if (gridB != gridA && CheckGrid(gridB))
        return true;

    return false;

    bool CheckGrid(GridManager candidate)
    {
        if (candidate == null)
            return false;

        Vector2Int cell =
            WorldToGridCell(
                candidate,
                worldPosition);

        if (!candidate.IsInsideGrid(cell.x, cell.y))
            return false;

        GridCellData cellData =
            candidate.GetCell(cell.x, cell.y);

        if (cellData == null)
            return false;

        return !GridPathfinder.IsCellWalkable(
            candidate,
            objectManager,
            cell);
    }
}




private Vector3 ComputeSteeredStep(
    Vector3 currentPosition,
    Vector3 targetPosition,
    float stepDistance,
    GridManager gridA,
    GridManager gridB)
{
    Vector3 toTarget =
        targetPosition - currentPosition;

    toTarget.y = 0f;

    if (toTarget.sqrMagnitude < 0.0001f)
        return currentPosition;

    Vector3 direction =
        toTarget.normalized;

    float[] angleOffsets =
    {
        0f, 20f, -20f,
        40f, -40f,
        60f, -60f,
        80f, -80f,
        100f, -100f,
        120f, -120f,
        140f, -140f,
        160f, -160f
    };

    bool foundAny = false;

    float bestAngle = 0f;
    Vector3 bestPos = currentPosition;
    float bestDistance = float.MaxValue;

    bool persistedValid = false;
    Vector3 persistedPos = currentPosition;
    float persistedDistance = float.MaxValue;

    foreach (float angle in angleOffsets)
    {
        Vector3 candidateDir =
            Quaternion.Euler(0f, angle, 0f) * direction;

        Vector3 candidatePos =
            currentPosition +
            candidateDir * stepDistance;

        candidatePos.y = targetPosition.y;

        if (IsDefiniteNonWalkable(
                candidatePos,
                gridA,
                gridB))
        {
            continue;
        }

        foundAny = true;

        float distance =
            Vector3.Distance(
                candidatePos,
                targetPosition);

        if (distance < bestDistance)
        {
            bestDistance = distance;
            bestPos = candidatePos;
            bestAngle = angle;
        }

        if (Mathf.Approximately(
                angle,
                lastSteerAngle))
        {
            persistedValid = true;
            persistedDistance = distance;
            persistedPos = candidatePos;
        }
    }

    if (!foundAny)
        return currentPosition;

    if (persistedValid &&
        persistedDistance <=
        bestDistance + stepDistance * 0.5f)
    {
        return persistedPos;
    }

    lastSteerAngle = bestAngle;

    return bestPos;
}


        // =========================================================
        // HERO PATH
        // =========================================================

        private void RecalculateHeroPath()
        {
            if (CurrentHeroTarget == null ||
                CurrentHeroTarget.instance == null)
                return;

            GridManager heroGrid =
                GetHeroGrid();

            CurrentGrid =
                DetermineCurrentGrid();

            if (heroGrid == null ||
                CurrentGrid == null)
            {
                SetNoPath();
                return;
            }

            /*
             * SAME GRID
             */
            if (heroGrid == CurrentGrid)
            {
                Vector2Int start =
    WorldToGridCell(
        CurrentGrid,
        transform.position);

                Vector2Int goal =
                    WorldToGridCell(
                        CurrentGrid,
                        CurrentHeroTarget.instance.transform.position);

                List<Vector2Int> path;

                if (heroStoppingDistanceInCells > 0)
                {
                    path = FindHeroApproachPath(
                        start,
                        goal);
                }
                else
                {
                    path = GridPathfinder.FindPath(
                        CurrentGrid,
                        start,
                        goal,
                        out GridPathfinder.FailureReason failureReason,
                        objectManager,
                        maxClimbableElevation,
                        maxDropElevation);
                }

                if (path != null)
                {
                    RemoveStartCell(
                        path,
                        start);

                    currentPath =
                        path;

                    pathIndex = 0;

                    state =
                        State.MovingToHero;

                    return;
                }

                if (debugLogging)
                {
                    Debug.LogWarning(
                        $"[EnemyAI] '{name}' could not reach Hero. " +
                        
                        this);
                }

                unreachableHero = CurrentHeroTarget;
unreachableHeroCooldown = 2f;

FindAndPathToClosestChest();
return;
            }

            /*
             * DIFFERENT GRID.
             *
             * We do NOT directly walk through the void.
             *
             * Instead find a legal grid transition.
             */
           if (heroGrid != CurrentGrid)
{
    MoveTowardHeroGrid(heroGrid);
    return;
}
        }

        private List<Vector2Int> FindHeroApproachPath(
    Vector2Int start,
    Vector2Int heroCell)
        {
            List<Vector2Int> bestPath = null;

            int minDistance = heroStoppingDistanceInCells;
            int maxDistance = heroStoppingDistanceInCells + 1;

            // Search for reachable cells 2-3 cells away.
            for (int distance = minDistance;
                 distance <= maxDistance;
                 distance++)
            {
                for (int x = -distance; x <= distance; x++)
                {
                    for (int z = -distance; z <= distance; z++)
                    {
                        // Only search the outer ring for this distance.
                        if (Mathf.Max(
                            Mathf.Abs(x),
                            Mathf.Abs(z)) != distance)
                        {
                            continue;
                        }

                        Vector2Int candidate =
                            heroCell + new Vector2Int(x, z);

                        if (!CurrentGrid.IsInsideGrid(
                            candidate.x,
                            candidate.y))
                        {
                            continue;
                        }

                        if (!GridPathfinder.IsCellWalkable(
                            CurrentGrid,
                            objectManager,
                            candidate))
                        {
                            continue;
                        }

                        List<Vector2Int> path =
                            GridPathfinder.FindPath(
                                CurrentGrid,
                                start,
                                candidate,
                                out GridPathfinder.FailureReason failureReason,
                                objectManager,
                                maxClimbableElevation,
                                maxDropElevation);

                        if (path == null)
                            continue;

                        if (bestPath == null ||
                            path.Count < bestPath.Count)
                        {
                            bestPath = path;
                        }
                    }
                }
            }

            // Fallback if no suitable ranged position is reachable.
            if (bestPath == null)
            {
                Debug.LogWarning(
                    $"[EnemyAI] '{name}' couldn't find a ranged position. " +
                    "Falling back to the hero's cell.",
                    this
                );

                bestPath = GridPathfinder.FindPath(
                    CurrentGrid,
                    start,
                    heroCell,
                    out GridPathfinder.FailureReason failureReason,
                    objectManager,
                    maxClimbableElevation,
                    maxDropElevation);
            }

            return bestPath;
        }

        // =========================================================
        // CHEST SEARCH
        // =========================================================

        private void FindAndPathToClosestChest(
            TreasureChest excludeChest = null)
        {
            CurrentHeroTarget = null;

            CurrentGrid =
                DetermineCurrentGrid();

            List<TreasureChest> chests =
                new List<TreasureChest>();

            foreach (TreasureChest chest
                     in TreasureChest.All)
            {
                if (chest == null)
                    continue;

                if (chest == excludeChest)
                    continue;

                if (!IsGridAllowed(chest.grid))
                    continue;

                chests.Add(chest);
            }

            /*
             * IMPORTANT:
             *
             * Sort by REAL WORLD DISTANCE first.
             *
             * This prevents the enemy from becoming confused
             * between two chests.
             */
            chests.Sort(
                (a, b) =>
                    (a.transform.position -
                     transform.position).sqrMagnitude
                    .CompareTo(
                    (b.transform.position -
                     transform.position).sqrMagnitude));

            /*
             * Try every chest in closest-first order.
             *
             * If closest chest is unreachable, try next chest.
             */
            foreach (TreasureChest chest in chests)
            {
                if (TryPathToChest(chest))
                    return;
            }

            /*
             * If the excluded chest was the only chest,
             * allow it as a fallback.
             */
            if (excludeChest != null &&
                excludeChest != null &&
                IsGridAllowed(excludeChest.grid))
            {
                if (TryPathToChest(excludeChest))
                    return;
            }


            // Normal routes to all candidate chests failed.
// Check whether breaking a wall can open a route.

if (canBreakWalls && objectManager != null && CurrentGrid != null)
{
    Vector2Int currentCell = WorldToGridCell(
        CurrentGrid,
        transform.position);

    // Copy the normal chest candidates.
    List<TreasureChest> wallCandidates =
        new List<TreasureChest>(chests);

    // Also consider the excluded chest, if one exists.
    if (excludeChest != null &&
        !wallCandidates.Contains(excludeChest))
    {
        wallCandidates.Add(excludeChest);
    }

    if (TryStartWallBreaking(currentCell, wallCandidates))
        return;
}


SetNoPath();

            
        }



private static readonly Vector2Int[] WallDirections =
{
    Vector2Int.up,
    Vector2Int.right,
    Vector2Int.down,
    Vector2Int.left
};



private bool TryStartWallBreaking(
    Vector2Int startCell,
    List<TreasureChest> candidates)
{
    if (CurrentGrid == null || objectManager == null)
        return false;

    foreach (TreasureChest chest in candidates)
    {
        if (chest == null || chest.grid != CurrentGrid)
            continue;

        Vector2Int goal = new Vector2Int(
            chest.GridX,
            chest.GridZ);

        List<Vector2Int> possiblePath =
            FindPathIgnoringWalls(startCell, goal);

        if (possiblePath == null)
            continue;

        foreach (Vector2Int wallCell in possiblePath)
        {
            PlacedObjectData wall = objectManager.GetObjectAt(
                CurrentGrid, wallCell.x, wallCell.y);

            if (wall == null ||
                wall.instance == null ||
                !(wall.definition is WallDefinition definition) ||
                !definition.BlocksMovement)
                continue;

            foreach (Vector2Int direction in WallDirections)
            {
                Vector2Int approach = wallCell + direction;

                if (!IsCellWalkable(CurrentGrid, approach))
                    continue;

                List<Vector2Int> path = GridPathfinder.FindPath(
                    CurrentGrid,
                    startCell,
                    approach,
                    out _,
                    objectManager,
                    maxClimbableElevation,
                    maxDropElevation);

                if (path == null)
                    continue;

                RemoveStartCell(path, startCell);

                CurrentChestTarget = chest;
                CurrentHeroTarget = null;
                currentWallTarget = wall;
                wallApproachCell = approach;
                currentPath = path;
                pathIndex = 0;
                wallAttackTimer = 0f;
                repathTimer = repathInterval;
                stuckTimer = 0f;
                lastPosition = transform.position;

                state = path.Count == 0
                    ? State.AttackingWall
                    : State.MovingToWall;

                if (debugLogging)
                {
                    Debug.Log(
                        $"[EnemyAI] Moving to wall at " +
                        $"({wallCell.x}, {wallCell.y}) to reach " +
                        $"chest '{chest.name}'.",
                        this);
                }

                return true;
            }
        }
    }

    return false;
}

private List<Vector2Int> FindPathIgnoringWalls(
    Vector2Int start,
    Vector2Int goal)
{
            if (CurrentGrid == null ||
            !IsWalkableIgnoringWalls(start, goal) ||
            !IsWalkableIgnoringWalls(goal, goal))
                return null;

            Queue<Vector2Int> queue = new Queue<Vector2Int>();
    HashSet<Vector2Int> visited = new HashSet<Vector2Int>();
    Dictionary<Vector2Int, Vector2Int> parent =
        new Dictionary<Vector2Int, Vector2Int>();

    queue.Enqueue(start);
    visited.Add(start);

    while (queue.Count > 0)
    {
        Vector2Int current = queue.Dequeue();

        if (current == goal)
            break;

        GridCellData currentData =
            CurrentGrid.GetCell(current.x, current.y);

        foreach (Vector2Int direction in WallDirections)
        {
            Vector2Int next = current + direction;

                    if (visited.Contains(next) ||
             !IsWalkableIgnoringWalls(next, goal))
                        continue;

                    GridCellData nextData =
                CurrentGrid.GetCell(next.x, next.y);

            if (currentData == null || nextData == null)
                continue;

            int difference =
                nextData.elevation - currentData.elevation;

            if (difference > maxClimbableElevation ||
                -difference > maxDropElevation)
                continue;

            visited.Add(next);
            parent[next] = current;
            queue.Enqueue(next);
        }
    }

    if (!visited.Contains(goal))
        return null;

    List<Vector2Int> path = new List<Vector2Int>();
    Vector2Int step = goal;
    path.Add(step);

    while (step != start)
    {
        if (!parent.TryGetValue(step, out Vector2Int previous))
            return null;

        step = previous;
        path.Add(step);
    }

    path.Reverse();
    return path;
}

        private bool IsWalkableIgnoringWalls(
            Vector2Int cell,
            Vector2Int goal)
        {
            if (CurrentGrid == null ||
                !CurrentGrid.IsInsideGrid(cell.x, cell.y))
                return false;

            GridCellData data =
                CurrentGrid.GetCell(cell.x, cell.y);

            if (data == null)
                return false;

            GridLayerDefinition layer =
                CurrentGrid.GetLayerDefinition(data.layerType);

            if (layer != null && !layer.walkable)
                return false;

            PlacedObjectData placed =
                objectManager.GetObjectAt(
                    CurrentGrid, cell.x, cell.y);

            // Walls are allowed during this search.
            // The destination is also allowed because it may contain
            // the treasure chest itself.
            if (placed != null &&
                placed.definition != null &&
                placed.definition.BlocksMovement &&
                !(placed.definition is WallDefinition) &&
                cell != goal)
            {
                return false;
            }

            return true;
        }

        private void UpdateMovingToWall()
{
    Debug.Log(
    $"[EnemyAI] UpdateAttackingWall called. " +
    $"Wall target exists: {currentWallTarget != null}",
    this);
    if (currentWallTarget == null ||
        currentWallTarget.instance == null ||
        CurrentGrid == null)
    {
        ClearWallTarget();
        FindAndPathToClosestChest();
        return;
    }

    // Heroes retain priority over wall breaking.
    PlacedObjectData hero = FindHighestPriorityHero();

    if (hero != null)
    {
        ClearWallTarget();
        StartFollowingHero(hero);
        return;
    }

    // Handle arrival before validating the path.
    if (currentPath == null || pathIndex >= currentPath.Count)
    {

        Debug.Log(
        $"[EnemyAI] Reached wall approach point. " +
        $"Switching to AttackingWall. Target exists: " +
        $"{currentWallTarget != null}",
        this);
        state = State.AttackingWall;
        wallAttackTimer = 0f;
        return;
    }

    repathTimer -= Time.deltaTime;

    if (repathTimer <= 0f)
    {
        repathTimer = repathInterval;

        if (repathWhenBlocked && !CurrentPathStillValid())
        {
            ClearWallTarget();
            FindAndPathToClosestChest();
            return;
        }
    }

    FollowCurrentPath();

    if (pathIndex >= currentPath.Count)
    {
        state = State.AttackingWall;
        wallAttackTimer = 0f;
        return;
    }

    CheckIfStuck();
}

private void UpdateAttackingWall()
{
    if (currentWallTarget == null ||
        objectManager == null ||
        CurrentGrid == null)
    {
        ClearWallTarget();
        FindAndPathToClosestChest();
        return;
    }

    PlacedObjectData wall = objectManager.GetObjectAt(
        currentWallTarget.grid,
        currentWallTarget.x,
        currentWallTarget.z);

    if (wall == null ||
        wall != currentWallTarget ||
        wall.instance == null ||
        !(wall.definition is WallDefinition definition) ||
        !definition.BlocksMovement)
    {
        ClearWallTarget();
        FindAndPathToClosestChest();
        return;
    }

    // Heroes can interrupt an attack.
    PlacedObjectData hero = FindHighestPriorityHero();

    if (hero != null)
    {
        ClearWallTarget();
        StartFollowingHero(hero);
        return;
    }

    Vector3 wallPosition = wall.instance.transform.position;

    Vector2 enemyXZ = new Vector2(
        transform.position.x,
        transform.position.z);

    Vector2 wallXZ = new Vector2(
        wallPosition.x,
        wallPosition.z);

    // Reapproach if the enemy is no longer within attack range.
    if (Vector2.Distance(enemyXZ, wallXZ) > wallAttackRange)
    {
        Vector2Int start = WorldToGridCell(
            CurrentGrid, transform.position);

        List<Vector2Int> path = GridPathfinder.FindPath(
            CurrentGrid,
            start,
            wallApproachCell,
            out _,
            objectManager,
            maxClimbableElevation,
            maxDropElevation);

        if (path == null)
        {
            ClearWallTarget();
            FindAndPathToClosestChest();
            return;
        }

        RemoveStartCell(path, start);

        currentPath = path;
        pathIndex = 0;

        state = path.Count == 0
            ? State.AttackingWall
            : State.MovingToWall;

        return;
    }

    RotateTowards(wallPosition);

    wallAttackTimer -= Time.deltaTime;

    if (wallAttackTimer > 0f)
        return;

    wallAttackTimer = Mathf.Max(0.05f, wallAttackCooldown);

    WallHealth health = wall.instance.GetComponent<WallHealth>();

    if (health == null)
        health = wall.instance.AddComponent<WallHealth>();

    health.Initialize(definition.maxHealth);

    bool destroyed = health.TakeDamage(wallDamage);

    if (debugLogging)
    {
        Debug.Log(
            $"[EnemyAI] Hit wall for {wallDamage} damage. " +
            $"Remaining health: {health.CurrentHealth}.",
            this);
    }

    Debug.Log(
    $"[EnemyAI] Wall health: {health.CurrentHealth} / " +
    $"{definition.maxHealth}, Destroyed: {destroyed}",
    this);

    if (!destroyed)
        return;

    GridManager wallGrid = wall.grid;
    int wallX = wall.x;
    int wallZ = wall.z;

    objectManager.RemoveObjectAt(wallGrid, wallX, wallZ);

    ClearWallTarget();
    currentPath = null;
    pathIndex = 0;

    // Recalculate the route after the wall is removed.
    FindAndPathToClosestChest();
}

private void ClearWallTarget()
{
    currentWallTarget = null;
    wallAttackTimer = 0f;
}

        // =========================================================
        // TRY CHEST
        // =========================================================

        private bool TryPathToChest(
            TreasureChest chest)
        {
            if (chest == null ||
                chest.grid == null)
                return false;

            GridManager chestGrid =
                chest.grid;

            CurrentGrid =
                DetermineCurrentGrid();

            if (CurrentGrid == null)
                return false;

            /*
             * SAME GRID
             */
            if (chestGrid == CurrentGrid)
            {
                Vector2Int start =
                    WorldToGridCell(
                        CurrentGrid,
                        transform.position);

                Vector2Int goal =
                    new Vector2Int(
                        chest.GridX,
                        chest.GridZ);

                List<Vector2Int> path =
                    GridPathfinder.FindPath(
                        CurrentGrid,
                        start,
                        goal,
                        out GridPathfinder.FailureReason failureReason,
                        objectManager,
                        maxClimbableElevation,
                        maxDropElevation);

                if (path == null)
                    return false;

                RemoveStartCell(
                    path,
                    start);

                CurrentChestTarget =
                    chest;

                currentPath =
                    path;

                pathIndex = 0;

                state =
                    State.MovingToChest;

                stuckTimer = 0f;

                return true;
            }

            /*
             * DIFFERENT GRID
             */
            return TryCreateGridTransition(
                chestGrid,
                chest.transform.position,
                chest);
        }

        // =========================================================
        // CREATE GRID TRANSITION
        // =========================================================

        private bool TryCreateGridTransition(
            GridManager targetGrid,
            Vector3 targetWorldPosition,
            TreasureChest chestTarget = null)
        {
            if (targetGrid == null)
                return false;

            if (!IsGridAllowed(targetGrid))
                return false;

            if (CurrentGrid == null)
                return false;

            Vector2Int currentCell =
                WorldToGridCell(
                    CurrentGrid,
                    transform.position);

            /*
             * Find closest pair of walkable cells:
             *
             * current grid -> target grid
             *
             * The two cells must be physically close.
             */




            /*
             * First navigate on the CURRENT grid to the
             * transition cell.
             */
            List<Vector2Int> path;

            if (!TryFindReachableGridTransition(
                  CurrentGrid,
                  targetGrid,
                  currentCell,
                  out transitionCurrentCell,
                  out transitionTargetCell,
                  out path))
            {
                if (debugLogging)
                {
                    Debug.LogWarning(
                        $"[EnemyAI] '{name}' cannot find a reachable " +
                        $"transition from '{CurrentGrid.name}' " +
                        $"to '{targetGrid.name}'.",
                        this);
                }

                return false;
            }

            if (path == null)
            {
                // Existing warning...
                return false;
            }

            RemoveStartCell(
                path,
                currentCell);

            transitionTargetGrid =
                targetGrid;
            transitionRecheckTimer = repathInterval;

            hasGridTransition = true;

            if (chestTarget != null)
                CurrentChestTarget =
                    chestTarget;

            /*
             * If already at the transition cell, start walking across
             * the gap immediately - never teleport, even in this case.
             */
            if (path.Count == 0)
            {
                BeginCrossingGridGap();

                return true;
            }

            currentPath =
                path;

            pathIndex = 0;

            state =
                State.MovingToGridTransition;

            return true;
        }



        // =========================================================
        // FIND SAFE GRID TRANSITION
        // =========================================================

        private struct GridTransitionCandidate
        {
            public Vector2Int fromCell;
            public Vector2Int toCell;
            public float distanceSqr;
        }

        private bool TryFindReachableGridTransition(
            GridManager fromGrid,
            GridManager toGrid,
            Vector2Int startCell,
            out Vector2Int fromCell,
            out Vector2Int toCell,
            out List<Vector2Int> selectedPath)
        {
            fromCell = default;
            toCell = default;
            selectedPath = null;

            if (fromGrid == null || toGrid == null)
                return false;

            List<GridTransitionCandidate> candidates =
                new List<GridTransitionCandidate>();

            float maxDistanceSqr =
                maxGridTransitionDistance *
                maxGridTransitionDistance;

            // Find every physically safe pair of cells.
            for (int x1 = 0; x1 < fromGrid.width; x1++)
            {
                for (int z1 = 0; z1 < fromGrid.height; z1++)
                {
                    Vector2Int a = new Vector2Int(x1, z1);

                    if (!IsCellWalkable(fromGrid, a))
                        continue;

                    Vector3 aWorld =
                        GetCellSurfacePosition(fromGrid, a);

                    for (int x2 = 0; x2 < toGrid.width; x2++)
                    {
                        for (int z2 = 0; z2 < toGrid.height; z2++)
                        {
                            Vector2Int b = new Vector2Int(x2, z2);

                            if (!IsCellWalkable(toGrid, b))
                                continue;

                            Vector3 bWorld =
                                GetCellSurfacePosition(toGrid, b);

                            float gridDistanceSqr =
     (aWorld - bWorld).sqrMagnitude;

                            if (gridDistanceSqr > maxDistanceSqr)
                                continue;

                            // Distance from the enemy to the transition cell.
                            float enemyDistanceSqr =
                                (transform.position - aWorld).sqrMagnitude;

                            candidates.Add(new GridTransitionCandidate
                            {
                                fromCell = a,
                                toCell = b,
                                distanceSqr = enemyDistanceSqr
                            });
                        }
                    }
                }
            }

            // Try physically closest transitions first.
            candidates.Sort(
                (a, b) => a.distanceSqr.CompareTo(b.distanceSqr));

            // Test whether the enemy can actually reach each candidate.
            foreach (GridTransitionCandidate candidate in candidates)
            {
                List<Vector2Int> path =
                    GridPathfinder.FindPath(
                        fromGrid,
                        startCell,
                        candidate.fromCell,
                        out _,
                        objectManager,
                        maxClimbableElevation,
                        maxDropElevation);

                if (path == null)
                    continue;

                // This transition is both physically safe and reachable.
                fromCell = candidate.fromCell;
                toCell = candidate.toCell;
                selectedPath = path;

                if (debugLogging)
                {
                    Debug.Log(
                        $"[EnemyAI] Found reachable grid transition. " +
                        $"From ({fromCell.x}, {fromCell.y}) " +
                        $"to ({toCell.x}, {toCell.y}).",
                        this);
                }

                return true;
            }

            return false;
        }

        private bool RefreshGridTransition()
        {
            if (CurrentGrid == null || transitionTargetGrid == null)
                return false;

            Vector2Int currentCell =
                WorldToGridCell(CurrentGrid, transform.position);

            if (!TryFindReachableGridTransition(
                CurrentGrid,
                transitionTargetGrid,
                currentCell,
                out Vector2Int newFromCell,
                out Vector2Int newToCell,
                out List<Vector2Int> newPath))
            {
                if (debugLogging)
                {
                    Debug.LogWarning(
                        $"[EnemyAI] No reachable transition currently available. " +
                        $"Searching again...",
                        this);
                }

                return false;
            }

            transitionCurrentCell = newFromCell;
            transitionTargetCell = newToCell;

            RemoveStartCell(newPath, currentCell);

            currentPath = newPath;
            pathIndex = 0;

            if (debugLogging)
            {
                Debug.Log(
                    $"[EnemyAI] Transition refreshed. " +
                    $"New cell: ({newFromCell.x}, {newFromCell.y})",
                    this);
            }

            return true;
        }

        // =========================================================
        // UPDATE GRID TRANSITION (walk to local jump-off cell)
        // =========================================================

        private void UpdateMovingToGridTransition()
        {


            /*
             * Hero gets priority even during transition.
             */

            if (FindHighestPriorityHero() != null)
            {
                FindBestTarget();
                return;
            }
            PlacedObjectData hero =
                FindHighestPriorityHero();

           if (hero != null && hero != CurrentHeroTarget)
{
    StartFollowingHero(hero);
    return;
}

            transitionRecheckTimer -= Time.deltaTime;

            if (transitionRecheckTimer <= 0f)
            {
                transitionRecheckTimer = repathInterval;

                if (!RefreshGridTransition())
                {
                    currentPath = null;
                    pathIndex = 0;
                    SetNoPath();
                    return;
                }
            }

            if (currentPath == null ||
                pathIndex >= currentPath.Count)
            {
                BeginCrossingGridGap();

                return;
            }

            Vector2Int waypoint =
                currentPath[pathIndex];

            Vector3 targetPosition =
                CellToWorldPosition(
                    CurrentGrid,
                    waypoint);

            MoveTowardsPosition(
                targetPosition);

            if (Vector3.Distance(
                    transform.position,
                    targetPosition)
                <= waypointReachedThreshold)
            {
                pathIndex++;

                if (pathIndex >= currentPath.Count)
                {
                    if (currentPath == null || pathIndex >= currentPath.Count)
                    {
                        if (!RefreshGridTransition())
                        {
                            SetNoPath();
                            return;
                        }

                        if (currentPath.Count == 0)
                        {
                            BeginCrossingGridGap();
                            return;
                        }
                    }
                   
                }
            }

            CheckIfStuck();
        }

        // =========================================================
        // BEGIN CROSSING THE GAP
        // =========================================================


        private void BeginCrossingGridGap()
        {
            currentPath = null;
            pathIndex = 0;

            stuckTimer = 0f;
            lastPosition = transform.position;

            state = State.CrossingGridGap;
        }

        // =========================================================
        // UPDATE CROSSING THE GAP (walk at normal speed, no teleport)
        // =========================================================

        private void UpdateCrossingGridGap()
        {
            /*
             * Hero gets priority even mid-crossing.
             */

            if (FindHighestPriorityHero() != null)
            {
                FindBestTarget();
                return;
            }
            PlacedObjectData hero =
                FindHighestPriorityHero();

           if (hero != null && hero != CurrentHeroTarget)
{
    StartFollowingHero(hero);
    return;
}

            if (!hasGridTransition ||
                transitionTargetGrid == null)
            {
                SetNoPath();
                return;
            }

            Vector3 targetPosition =
                CellToWorldPosition(
                    transitionTargetGrid,
                    transitionTargetCell);

            /*
             * Still physically walking - CurrentGrid is still the OLD
             * grid at this point (movement cost/rotation use it), and
             * only switches once the walk across the gap is complete.
             */
            MoveTowardsPosition(
                targetPosition);

            if (Vector3.Distance(
                    transform.position,
                    targetPosition)
                <= waypointReachedThreshold)
            {
                FinishGridTransition();
                return;
            }

            CheckIfStuck();
        }

        // =========================================================
        // FINISH GRID TRANSITION (switch grid, resume real pathing)
        // =========================================================

        private void FinishGridTransition()
        {
            if (!hasGridTransition ||
                transitionTargetGrid == null)
            {
                SetNoPath();
                return;
            }

            CurrentGrid =
                transitionTargetGrid;

            hasGridTransition =
                false;

            currentPath = null;

            pathIndex = 0;

            /*
             * If we were travelling to a chest,
             * continue A* on the new grid.
             */
            TreasureChest chestTarget =
                CurrentChestTarget;

            if (chestTarget != null)
            {
                Vector2Int start =
                    transitionTargetCell;

                Vector2Int goal =
                    new Vector2Int(
                        chestTarget.GridX,
                        chestTarget.GridZ);

                List<Vector2Int> path =
                    GridPathfinder.FindPath(
                        CurrentGrid,
                        start,
                        goal,
                        out GridPathfinder.FailureReason failureReason,
                        objectManager,
                        maxClimbableElevation,
                        maxDropElevation);

                if (path != null)
                {
                    RemoveStartCell(
                        path,
                        start);

                    currentPath =
                        path;

                    pathIndex = 0;

                    state =
                        State.MovingToChest;

                    return;
                }

                if (debugLogging)
                {
                    Debug.LogWarning(
                        $"[EnemyAI] '{name}' reached grid " +
                        $"'{CurrentGrid.name}' but cannot path to chest.",
                        this);
                }

                /*
                 * Try another chest.
                 */
                FindAndPathToClosestChest(
                    chestTarget);

                return;
            }

            /*
             * Hero transition.
             */
            if (CurrentHeroTarget != null)
            {
                RecalculateHeroPath();
                return;
            }

            FindBestTarget();
        }

        // =========================================================
        // CHEST UPDATE
        // =========================================================

        private void UpdateMovingToChest()
        {
            if (CurrentChestTarget == null)
            {
                FindBestTarget();
                return;
            }

            /*
             * HERO ALWAYS HAS PRIORITY.
             */
            PlacedObjectData hero =
                FindHighestPriorityHero();

            if (hero != null)
            {
                StartFollowingHero(hero);
                return;
            }

            repathTimer -=
                Time.deltaTime;

            if (repathTimer <= 0f)
            {
                repathTimer =
                    repathInterval;

                if (repathWhenBlocked &&
                    !CurrentPathStillValid())
                {
                    FindAndPathToClosestChest();
                    return;
                }
            }

            /*
             * If chest is on another grid, do not use the
             * current grid path.
             */
            if (CurrentChestTarget.grid != CurrentGrid)
            {
                if (TryCreateGridTransition(
                        CurrentChestTarget.grid,
                        CurrentChestTarget.transform.position,
                        CurrentChestTarget))
                {
                    return;
                }

                FindAndPathToClosestChest(
                    CurrentChestTarget);

                return;
            }

            FollowCurrentPath();

            if (currentPath == null ||
                pathIndex >= currentPath.Count)
            {
                ArriveAtChest(
                    CurrentChestTarget);

                return;
            }

            CheckIfStuck();
        }

        // =========================================================
        // FOLLOW PATH
        // =========================================================

        private void FollowCurrentPath()
        {
            if (currentPath == null ||
                pathIndex >= currentPath.Count)
                return;

            Vector2Int cell =
                currentPath[pathIndex];

            Vector3 targetPosition =
                CellToWorldPosition(
                    CurrentGrid,
                    cell);

            MoveTowardsPosition(
                targetPosition);

            if (Vector3.Distance(
                    transform.position,
                    targetPosition)
                <= waypointReachedThreshold)
            {
                pathIndex++;
            }
        }

        // =========================================================
        // MOVE
        // =========================================================

        private void MoveTowardsPosition(
            Vector3 targetPosition)
        {
            float speed =
                GetEffectiveMoveSpeed(
                    CurrentGrid,
                    transform.position);

            transform.position =
                Vector3.MoveTowards(
                    transform.position,
                    targetPosition,
                    speed *
                    Time.deltaTime);

            RotateTowards(
                targetPosition);
        }

        // =========================================================
        // CHEST ARRIVAL
        // =========================================================

        private void ArriveAtChest(
            TreasureChest chest)
        {
            if (chest == null)
                return;

            if (debugLogging)
            {
                Debug.Log(
                    $"[EnemyAI] '{name}' looted chest '{chest.name}'.",
                    this);
            }

            lastPosition =
                transform.position;

            stuckTimer = 0f;

            OnChestReached?.Invoke(
                chest);

            /*
             * Store reference before destroying.
             */
            TreasureChest lootedChest =
                chest;

            CurrentChestTarget = null;

            currentPath = null;

            pathIndex = 0;

            /*
             * DESTROY CHEST.
             *
             * TreasureChest.OnDisable removes it from
             * TreasureChest.All.
             */
            lootedChest.Loot();

            state =
                State.WaitingAtChest;

            waitTimer =
                waitAtChestDuration;
        }

        // =========================================================
        // WAITING
        // =========================================================

private void MoveTowardHeroGrid(GridManager heroGrid)
{
    if (heroGrid == null)
    {
        SetNoPath();
        return;
    }

    Vector2Int closestCell =
        FindClosestCellOnGrid(
            heroGrid,
            transform.position);

    GridCellData cell =
        heroGrid.GetCell(
            closestCell.x,
            closestCell.y);

    if (cell == null)
    {
        SetNoPath();
        return;
    }

    Vector3 targetPosition =
        GetCellSurfacePosition(
            heroGrid,
            closestCell);

    Vector3 nextPosition =
        ComputeSteeredStep(
            transform.position,
            targetPosition,
            moveSpeed * Time.deltaTime,
            CurrentGrid,
            heroGrid);

    RotateTowards(targetPosition);

    transform.position = nextPosition;

    GridManager currentGrid =
        FindGridAtWorldPosition(
            transform.position);

    if (currentGrid == heroGrid)
    {
        CurrentGrid = heroGrid;

        currentPath = null;
        pathIndex = 0;

        RecalculateHeroPath();
    }
}


        private void UpdateWaiting()
        {
            /*
             * Hero can interrupt waiting.
             */
            PlacedObjectData hero =
                FindHighestPriorityHero();

            if (hero != null)
            {
                StartFollowingHero(hero);
                return;
            }

            waitTimer -=
                Time.deltaTime;

            if (waitTimer > 0f)
                return;

            TreasureChest previous =
                CurrentChestTarget;

            CurrentChestTarget = null;

            FindAndPathToClosestChest(
                previous);

            if (previous != null)
            {
                OnLeavingChest?.Invoke(
                    previous);
            }
        }

        // =========================================================
        // NO PATH
        // =========================================================

        private void UpdateNoPath()
        {
            repathTimer -=
                Time.deltaTime;

            if (repathTimer > 0f)
                return;

            repathTimer =
                repathInterval;

            /*
             * Try heroes first, then treasure.
             */
            FindBestTarget();
        }

        // =========================================================
        // SET NO PATH
        // =========================================================

        private void SetNoPath()
        {
            ClearWallTarget();
            state =
                State.NoPath;

            currentPath =
                null;

            pathIndex =
                0;

            hasGridTransition =
                false;

            transitionTargetGrid =
                null;

            CurrentChestTarget =
                null;

            CurrentHeroTarget =
                null;

            hasLastHeroTargetCell =
                false;

            repathTimer =
                repathInterval;

            stuckTimer =
                0f;

            if (debugLogging)
            {
                Debug.LogWarning(
                    $"[EnemyAI] '{name}' has no reachable target.",
                    this);
            }
        }

        // =========================================================
        // PATH VALIDATION
        // =========================================================

        private bool CurrentPathStillValid()
        {
            if (currentPath == null)
                return false;

            if (CurrentGrid == null)
                return false;

            if (pathIndex >= currentPath.Count)
                return false;

            for (int i = pathIndex;
                 i < currentPath.Count;
                 i++)
            {
                if (!IsCellWalkable(
                        CurrentGrid,
                        currentPath[i]))
                {
                    return false;
                }
            }

            return true;
        }

        // =========================================================
        // WALKABLE CELL
        // =========================================================

        private bool IsCellWalkable(
            GridManager grid,
            Vector2Int cell)
        {
            if (grid == null)
                return false;

            if (!grid.IsInsideGrid(
                    cell.x,
                    cell.y))
                return false;

            GridCellData data =
                grid.GetCell(
                    cell.x,
                    cell.y);

            if (data == null)
                return false;

            GridLayerDefinition layer =
                grid.GetLayerDefinition(
                    data.layerType);

            if (layer != null &&
                !layer.walkable)
            {
                return false;
            }

            if (objectManager != null)
            {
                PlacedObjectData placed =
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
        // STUCK
        // =========================================================

        private void CheckIfStuck()
        {
            stuckTimer +=
                Time.deltaTime;

            if (stuckTimer <
                stuckCheckTime)
                return;

            float moved =
                Vector3.Distance(
                    transform.position,
                    lastPosition);

            if (moved <
                minimumMovementWhileMoving)
            {
                if (debugLogging)
                {
                    Debug.LogWarning(
                        $"[EnemyAI] '{name}' appears stuck. Recalculating.",
                        this);
                }

                stuckTimer = 0f;

                lastPosition =
                    transform.position;

                if (state == State.CrossingGridGap)
                {
                    /*
                     * Stuck mid-crossing (e.g. the gap itself is blocked
                     * some other way) - abandon this transition attempt.
                     */
                    hasGridTransition = false;

                    if (CurrentHeroTarget != null)
                    {
                        hasLastHeroTargetCell = false;
                        RecalculateHeroPath();
                    }
                    else if (CurrentChestTarget != null)
                    {
                        FindAndPathToClosestChest(CurrentChestTarget);
                    }
                    else
                    {
                        FindBestTarget();
                    }

                    return;
                }

                if (CurrentHeroTarget != null)
                {
                    hasLastHeroTargetCell =
                        false;

                    RecalculateHeroPath();
                }
                else if (CurrentChestTarget != null)
                {
                    FindAndPathToClosestChest();
                }
                else
                {
                    FindBestTarget();
                }

                return;
            }

            stuckTimer = 0f;

            lastPosition =
                transform.position;
        }

        // =========================================================
        // DETERMINE CURRENT GRID
        // =========================================================

        public GridManager DetermineCurrentGrid()
        {
            GridManager[] availableGrids =
                GetAllowedGrids();

            GridManager bestGrid =
                null;

            float bestDistance =
                float.MaxValue;

            foreach (GridManager grid
                     in availableGrids)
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
                    continue;

                GridCellData data =
                    grid.GetCell(
                        cell.x,
                        cell.y);

                if (data == null)
                    continue;

                Vector3 center =
                    GetCellSurfacePosition(
                        grid,
                        cell);

                float dx =
                    transform.position.x -
                    center.x;

                float dz =
                    transform.position.z -
                    center.z;

                float distance =
                    dx * dx +
                    dz * dz;

                if (distance <
                    bestDistance)
                {
                    bestDistance =
                        distance;

                    bestGrid =
                        grid;
                }
            }

            return bestGrid;
        }

        // =========================================================
        // FIND GRID AT POSITION
        // =========================================================

        private GridManager FindGridAtWorldPosition(
            Vector3 worldPosition)
        {
            GridManager[] availableGrids =
                GetAllowedGrids();

            GridManager best =
                null;

            float bestDistance =
                float.MaxValue;

            foreach (GridManager grid
                     in availableGrids)
            {
                if (grid == null)
                    continue;

                Vector2Int cell =
                    WorldToGridCell(
                        grid,
                        worldPosition);

                if (!grid.IsInsideGrid(
                        cell.x,
                        cell.y))
                    continue;

                GridCellData data =
                    grid.GetCell(
                        cell.x,
                        cell.y);

                if (data == null)
                    continue;

                Vector3 center =
                    GetCellSurfacePosition(
                        grid,
                        cell);

                float distance =
                    (worldPosition -
                     center).sqrMagnitude;

                if (distance <
                    bestDistance)
                {
                    bestDistance =
                        distance;

                    best =
                        grid;
                }
            }

            return best;
        }

        // =========================================================
        // AVAILABLE GRIDS
        // =========================================================

        private GridManager[] GetAllowedGrids()
        {
            if (grids != null &&
                grids.Length > 0)
            {
                return grids;
            }

#if UNITY_2023_1_OR_NEWER
            return FindObjectsByType<GridManager>(
                FindObjectsSortMode.None);
#else
            return FindObjectsOfType<GridManager>();
#endif
        }

        // =========================================================
        // GRID ALLOWED
        // =========================================================

        private bool IsGridAllowed(
            GridManager grid)
        {
            if (grid == null)
                return false;

            if (grids == null ||
                grids.Length == 0)
                return true;

            return Array.IndexOf(
                grids,
                grid) >= 0;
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

            return new Vector2Int(
                x,
                z);
        }

        // =========================================================
        // CELL -> WORLD
        // =========================================================

        private Vector3 CellToWorldPosition(
            GridManager grid,
            Vector2Int cell)
        {
            return GetCellSurfacePosition(
                grid,
                cell);
        }

        // =========================================================
        // CELL SURFACE
        // =========================================================

        private Vector3 GetCellSurfacePosition(
            GridManager grid,
            Vector2Int cell)
        {
            GridCellData data =
                grid.GetCell(
                    cell.x,
                    cell.y);

            if (data == null)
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
                    data.elevation);

            float surfaceY =
                basePosition.y;

            if (data.instance != null)
            {
                GridCellView view =
                    data.instance.GetComponent<GridCellView>();

                if (view != null &&
                    view.TryGetWorldBounds(
                        out Bounds bounds))
                {
                    surfaceY =
                        bounds.max.y;
                }
            }

            return new Vector3(
                basePosition.x,
                surfaceY +
                autoPivotToFeetOffset +
                agentHeightOffset,
                basePosition.z);
        }

        // =========================================================
        // MOVE SPEED
        // =========================================================

        private float GetEffectiveMoveSpeed(
            GridManager grid,
            Vector3 worldPosition)
        {
            if (grid == null)
                return moveSpeed;

            Vector2Int cell =
                WorldToGridCell(
                    grid,
                    worldPosition);

            if (!grid.IsInsideGrid(
                    cell.x,
                    cell.y))
            {
                return moveSpeed;
            }

            GridCellData data =
                grid.GetCell(
                    cell.x,
                    cell.y);

            if (data == null)
                return moveSpeed;

            GridLayerDefinition layer =
                grid.GetLayerDefinition(
                    data.layerType);

            if (layer == null)
                return moveSpeed;

            float cost =
                Mathf.Max(
                    0.01f,
                    layer.movementCost);

            return moveSpeed / cost;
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
                return;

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
        // PIVOT / FEET
        // =========================================================

        private float ComputePivotToFeetOffset()
        {
            Collider collider =
                GetComponentInChildren<Collider>();

            if (collider != null)
            {
                return transform.position.y -
                       collider.bounds.min.y;
            }

            Renderer renderer =
                GetComponentInChildren<Renderer>();

            if (renderer != null)
            {
                return transform.position.y -
                       renderer.bounds.min.y;
            }

            return 0f;
        }

        // =========================================================
        // SNAP
        // =========================================================

        private void SnapToCurrentCellSurface()
        {
            GridManager grid =
                DetermineCurrentGrid();

            if (grid == null)
                return;

            Vector2Int cell =
                WorldToGridCell(
                    grid,
                    transform.position);

            transform.position =
                CellToWorldPosition(
                    grid,
                    cell);
        }

        // =========================================================
        // REMOVE START CELL
        // =========================================================

        private void RemoveStartCell(
            List<Vector2Int> path,
            Vector2Int start)
        {
            if (path == null)
                return;

            if (path.Count > 0 &&
                path[0] == start)
            {
                path.RemoveAt(0);
            }
        }

        // =========================================================
        // DEBUG
        // =========================================================

        private void OnDrawGizmosSelected()
        {
            if (!drawPath)
                return;

            if (currentPath != null &&
                CurrentGrid != null)
            {
                Gizmos.color =
                    state == State.MovingToHero
                        ? Color.yellow
                        : Color.cyan;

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

                    Gizmos.DrawLine(
                        a,
                        b);

                    Gizmos.DrawSphere(
                        a,
                        0.05f);
                }
            }

            if (hasGridTransition &&
                transitionTargetGrid != null)
            {
                Gizmos.color =
                    state == State.CrossingGridGap
                        ? Color.white
                        : Color.magenta;

                Vector3 a =
                    CellToWorldPosition(
                        CurrentGrid,
                        transitionCurrentCell);

                Vector3 b =
                    CellToWorldPosition(
                        transitionTargetGrid,
                        transitionTargetCell);

                Gizmos.DrawLine(
                    a,
                    b);

                Gizmos.DrawWireSphere(
                    a,
                    0.15f);

                Gizmos.DrawWireSphere(
                    b,
                    0.15f);
            }

            if (CurrentHeroTarget != null &&
                CurrentHeroTarget.instance != null)
            {
                Gizmos.color =
                    Color.yellow;

                Gizmos.DrawLine(
                    transform.position,
                    CurrentHeroTarget.instance.transform.position);

                Gizmos.DrawWireSphere(
                    CurrentHeroTarget.instance.transform.position,
                    0.5f);
            }

            if (CurrentChestTarget != null)
            {
                Gizmos.color =
                    Color.red;

                Gizmos.DrawWireSphere(
                    CurrentChestTarget.transform.position,
                    0.5f);
            }
        }
    }
}