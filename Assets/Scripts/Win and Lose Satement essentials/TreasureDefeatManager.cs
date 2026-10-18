
using UnityEngine;

namespace GridSystem
{
    public class TreasureDefeatManager : MonoBehaviour
    {
        [Header("Defeat Settings")]
        [SerializeField]
        private DefeatUI defeatUI;

        [SerializeField]
        private bool pauseGameOnDefeat = true;

        private int initialChestCount;
        private bool defeatTriggered;

        private void Start()
        {
            // TreasureChest.OnEnable registers the scene's chests.
            initialChestCount = TreasureChest.All.Count;

            if (initialChestCount == 0)
            {
                Debug.LogWarning(
                    "[TreasureDefeatManager] No active treasure chests found.",
                    this);
            }
        }

        private void Update()
        {
            if (defeatTriggered || initialChestCount <= 0)
                return;

            // Existing TreasureChest.Loot() destroys the chest.
            // OnDisable removes it from TreasureChest.All.
            if (TreasureChest.All.Count == 0)
            {
                TriggerDefeat();
            }
        }

        private void TriggerDefeat()
        {
            if (defeatTriggered)
                return;

            defeatTriggered = true;

            Debug.Log(
                "DEFEAT: All treasure chests have been looted!");

            if (pauseGameOnDefeat)
            {
                Time.timeScale = 0f;
            }

            if (defeatUI != null)
            {
                defeatUI.ShowDefeat();
            }
        }
    }
}
