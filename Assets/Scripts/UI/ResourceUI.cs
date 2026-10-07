using UnityEngine;
using TMPro;

namespace GridSystem
{
    public class ResourceUI : MonoBehaviour
    {
        [Header("References")]
        public LevelResourceManager resourceManager;

        public TMP_Text goldText;
        public TMP_Text manaText;

        private void Update()
        {
            if (resourceManager == null)
                return;

            UpdateUI();
        }

        private void UpdateUI()
        {
            if (goldText != null)
            {
                goldText.text =
                    "Gold: " + resourceManager.CurrentGold;
            }

            if (manaText != null)
            {
                manaText.text =
                    "Mana: " + resourceManager.CurrentMana;
            }
        }
    }
}