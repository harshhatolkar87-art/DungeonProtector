using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Create via: Right-click in Project window -> Create -> Grid System -> Objects -> Trap Definition
    /// </summary>
    [CreateAssetMenu(fileName = "New Trap", menuName = "Grid System/Objects/Trap Definition")]
    public class TrapDefinition : GridObjectDefinition
    {
        public override GridObjectType ObjectType => GridObjectType.Trap;

        [Header("Trap Stats")]
        public int damage = 10;
        public float triggerCooldown = 1f;
        public bool destroyAfterTrigger = false;
        public bool isHiddenUntilTriggered = true;
    }
}