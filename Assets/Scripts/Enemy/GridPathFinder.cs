using System.Collections.Generic;
using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// A* pathfinding over a GridManager's cells. 4-directional (N/S/E/W).
    /// Respects: each cell's GridLayerDefinition.walkable and movementCost,
    /// a max climbable elevation difference between adjacent cells, and
    /// (optionally) obstacles placed via GridObjectManager whose Definition
    /// has BlocksMovement = true (e.g. a Wall).
    /// </summary>
    public static class GridPathfinder
    {
        private class PathNode
        {
            public Vector2Int position;
            public float gCost;
            public float hCost;
            public float FCost => gCost + hCost;
            public PathNode parent;
        }

        private static readonly Vector2Int[] Directions =
        {
            new Vector2Int(1, 0),
            new Vector2Int(-1, 0),
            new Vector2Int(0, 1),
            new Vector2Int(0, -1)
        };

        /// <summary>
        /// Finds the shortest walkable path from start to goal, as a list of grid
        /// coordinates (including both start and goal). Returns null if no path exists
        /// (goal unreachable, blocked, or outside the grid).
        /// </summary>
        public static List<Vector2Int> FindPath(
            GridManager grid,
            Vector2Int start,
            Vector2Int goal,
            GridObjectManager objectManager = null,
            int maxClimbableElevation = 1)
        {
            if (grid == null) return null;
            if (!IsWalkable(grid, objectManager, start.x, start.y)) return null;
            if (!IsWalkable(grid, objectManager, goal.x, goal.y)) return null;

            var openSet = new List<PathNode>();
            var allNodes = new Dictionary<Vector2Int, PathNode>();
            var closedSet = new HashSet<Vector2Int>();

            var startNode = new PathNode { position = start, gCost = 0f, hCost = Heuristic(start, goal) };
            openSet.Add(startNode);
            allNodes[start] = startNode;

            while (openSet.Count > 0)
            {
                // Linear scan for lowest FCost - simple and plenty fast for typical grid sizes.
                // Swap for a proper priority queue if you're pathfinding on very large grids often.
                PathNode current = openSet[0];
                for (int i = 1; i < openSet.Count; i++)
                {
                    if (openSet[i].FCost < current.FCost ||
                        (Mathf.Approximately(openSet[i].FCost, current.FCost) && openSet[i].hCost < current.hCost))
                    {
                        current = openSet[i];
                    }
                }

                if (current.position == goal)
                    return ReconstructPath(current);

                openSet.Remove(current);
                closedSet.Add(current.position);

                var currentCell = grid.GetCell(current.position.x, current.position.y);
                int currentElevation = currentCell != null ? currentCell.elevation : 0;

                foreach (var dir in Directions)
                {
                    Vector2Int neighborPos = current.position + dir;

                    if (closedSet.Contains(neighborPos)) continue;
                    if (!IsWalkable(grid, objectManager, neighborPos.x, neighborPos.y)) continue;

                    var neighborCell = grid.GetCell(neighborPos.x, neighborPos.y);
                    int neighborElevation = neighborCell != null ? neighborCell.elevation : 0;

                    if (Mathf.Abs(neighborElevation - currentElevation) > maxClimbableElevation)
                        continue;

                    var neighborLayerDef = grid.GetLayerDefinition(neighborCell.layerType);
                    float stepCost = neighborLayerDef != null ? Mathf.Max(0.01f, neighborLayerDef.movementCost) : 1f;
                    float tentativeG = current.gCost + stepCost;

                    if (!allNodes.TryGetValue(neighborPos, out var neighborNode))
                    {
                        neighborNode = new PathNode { position = neighborPos, gCost = float.MaxValue };
                        allNodes[neighborPos] = neighborNode;
                    }

                    if (tentativeG < neighborNode.gCost)
                    {
                        neighborNode.gCost = tentativeG;
                        neighborNode.hCost = Heuristic(neighborPos, goal);
                        neighborNode.parent = current;

                        if (!openSet.Contains(neighborNode))
                            openSet.Add(neighborNode);
                    }
                }
            }

            return null; // Exhausted the open set without reaching the goal - unreachable.
        }

        private static bool IsWalkable(GridManager grid, GridObjectManager objectManager, int x, int z)
        {
            if (!grid.IsInsideGrid(x, z)) return false;

            var cell = grid.GetCell(x, z);
            if (cell == null) return false;

            var layerDef = grid.GetLayerDefinition(cell.layerType);
            if (layerDef != null && !layerDef.walkable) return false;

            if (objectManager != null)
            {
                var placed = objectManager.GetObjectAt(grid, x, z);
                if (placed != null && placed.definition != null && placed.definition.BlocksMovement)
                    return false;
            }

            return true;
        }

        private static float Heuristic(Vector2Int a, Vector2Int b)
        {
            // Manhattan distance - matches 4-directional movement exactly.
            return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
        }

        private static List<Vector2Int> ReconstructPath(PathNode node)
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