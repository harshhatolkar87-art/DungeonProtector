using System.Collections.Generic;
using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// A* pathfinding for the custom dungeon grid.
    ///
    /// Features:
    /// - 4-directional movement
    /// - Terrain walkability
    /// - Terrain movement cost
    /// - Different climb and drop limits
    /// - GridObjectManager obstacles
    /// - Elevation-aware movement
    ///
    /// The grid itself remains 2D (X/Z), while elevation is stored
    /// inside each GridCellData.
    /// </summary>
    public static class GridPathfinder
    {
        /// <summary>Why FindPath returned null - use this to debug an unexpectedly missing path.</summary>
        public enum FailureReason
        {
            None,
            StartNotWalkable,
            GoalNotWalkable,
            NoRouteFound // Every reachable cell was explored and the goal still wasn't found -
                         // usually a climb/drop limit blocking every route, or a "hole" in the
                         // generated grid (a cell with no data) splitting the area in two.
        }

        private class PathNode
        {
            public Vector2Int position;
            public float gCost;
            public float hCost;
            public PathNode parent;

            public float FCost => gCost + hCost;
        }

        private static readonly Vector2Int[] Directions =
        {
            new Vector2Int(1, 0),   // East
            new Vector2Int(-1, 0),  // West
            new Vector2Int(0, 1),   // North
            new Vector2Int(0, -1)   // South
        };

        /// <summary>
        /// Finds a path from start to goal.
        ///
        /// maxClimbableElevation:
        /// Maximum elevation difference the enemy can climb upward.
        ///
        /// maxDropElevation:
        /// Maximum elevation difference the enemy can safely drop downward.
        /// </summary>
        public static List<Vector2Int> FindPath(
            GridManager grid,
            Vector2Int start,
            Vector2Int goal,
            GridObjectManager objectManager = null,
            int maxClimbableElevation = 1,
            int maxDropElevation = 1)
        {
            return FindPath(grid, start, goal, out _, objectManager, maxClimbableElevation, maxDropElevation);
        }

        /// <summary>
        /// Same as FindPath, but also reports WHY it failed via <paramref name="failureReason"/>
        /// when it returns null - use this when troubleshooting an unexpectedly missing path.
        /// </summary>
        public static List<Vector2Int> FindPath(
            GridManager grid,
            Vector2Int start,
            Vector2Int goal,
            out FailureReason failureReason,
            GridObjectManager objectManager = null,
            int maxClimbableElevation = 1,
            int maxDropElevation = 1)
        {
            failureReason = FailureReason.None;

            if (grid == null)
                return null;

            if (!IsWalkable(grid, objectManager, start))
            {
                failureReason = FailureReason.StartNotWalkable;
                return null;
            }

            if (!IsWalkable(grid, objectManager, goal))
            {
                failureReason = FailureReason.GoalNotWalkable;
                return null;
            }

            if (start == goal)
            {
                return new List<Vector2Int> { start };
            }

            var openSet = new List<PathNode>();
            var allNodes = new Dictionary<Vector2Int, PathNode>();
            var closedSet = new HashSet<Vector2Int>();

            PathNode startNode = new PathNode
            {
                position = start,
                gCost = 0f,
                hCost = Heuristic(start, goal),
                parent = null
            };

            openSet.Add(startNode);
            allNodes[start] = startNode;

            while (openSet.Count > 0)
            {
                PathNode current = GetLowestCostNode(openSet);

                if (current.position == goal)
                    return ReconstructPath(current);

                openSet.Remove(current);
                closedSet.Add(current.position);

                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int neighbourPosition =
                        current.position + direction;

                    if (closedSet.Contains(neighbourPosition))
                        continue;

                    /*
                     * This is the important part.
                     *
                     * Instead of simply asking whether the neighbour
                     * is walkable, we ask whether the enemy can actually
                     * MOVE from the current cell to that neighbour.
                     */
                    if (!CanMoveBetween(
                        grid,
                        objectManager,
                        current.position,
                        neighbourPosition,
                        maxClimbableElevation,
                        maxDropElevation))
                    {
                        continue;
                    }

                    GridCellData neighbourCell =
                        grid.GetCell(
                            neighbourPosition.x,
                            neighbourPosition.y);

                    GridLayerDefinition layerDefinition =
                        grid.GetLayerDefinition(
                            neighbourCell.layerType);

                    float movementCost = 1f;

                    if (layerDefinition != null)
                    {
                        movementCost =
                            Mathf.Max(
                                0.01f,
                                layerDefinition.movementCost);
                    }

                    float tentativeG =
                        current.gCost + movementCost;

                    if (!allNodes.TryGetValue(
                        neighbourPosition,
                        out PathNode neighbourNode))
                    {
                        neighbourNode = new PathNode
                        {
                            position = neighbourPosition,
                            gCost = float.MaxValue,
                            hCost = Heuristic(
                                neighbourPosition,
                                goal),
                            parent = null
                        };

                        allNodes.Add(
                            neighbourPosition,
                            neighbourNode);
                    }

                    if (tentativeG < neighbourNode.gCost)
                    {
                        neighbourNode.gCost = tentativeG;
                        neighbourNode.parent = current;

                        if (!openSet.Contains(neighbourNode))
                        {
                            openSet.Add(neighbourNode);
                        }
                    }
                }
            }

            // No path exists - every reachable cell was explored (recorded in closedSet)
            // without ever reaching the goal.
            failureReason = FailureReason.NoRouteFound;
            return null;
        }

        // ---------------------------------------------------------
        // NODE SELECTION
        // ---------------------------------------------------------

        private static PathNode GetLowestCostNode(
            List<PathNode> openSet)
        {
            PathNode best = openSet[0];

            for (int i = 1; i < openSet.Count; i++)
            {
                PathNode candidate = openSet[i];

                if (candidate.FCost < best.FCost)
                {
                    best = candidate;
                }
                else if (
                    Mathf.Approximately(
                        candidate.FCost,
                        best.FCost) &&
                    candidate.hCost < best.hCost)
                {
                    best = candidate;
                }
            }

            return best;
        }

        // ---------------------------------------------------------
        // MOVEMENT VALIDATION
        // ---------------------------------------------------------

        private static bool CanMoveBetween(
            GridManager grid,
            GridObjectManager objectManager,
            Vector2Int from,
            Vector2Int to,
            int maxClimb,
            int maxDrop)
        {
            if (!grid.IsInsideGrid(to.x, to.y))
                return false;

            GridCellData fromCell =
                grid.GetCell(from.x, from.y);

            GridCellData toCell =
                grid.GetCell(to.x, to.y);

            if (fromCell == null || toCell == null)
                return false;

            if (!IsWalkable(
                grid,
                objectManager,
                to))
            {
                return false;
            }

            int elevationDifference =
                toCell.elevation -
                fromCell.elevation;

            /*
             * Going UP
             *
             * Example:
             *
             * 0 -> 1 = allowed
             * 0 -> 2 = not allowed if maxClimb = 1
             */
            if (elevationDifference > maxClimb)
                return false;

            /*
             * Going DOWN
             *
             * Example:
             *
             * 2 -> 1 = allowed
             * 2 -> 0 = allowed if maxDrop = 2
             * 3 -> 0 = blocked if maxDrop = 2
             */
            if (elevationDifference < -maxDrop)
                return false;

            return true;
        }

        // ---------------------------------------------------------
        // WALKABILITY
        // ---------------------------------------------------------

        private static bool IsWalkable(
            GridManager grid,
            GridObjectManager objectManager,
            Vector2Int position)
        {
            if (!grid.IsInsideGrid(
                position.x,
                position.y))
            {
                return false;
            }

            GridCellData cell =
                grid.GetCell(
                    position.x,
                    position.y);

            if (cell == null)
                return false;

            GridLayerDefinition layerDefinition =
                grid.GetLayerDefinition(
                    cell.layerType);

            if (layerDefinition != null &&
                !layerDefinition.walkable)
            {
                return false;
            }

            /*
             * Check placed objects.
             *
             * Walls, rocks, etc. can block movement.
             */
            if (objectManager != null)
            {
                var placed =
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

        /// <summary>Public diagnostic wrapper - lets calling code check a single cell's walkability directly.</summary>
        public static bool IsCellWalkable(GridManager grid, GridObjectManager objectManager, Vector2Int position)
        {
            if (grid == null) return false;
            return IsWalkable(grid, objectManager, position);
        }

        // ---------------------------------------------------------
        // HEURISTIC
        // ---------------------------------------------------------

        private static float Heuristic(
            Vector2Int a,
            Vector2Int b)
        {
            /*
             * Manhattan distance because we only allow
             * 4-directional movement.
             */
            return Mathf.Abs(a.x - b.x) +
                   Mathf.Abs(a.y - b.y);
        }

        // ---------------------------------------------------------
        // PATH RECONSTRUCTION
        // ---------------------------------------------------------

        private static List<Vector2Int> ReconstructPath(
            PathNode node)
        {
            var path = new List<Vector2Int>();

            while (node != null)
            {
                path.Add(node.position);
                node = node.parent;
            }

            path.Reverse();

            return path;
        }
    }
}