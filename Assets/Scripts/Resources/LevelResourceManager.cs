
using UnityEngine;

namespace GridSystem
{
    public class LevelResourceManager : MonoBehaviour
    {
        [Header("Starting Resources")]
        [Min(0)]
        public int startingGold = 1000;

        [Min(0)]
        public int startingMana = 100;

        [Header("Current Resources")]
        [SerializeField] private int currentGold;
        [SerializeField] private int currentMana;

        public int CurrentGold => currentGold;
        public int CurrentMana => currentMana;

        private void Start()
        {
            ResetResources();
        }

        public void ResetResources()
        {
            currentGold = Mathf.Max(0, startingGold);
            currentMana = Mathf.Max(0, startingMana);

            Debug.Log(
                $"Resources Reset - Gold: {currentGold}, Mana: {currentMana}",
                this
            );
        }

        public bool HasEnoughGold(int amount)
        {
            return currentGold >= Mathf.Max(0, amount);
        }

        public bool SpendGold(int amount)
        {
            if (amount < 0) return false;
            if (amount == 0) return true;

            if (!HasEnoughGold(amount))
            {
                Debug.Log("Not enough gold!", this);
                return false;
            }

            currentGold -= amount;

            Debug.Log(
                $"Spent {amount} gold. Remaining gold: {currentGold}",
                this
            );

            return true;
        }

        public void AddGold(int amount)
        {
            if (amount <= 0) return;

            currentGold += amount;

            Debug.Log(
                $"Added {amount} gold. Current gold: {currentGold}",
                this
            );
        }

        public bool HasEnoughMana(int amount)
        {
            return currentMana >= Mathf.Max(0, amount);
        }

        public bool SpendMana(int amount)
        {
            if (amount < 0) return false;
            if (amount == 0) return true;

            if (!HasEnoughMana(amount))
            {
                Debug.Log("Not enough mana!", this);
                return false;
            }

            currentMana -= amount;

            Debug.Log(
                $"Spent {amount} mana. Remaining mana: {currentMana}",
                this
            );

            return true;
        }

        public void AddMana(int amount)
        {
            if (amount <= 0) return;

            currentMana += amount;

            Debug.Log(
                $"Added {amount} mana. Current mana: {currentMana}",
                this
            );
        }

        /// <summary>
        /// Checks whether the player can afford a definition.
        /// Spells use manaCost; all other definitions use goldCost.
        /// </summary>
        public bool CanAfford(GridObjectDefinition definition)
        {
            if (definition == null)
                return false;

            if (definition is SpellDefinition spell)
                return HasEnoughMana(Mathf.Max(0, spell.manaCost));

            return HasEnoughGold(Mathf.Max(0, definition.goldCost));
        }

        /// <summary>
        /// Spends the resource associated with a definition.
        /// A zero-cost definition succeeds without changing resources.
        /// </summary>
        public bool TrySpendForObject(GridObjectDefinition definition)
        {
            if (definition == null)
                return false;

            if (definition is SpellDefinition spell)
                return SpendMana(Mathf.Max(0, spell.manaCost));

            return SpendGold(Mathf.Max(0, definition.goldCost));
        }
    }
}
