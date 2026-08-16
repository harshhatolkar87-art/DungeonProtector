using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Create via: Right-click in Project window -> Create -> Grid System -> Objects -> Hero Definition
    /// </summary>
    [CreateAssetMenu(fileName = "New Hero", menuName = "Grid System/Objects/Hero Definition")]
    public class HeroDefinition : GridObjectDefinition
    {
        public override GridObjectType ObjectType => GridObjectType.Hero;

        [Header("Hero Stats")]
        public int maxHealth = 100;
        public float moveSpeed = 3.5f;
        public int attackDamage = 15;
        public float attackRange = 1.5f;
    }
}