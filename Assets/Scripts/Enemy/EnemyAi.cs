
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
    /// Multiple grids are supported.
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

        private float waitTimer;

        private float stuckTimer;

        private Vector3 lastPosition;

        private float autoPivotToFeetOffset;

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

        // =========================================================
        // START
        // =========================================================

        private void Start()
        {
            lastPosition =
                transform.position;

            autoPivotToFeetOffset =
                ComputePivotToFeetOffset();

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

            float bestDistanceSqr =
                range * range;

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
                CurrentHeroTarget.instance == null)
            {
                CurrentHeroTarget = null;
                FindBestTarget();
                return;
            }

            repathTimer -=
                Time.deltaTime;

            if (repathTimer <= 0f)
            {
                repathTimer =
                    repathInterval;

                PlacedObjectData betterHero =
                    FindHighestPriorityHero();

                if (betterHero != null &&
                    betterHero != CurrentHeroTarget)
                {
                    StartFollowingHero(
                        betterHero);

                    return;
                }

                if (!IsCurrentHeroStillInRange())
                {
                    CurrentHeroTarget = null;

                    hasLastHeroTargetCell =
                        false;

                    FindBestTarget();

                    return;
                }

                GridManager heroGrid =
                    GetHeroGrid();

                if (heroGrid != null &&
                    heroGrid == CurrentGrid)
                {
                    Vector2Int heroCell =
                        WorldToGridCell(
                            heroGrid,
                            CurrentHeroTarget.instance.transform.position);

                    if (!hasLastHeroTargetCell ||
                        heroCell != lastHeroTargetCell)
                    {
                        lastHeroTargetCell =
                            heroCell;

                        hasLastHeroTargetCell =
                            true;

                        RecalculateHeroPath();
                    }
                    else if (
                        currentPath == null ||
                        pathIndex >= currentPath.Count)
                    {
                        RecalculateHeroPath();
                    }
                    else if (
                        repathWhenBlocked &&
                        !CurrentPathStillValid())
                    {
                        RecalculateHeroPath();
                    }
                }
                else
                {
                    RecalculateHeroPath();
                }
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
                        State.MovingToHero;

                    return;
                }

                if (debugLogging)
                {
                    Debug.LogWarning(
                        $"[EnemyAI] '{name}' could not reach Hero. " +
                        $"Failure: {failureReason}",
                        this);
                }

                SetNoPath();
                return;
            }

            /*
             * DIFFERENT GRID.
             *
             * We do NOT directly walk through the void.
             *
             * Instead find a legal grid transition.
             */
            if (TryCreateGridTransition(
                    heroGrid,
                    CurrentHeroTarget.instance.transform.position))
            {
                return;
            }

            SetNoPath();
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

            SetNoPath();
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

            Vector2Int targetCell =
                WorldToGridCell(
                    targetGrid,
                    targetWorldPosition);

            /*
             * Find closest pair of walkable cells:
             *
             * current grid -> target grid
             *
             * The two cells must be physically close.
             */
            if (!FindSafeGridTransition(
                    CurrentGrid,
                    targetGrid,
                    out transitionCurrentCell,
                    out transitionTargetCell))
            {
                if (debugLogging)
                {
                    Debug.LogWarning(
                        $"[EnemyAI] '{name}' cannot safely transition " +
                        $"from '{CurrentGrid.name}' to '{targetGrid.name}'.",
                        this);
                }

                return false;
            }

            /*
             * First navigate on the CURRENT grid to the
             * transition cell.
             */
            List<Vector2Int> path =
                GridPathfinder.FindPath(
                    CurrentGrid,
                    currentCell,
                    transitionCurrentCell,
                    out GridPathfinder.FailureReason failureReason,
                    objectManager,
                    maxClimbableElevation,
                    maxDropElevation);

            if (path == null)
            {
                if (debugLogging)
                {
                    Debug.LogWarning(
                        $"[EnemyAI] '{name}' cannot reach transition cell " +
                        $"{transitionCurrentCell} on '{CurrentGrid.name}'.",
                        this);
                }

                return false;
            }

            RemoveStartCell(
                path,
                currentCell);

            transitionTargetGrid =
                targetGrid;

            hasGridTransition = true;

            /*
             * If already at transition cell, switch grid now.
             */
            if (path.Count == 0)
            {
                CompleteGridTransition(
                    targetWorldPosition,
                    chestTarget);

                return true;
            }

            currentPath =
                path;

            pathIndex = 0;

            if (chestTarget != null)
                CurrentChestTarget =
                    chestTarget;

            state =
                State.MovingToGridTransition;

            return true;
        }

        // =========================================================
        // FIND SAFE GRID TRANSITION
        // =========================================================

        private bool FindSafeGridTransition(
            GridManager fromGrid,
            GridManager toGrid,
            out Vector2Int fromCell,
            out Vector2Int toCell)
        {
            fromCell =
                default;

            toCell =
                default;

            float bestDistance =
                maxGridTransitionDistance *
                maxGridTransitionDistance;

            bool found = false;

            /*
             * Search all cells of both grids.
             *
             * This is intended for dungeon-sized grids.
             */
            for (int x1 = 0;
                 x1 < fromGrid.width;
                 x1++)
            {
                for (int z1 = 0;
                     z1 < fromGrid.height;
                     z1++)
                {
                    Vector2Int a =
                        new Vector2Int(
                            x1,
                            z1);

                    if (!IsCellWalkable(
                            fromGrid,
                            a))
                        continue;

                    Vector3 aWorld =
                        GetCellSurfacePosition(
                            fromGrid,
                            a);

                    for (int x2 = 0;
                         x2 < toGrid.width;
                         x2++)
                    {
                        for (int z2 = 0;
                             z2 < toGrid.height;
                             z2++)
                        {
                            Vector2Int b =
                                new Vector2Int(
                                    x2,
                                    z2);

                            if (!IsCellWalkable(
                                    toGrid,
                                    b))
                                continue;

                            Vector3 bWorld =
                                GetCellSurfacePosition(
                                    toGrid,
                                    b);

                            float distance =
                                (aWorld -
                                 bWorld).sqrMagnitude;

                            if (distance >
                                bestDistance)
                                continue;

                            bestDistance =
                                distance;

                            fromCell =
                                a;

                            toCell =
                                b;

                            found = true;
                        }
                    }
                }
            }

            return found;
        }

        // =========================================================
        // UPDATE GRID TRANSITION
        // =========================================================

        private void UpdateMovingToGridTransition()
        {
            /*
             * Hero gets priority even during transition.
             */
            PlacedObjectData hero =
                FindHighestPriorityHero();

            if (hero != null)
            {
                StartFollowingHero(hero);
                return;
            }

            if (currentPath == null ||
                pathIndex >= currentPath.Count)
            {
                CompleteGridTransition(
                    CurrentChestTarget != null
                        ? CurrentChestTarget.transform.position
                        : transform.position,
                    CurrentChestTarget);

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
                    CompleteGridTransition(
                        CurrentChestTarget != null
                            ? CurrentChestTarget.transform.position
                            : transform.position,
                        CurrentChestTarget);
                }
            }

            CheckIfStuck();
        }

        // =========================================================
        // COMPLETE GRID TRANSITION
        // =========================================================

        private void CompleteGridTransition(
            Vector3 finalTarget,
            TreasureChest chestTarget)
        {
            if (!hasGridTransition)
            {
                SetNoPath();
                return;
            }

            /*
             * Move to the target grid's transition cell.
             *
             * This is the ONLY cross-grid movement.
             */
            Vector3 targetCellPosition =
                CellToWorldPosition(
                    transitionTargetGrid,
                    transitionTargetCell);

            transform.position =
                targetCellPosition;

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
            if (chestTarget != null)
            {
                CurrentChestTarget =
                    chestTarget;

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
                    Color.magenta;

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
