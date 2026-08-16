using System;
using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Runtime/edit-time data for a single grid cell.
    /// Kept as a plain serializable class (not a MonoBehaviour) so the
    /// whole grid's state can be saved on the GridManager itself.
    /// </summary>
    [Serializable]
    public class GridCellData
    {
        public int x;
        public int z;
        public GridLayerType layerType;

        [Tooltip("Height level of this cell. 0 = base ground level. Positive = raised, negative = sunken.")]
        public int elevation;

        [Tooltip("The spawned prefab instance currently representing this cell.")]
        public GameObject instance;

        public Vector2Int Coordinates => new Vector2Int(x, z);
    }
}