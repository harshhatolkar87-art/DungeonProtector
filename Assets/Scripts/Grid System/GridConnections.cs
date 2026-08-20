using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Connects two separate GridManager instances.
    ///
    /// Example:
    ///
    /// Grid A                         Grid B
    /// ┌─────────────┐               ┌─────────────┐
    /// │             │               │             │
    /// │      A ◉────┼───────────────┼────◉ B      │
    /// │             │               │             │
    /// └─────────────┘               └─────────────┘
    ///
    /// The connection itself represents a walkable transition between
    /// one cell on Grid A and one cell on Grid B.
    /// </summary>
    public class GridConnection : MonoBehaviour
    {
        [Header("Grid A")]
        public GridManager gridA;

        public int gridAX;
        public int gridAZ;

        [Header("Grid B")]
        public GridManager gridB;

        public int gridBX;
        public int gridBZ;

        [Header("Movement")]
        [Tooltip("Maximum elevation difference allowed when crossing this connection.")]
        public int maxElevationDifference = 2;

        [Tooltip("If false, this connection cannot currently be used.")]
        public bool active = true;

        public bool IsValid
        {
            get
            {
                if (!active)
                    return false;

                if (gridA == null || gridB == null)
                    return false;

                if (!gridA.IsInsideGrid(gridAX, gridAZ))
                    return false;

                if (!gridB.IsInsideGrid(gridBX, gridBZ))
                    return false;

                if (gridA.GetCell(gridAX, gridAZ) == null)
                    return false;

                if (gridB.GetCell(gridBX, gridBZ) == null)
                    return false;

                return true;
            }
        }

        public bool CanCross(
            GridManager fromGrid,
            int x,
            int z)
        {
            if (!IsValid)
                return false;

            if (fromGrid == gridA)
            {
                return x == gridAX && z == gridAZ;
            }

            if (fromGrid == gridB)
            {
                return x == gridBX && z == gridBZ;
            }

            return false;
        }

        public GridManager GetOtherGrid(GridManager fromGrid)
        {
            if (fromGrid == gridA)
                return gridB;

            if (fromGrid == gridB)
                return gridA;

            return null;
        }

        public Vector2Int GetOtherCell(GridManager fromGrid)
        {
            if (fromGrid == gridA)
                return new Vector2Int(gridBX, gridBZ);

            if (fromGrid == gridB)
                return new Vector2Int(gridAX, gridAZ);

            return default;
        }

        public bool CanCrossElevation(
            GridManager fromGrid)
        {
            if (!IsValid)
                return false;

            GridCellData fromCell;
            GridCellData toCell;

            if (fromGrid == gridA)
            {
                fromCell = gridA.GetCell(gridAX, gridAZ);
                toCell = gridB.GetCell(gridBX, gridBZ);
            }
            else if (fromGrid == gridB)
            {
                fromCell = gridB.GetCell(gridBX, gridBZ);
                toCell = gridA.GetCell(gridAX, gridAZ);
            }
            else
            {
                return false;
            }

            if (fromCell == null || toCell == null)
                return false;

            int difference =
                Mathf.Abs(toCell.elevation - fromCell.elevation);

            return difference <= maxElevationDifference;
        }

        private void OnDrawGizmos()
        {
            if (gridA == null || gridB == null)
                return;

            if (!gridA.IsInsideGrid(gridAX, gridAZ))
                return;

            if (!gridB.IsInsideGrid(gridBX, gridBZ))
                return;

            GridCellData cellA = gridA.GetCell(gridAX, gridAZ);
            GridCellData cellB = gridB.GetCell(gridBX, gridBZ);

            if (cellA == null || cellB == null)
                return;

            Vector3 a =
                gridA.GetCellCenterWorldPosition(
                    gridAX,
                    gridAZ,
                    cellA.elevation);

            Vector3 b =
                gridB.GetCellCenterWorldPosition(
                    gridBX,
                    gridBZ,
                    cellB.elevation);

            Gizmos.color = active ? Color.green : Color.red;

            Gizmos.DrawLine(a, b);

            Gizmos.DrawWireSphere(a, 0.25f);
            Gizmos.DrawWireSphere(b, 0.25f);
        }
    }
}