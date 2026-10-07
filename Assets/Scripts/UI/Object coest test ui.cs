using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace GridSystem
{
    public class GridObjectUIItem : MonoBehaviour
    {
        [Header("UI References")]
        public Image iconImage;
        public TMP_Text nameText;
        public TMP_Text costText;

        [Header("Optional")]
        public Image backgroundImage;

        private GridObjectDefinition definition;
        private LevelResourceManager resourceManager;

        public void Setup(
            GridObjectDefinition newDefinition,
            LevelResourceManager newResourceManager)
        {
            definition = newDefinition;
            resourceManager = newResourceManager;

            UpdateVisuals();
        }

        private void Start()
        {
            UpdateVisuals();
        }

        private void Update()
        {
            // Keep affordability updated if resources change.
            UpdateAffordability();
        }

        private void UpdateVisuals()
        {
            if (definition == null)
                return;

            // -------------------------
            // NAME
            // -------------------------

            if (nameText != null)
            {
                nameText.text = definition.displayName;
            }

            // -------------------------
            // ICON
            // -------------------------

            if (iconImage != null)
            {
                iconImage.sprite = definition.icon;
                iconImage.enabled = definition.icon != null;
            }

            // -------------------------
            // COST
            // -------------------------

            UpdateCost();

            // -------------------------
            // AFFORDABILITY
            // -------------------------

            UpdateAffordability();
        }

        private void UpdateCost()
        {
            if (costText == null || definition == null)
                return;

            if (definition.ObjectType == GridObjectType.Spell)
            {
                SpellDefinition spell =
                    definition as SpellDefinition;

                if (spell != null)
                {
                    costText.text = "Mana: " + spell.manaCost;
                }
            }
            else
            {
                costText.text =
                    "Gold: " + definition.goldCost;
            }
        }

        private void UpdateAffordability()
        {
            if (definition == null || resourceManager == null)
                return;

            bool canAfford = false;

            if (definition.ObjectType == GridObjectType.Spell)
            {
                SpellDefinition spell =
                    definition as SpellDefinition;

                if (spell != null)
                {
                    canAfford =
                        resourceManager.HasEnoughMana(
                            spell.manaCost
                        );
                }
            }
            else
            {
                canAfford =
                    resourceManager.HasEnoughGold(
                        definition.goldCost
                    );
            }

            // Change transparency.
            if (iconImage != null)
            {
                Color color = iconImage.color;

                color.a = canAfford ? 1f : 0.4f;

                iconImage.color = color;
            }

            if (nameText != null)
            {
                Color color = nameText.color;

                color.a = canAfford ? 1f : 0.4f;

                nameText.color = color;
            }

            if (costText != null)
            {
                Color color = costText.color;

                color.a = canAfford ? 1f : 0.4f;

                costText.color = color;
            }
        }
    }
}