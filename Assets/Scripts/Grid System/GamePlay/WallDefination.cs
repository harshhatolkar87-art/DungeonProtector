using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Create via: Right-click in Project window -> Create -> Grid System -> Objects -> Wall Definition
    /// </summary>
    [CreateAssetMenu(fileName = "New Wall", menuName = "Grid System/Objects/Wall Definition")]
    public class WallDefinition : GridObjectDefinition
    {
        public override GridObjectType ObjectType => GridObjectType.Wall;

        [Header("Wall Stats")]
        public int maxHealth = 100;
        public bool blocksMovement = true;
        public bool blocksProjectiles = true;

        public override bool BlocksMovement => blocksMovement;
    }
}