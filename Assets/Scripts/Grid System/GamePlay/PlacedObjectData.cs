using System;
using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Runtime record of one object placed on the grid: which GridManager and
    /// cell it's on, which Definition it came from, and the spawned instance.
    /// The grid reference matters once you have more than one GridManager in
    /// the scene, since (x, z) alone is ambiguous across multiple grids.
    /// </summary>
    [Serializable]
    public class PlacedObjectData
    {
        public GridManager grid;
        public int x;
        public int z;
        public GridObjectDefinition definition;
        public GameObject instance;

        public Vector2Int Coordinates => new Vector2Int(x, z);
    }
}