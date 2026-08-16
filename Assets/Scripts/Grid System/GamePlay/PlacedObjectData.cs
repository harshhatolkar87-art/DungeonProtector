using System;
using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Runtime record of one object placed on the grid: which cell it's on,
    /// which Definition it came from, and the actual spawned instance.
    /// </summary>
    [Serializable]
    public class PlacedObjectData
    {
        public int x;
        public int z;
        public GridObjectDefinition definition;
        public GameObject instance;

        public Vector2Int Coordinates => new Vector2Int(x, z);
    }
}