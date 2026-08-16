using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Create via: Right-click in Project window -> Create -> Grid System -> Objects -> Spell Definition
    /// Spells often want a short autoRemoveAfterSeconds (inherited from the base class) since
    /// they're usually a temporary effect placed on a cell rather than a permanent structure.
    /// </summary>
    [CreateAssetMenu(fileName = "New Spell", menuName = "Grid System/Objects/Spell Definition")]
    public class SpellDefinition : GridObjectDefinition
    {
        public override GridObjectType ObjectType => GridObjectType.Spell;

        [Header("Spell Stats")]
        public int manaCost = 10;
        public float castRange = 5f;
        public float cooldown = 2f;
        public int damage = 20;
        public float areaOfEffectRadius = 0f;
    }
}