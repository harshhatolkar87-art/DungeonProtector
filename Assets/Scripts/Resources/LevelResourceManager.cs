using UnityEngine;

namespace GridSystem
{
    public class LevelResourceManager : MonoBehaviour
    {
        [Header("Level Starting Resources")]
        [Min(0)]
        public int startingGold = 1000;

        [Min(0)]
        public int startingMana = 100;

        [Header("Current Resources")]
        [SerializeField]
        private int currentGold;

        [SerializeField]
        private int currentMana;

        public int CurrentGold => currentGold;
        public int CurrentMana => currentMana;

        private void Awake()
        {
            ResetResources();
        }

        // =========================================================
        // RESET
        // =========================================================

        public void ResetResources()
        {
            currentGold = startingGold;
            currentMana = startingMana;
        }

        // =========================================================
        // GOLD
        // =========================================================

        public bool HasEnoughGold(int amount)
        {
            return currentGold >= amount;
        }

        public bool SpendGold(int amount)
        {
            if (amount < 0)
            {
                Debug.LogWarning("Cannot spend negative gold.");
                return false;
            }

            if (currentGold < amount)
            {
                Debug.Log("Not enough gold!");
                return false;
            }

            currentGold -= amount;

            Debug.Log(
                $"Spent {amount} gold. Remaining gold: {currentGold}"
            );

            return true;
        }

        public void AddGold(int amount)
        {
            if (amount <= 0)
                return;

            currentGold += amount;
        }

        // =========================================================
        // MANA
        // =========================================================

        public bool HasEnoughMana(int amount)
        {
            return currentMana >= amount;
        }

        public bool SpendMana(int amount)
        {
            if (amount < 0)
            {
                Debug.LogWarning("Cannot spend negative mana.");
                return false;
            }

            if (currentMana < amount)
            {
                Debug.Log("Not enough mana!");
                return false;
            }

            currentMana -= amount;

            Debug.Log(
                $"Spent {amount} mana. Remaining mana: {currentMana}"
            );

            return true;
        }

        public void AddMana(int amount)
        {
            if (amount <= 0)
                return;

            currentMana += amount;
        }

        // =========================================================
        // OBJECT COST
        // =========================================================

        /// <summary>
        /// Checks whether the player can afford a GridObjectDefinition.
        ///
        /// Heroes, Traps and Walls use gold.
        /// Spells use mana.
        /// </summary>
        public bool CanAfford(GridObjectDefinition definition)
        {
            if (definition == null)
                return false;

            // Spells use mana
            if (definition.ObjectType == GridObjectType.Spell)
            {
                SpellDefinition spell = definition as SpellDefinition;

                if (spell == null)
                    return false;

                return HasEnoughMana(spell.manaCost);
            }

            // Everything else uses gold
            return HasEnoughGold(definition.goldCost);
        }

        /// <summary>
        /// Spends the appropriate resource for an object.
        /// Returns true if payment was successful.
        /// </summary>
        public bool TrySpendForObject(GridObjectDefinition definition)
        {
            if (definition == null)
            {
                Debug.LogWarning("TrySpendForObject received null definition.");
                return false;
            }

            // SPELL
            if (definition.ObjectType == GridObjectType.Spell)
            {
                SpellDefinition spell = definition as SpellDefinition;

                if (spell == null)
                    return false;

                return SpendMana(spell.manaCost);
            }

            // HERO / TRAP / WALL
            return SpendGold(definition.goldCost);
        }

        /// <summary>
        /// Returns the resource cost as a number.
        /// </summary>
        public int GetCost(GridObjectDefinition definition)
        {
            if (definition == null)
                return 0;

            if (definition.ObjectType == GridObjectType.Spell)
            {
                SpellDefinition spell = definition as SpellDefinition;

                if (spell != null)
                    return spell.manaCost;
            }

            return definition.goldCost;
        }

        /// <summary>
        /// Returns the resource type used by this object.
        /// </summary>
        public string GetCostType(GridObjectDefinition definition)
        {
            if (definition == null)
                return "";

            if (definition.ObjectType == GridObjectType.Spell)
                return "Mana";

            return "Gold";
        }
    }
}