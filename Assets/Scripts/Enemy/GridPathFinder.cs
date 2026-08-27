using System.Collections.Generic;
using UnityEngine;

namespace GridSystem
{
    public static class GridPathfinder
    {
        // =========================================================
        // FAILURE REASONS
        // =========================================================

        public enum FailureReason
        {
            None,
            StartNotWalkable,
            GoalNotWalkable,
            NoRouteFound
        }

        // =========================================================
        // PATH NODE
        // =========================================================

        private class PathNode
        {
            public Vector2Int position;
            public float gCost;
            public float hCost;
            public PathNode parent;

            public float FCost => gCost + hCost;
        }

        // =========================================================
        // DIRECTIONS
        // =========================================================

        private static readonly Vector2Int[] Directions =
        {
            new Vector2Int(1, 0),
            new Vector2Int(-1, 0),
            new Vector2Int(0, 1),
            new Vector2Int(0, -1)
        };

        // =========================================================
        // FIND PATH
        // =========================================================

        public static List<Vector2Int> FindPath(
            GridManager grid,
            Vector2Int start,
            Vector2Int goal,
            GridObjectManager objectManager = null,
            int maxClimbableElevation = 1,
            int maxDropElevation = 1)
        {
            return FindPath(
                grid,
                start,
                goal,
                out _,
                objectManager,
                maxClimbableElevation,
                maxDropElevation);
        }

        // =========================================================
        // FIND PATH WITH FAILURE REASON
        // =========================================================

        public static List<Vector2Int> FindPath(
            GridManager grid,
            Vector2Int start,
            Vector2Int goal,
            out FailureReason failureReason,
            GridObjectManager objectManager = null,
            int maxClimbableElevation = 1,
            int maxDropElevation = 1)
        {
            failureReason =
                FailureReason.None;

            // -----------------------------------------------------
            // VALID GRID
            // -----------------------------------------------------

            if (grid == null)
                return null;

            // -----------------------------------------------------
            // START WALKABILITY
            // -----------------------------------------------------

            if (!IsWalkable(
                    grid,
                    objectManager,
                    start))
            {
                failureReason =
                    FailureReason.StartNotWalkable;

                return null;
            }

            // -----------------------------------------------------
            // GOAL WALKABILITY
            // -----------------------------------------------------

            if (!IsWalkable(
                    grid,
                    objectManager,
                    goal))
            {
                failureReason =
                    FailureReason.GoalNotWalkable;

                return null;
            }

            // -----------------------------------------------------
            // ALREADY THERE
            // -----------------------------------------------------

            if (start == goal)
            {
                return new List<Vector2Int>
                {
                    start
                };
            }

            // -----------------------------------------------------
            // A* COLLECTIONS
            // -----------------------------------------------------

            var openSet =
                new List<PathNode>();

            var allNodes =
                new Dictionary<
                    Vector2Int,
                    PathNode>();

            var closedSet =
                new HashSet<Vector2Int>();

            // -----------------------------------------------------
            // START NODE
            // -----------------------------------------------------

            PathNode startNode =
                new PathNode
                {
                    position = start,
                    gCost = 0f,
                    hCost = Heuristic(
                        start,
                        goal),
                    parent = null
                };

            openSet.Add(startNode);

            allNodes[start] =
                startNode;

            // =====================================================
            // A* LOOP
            // =====================================================

            while (openSet.Count > 0)
            {
                PathNode current =
                    GetLowestCostNode(
                        openSet);

                // -------------------------------------------------
                // GOAL REACHED
                // -------------------------------------------------

                if (current.position == goal)
                {
                    return ReconstructPath(
                        current);
                }

                openSet.Remove(current);

                closedSet.Add(
                    current.position);

                // -------------------------------------------------
                // CHECK NEIGHBOURS
                // -------------------------------------------------

                foreach (Vector2Int direction
                         in Directions)
                {
                    Vector2Int neighbour =
                        current.position +
                        direction;

                    // ---------------------------------------------
                    // ALREADY PROCESSED
                    // ---------------------------------------------

                    if (closedSet.Contains(
                            neighbour))
                    {
                        continue;
                    }

                    // ---------------------------------------------
                    // MOVEMENT VALIDATION
                    // ---------------------------------------------

                    if (!CanMoveBetween(
                            grid,
                            objectManager,
                            current.position,
                            neighbour,
                            maxClimbableElevation,
                            maxDropElevation))
                    {
                        continue;
                    }

                    // ---------------------------------------------
                    // GET CELL
                    // ---------------------------------------------

                    GridCellData neighbourCell =
                        grid.GetCell(
                            neighbour.x,
                            neighbour.y);

                    if (neighbourCell == null)
                        continue;

                    // ---------------------------------------------
                    // MOVEMENT COST
                    // ---------------------------------------------

                    GridLayerDefinition layer =
                        grid.GetLayerDefinition(
                            neighbourCell.layerType);

                    float movementCost = 1f;

                    if (layer != null)
                    {
                        movementCost =
                            Mathf.Max(
                                0.01f,
                                layer.movementCost);
                    }

                    // ---------------------------------------------
                    // NEW G COST
                    // ---------------------------------------------

                    float tentativeG =
                        current.gCost +
                        movementCost;

                    // ---------------------------------------------
                    // GET / CREATE NODE
                    // ---------------------------------------------

                    if (!allNodes.TryGetValue(
                            neighbour,
                            out PathNode node))
                    {
                        node =
                            new PathNode
                            {
                                position = neighbour,

                                gCost =
                                    float.MaxValue,

                                hCost =
                                    Heuristic(
                                        neighbour,
                                        goal),

                                parent = null
                            };

                        allNodes.Add(
                            neighbour,
                            node);
                    }

                    // ---------------------------------------------
                    // BETTER PATH FOUND
                    // ---------------------------------------------

                    if (tentativeG <
                        node.gCost)
                    {
                        node.gCost =
                            tentativeG;

                        node.parent =
                            current;

                        if (!openSet.Contains(
                                node))
                        {
                            openSet.Add(node);
                        }
                    }
                }
            }

            // =====================================================
            // NO PATH
            // =====================================================

            failureReason =
                FailureReason.NoRouteFound;

            return null;
        }

        // =========================================================
        // LOWEST F COST
        // =========================================================

        private static PathNode GetLowestCostNode(
            List<PathNode> openSet)
        {
            PathNode best =
                openSet[0];

            for (int i = 1;
                 i < openSet.Count;
                 i++)
            {
                PathNode candidate =
                    openSet[i];

                // -------------------------------------------------
                // LOWEST F COST
                // -------------------------------------------------

                if (candidate.FCost <
                    best.FCost)
                {
                    best =
                        candidate;
                }

                // -------------------------------------------------
                // F COST TIE
                // -------------------------------------------------

                else if (
                    Mathf.Approximately(
                        candidate.FCost,
                        best.FCost))
                {
                    // ---------------------------------------------
                    // LOWEST H COST
                    // ---------------------------------------------

                    if (candidate.hCost <
                        best.hCost)
                    {
                        best =
                            candidate;
                    }

                    // ---------------------------------------------
                    // H COST TIE
                    // ---------------------------------------------

                    else if (
                        Mathf.Approximately(
                            candidate.hCost,
                            best.hCost))
                    {
                        // -----------------------------------------
                        // X TIE BREAK
                        // -----------------------------------------

                        if (candidate.position.x <
                            best.position.x)
                        {
                            best =
                                candidate;
                        }

                        // -----------------------------------------
                        // Z TIE BREAK
                        // -----------------------------------------

                        else if (
                            candidate.position.x ==
                            best.position.x &&
                            candidate.position.y <
                            best.position.y)
                        {
                            best =
                                candidate;
                        }
                    }
                }
            }

            return best;
        }

        // =========================================================
        // CAN MOVE BETWEEN CELLS
        // =========================================================

        private static bool CanMoveBetween(
            GridManager grid,
            GridObjectManager objectManager,
            Vector2Int from,
            Vector2Int to,
            int maxClimb,
            int maxDrop)
        {
            // -----------------------------------------------------
            // TARGET INSIDE GRID
            // -----------------------------------------------------

            if (!grid.IsInsideGrid(
                    to.x,
                    to.y))
            {
                return false;
            }

            // -----------------------------------------------------
            // GET CELLS
            // -----------------------------------------------------

            GridCellData fromCell =
                grid.GetCell(
                    from.x,
                    from.y);

            GridCellData toCell =
                grid.GetCell(
                    to.x,
                    to.y);

            if (fromCell == null ||
                toCell == null)
            {
                return false;
            }

            // -----------------------------------------------------
            // TARGET MUST BE WALKABLE
            // -----------------------------------------------------

            if (!IsWalkable(
                    grid,
                    objectManager,
                    to))
            {
                return false;
            }

            // -----------------------------------------------------
            // ELEVATION
            // -----------------------------------------------------

            int difference =
                toCell.elevation -
                fromCell.elevation;

            // -----------------------------------------------------
            // TOO HIGH
            // -----------------------------------------------------

            if (difference > maxClimb)
                return false;

            // -----------------------------------------------------
            // TOO LOW
            // -----------------------------------------------------

            if (difference < -maxDrop)
                return false;

            return true;
        }

        // =========================================================
        // WALKABILITY
        // =========================================================

        private static bool IsWalkable(
            GridManager grid,
            GridObjectManager objectManager,
            Vector2Int position)
        {
            // -----------------------------------------------------
            // INSIDE GRID
            // -----------------------------------------------------

            if (!grid.IsInsideGrid(
                    position.x,
                    position.y))
            {
                return false;
            }

            // -----------------------------------------------------
            // GET CELL
            // -----------------------------------------------------

            GridCellData cell =
                grid.GetCell(
                    position.x,
                    position.y);

            if (cell == null)
                return false;

            // -----------------------------------------------------
            // LAYER WALKABILITY
            // -----------------------------------------------------

            GridLayerDefinition layer =
                grid.GetLayerDefinition(
                    cell.layerType);

            if (layer != null &&
                !layer.walkable)
            {
                return false;
            }

            // -----------------------------------------------------
            // OBJECT BLOCKING
            // -----------------------------------------------------

            if (objectManager != null)
            {
                PlacedObjectData placed =
                    objectManager.GetObjectAt(
                        grid,
                        position.x,
                        position.y);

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
        // PUBLIC WALKABILITY CHECK
        // =========================================================

        public static bool IsCellWalkable(
            GridManager grid,
            GridObjectManager objectManager,
            Vector2Int position)
        {
            if (grid == null)
                return false;

            return IsWalkable(
                grid,
                objectManager,
                position);
        }

        // =========================================================
        // HEURISTIC
        // =========================================================

        private static float Heuristic(
            Vector2Int a,
            Vector2Int b)
        {
            return Mathf.Abs(
                       a.x - b.x)
                   +
                   Mathf.Abs(
                       a.y - b.y);
        }

        // =========================================================
        // RECONSTRUCT PATH
        // =========================================================

        private static List<Vector2Int> ReconstructPath(
            PathNode node)
        {
            var path =
                new List<Vector2Int>();

            while (node != null)
            {
                path.Add(
                    node.position);

                node =
                    node.parent;
            }

            path.Reverse();

            return path;
        }
    }
}