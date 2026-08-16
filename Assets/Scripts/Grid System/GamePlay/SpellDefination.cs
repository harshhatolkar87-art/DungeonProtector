using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Create via: Right-click in Project window -> Create -> Grid System -> Objects -> Spell Definition
    /// Spells default to a short auto-remove duration since they're usually a
    /// temporary effect placed on a cell rather than a permanent structure -
    /// tweak or zero out autoRemoveAfterSeconds (inherited) per asset as needed.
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