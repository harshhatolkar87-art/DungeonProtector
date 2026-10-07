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
        [SerializeField]
        private int currentGold;

        [SerializeField]
        private int currentMana;

        public int CurrentGold => currentGold;
        public int CurrentMana => currentMana;

        private void Start()
        {
            ResetResources();
        }

        public void ResetResources()
        {
            currentGold = startingGold;
            currentMana = startingMana;

            Debug.Log(
                $"Resources Reset - Gold: {currentGold}, Mana: {currentMana}"
            );
        }

        // =========================
        // GOLD
        // =========================

        public bool HasEnoughGold(int amount)
        {
            return currentGold >= amount;
        }

        public bool SpendGold(int amount)
        {
            if (amount <= 0)
                return false;

            if (!HasEnoughGold(amount))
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

            Debug.Log(
                $"Added {amount} gold. Current gold: {currentGold}"
            );
        }

        // =========================
        // MANA
        // =========================

        public bool HasEnoughMana(int amount)
        {
            return currentMana >= amount;
        }

        public bool SpendMana(int amount)
        {
            if (amount <= 0)
                return false;

            if (!HasEnoughMana(amount))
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

            Debug.Log(
                $"Added {amount} mana. Current mana: {currentMana}"
            );
        }
    }
}