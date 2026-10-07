using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GridSystem
{
    /// <summary>
    /// Drives a COC-style selection panel: three separate category blocks
    /// (Traps / Spells / Heroes), each showing a row of icon buttons for that
    /// category's Definition assets, but all sharing ONE exclusive selection -
    /// picking a hero deselects whatever trap/spell was previously armed, just
    /// like tapping a different unit in Clash of Clans' selection bar.
    ///
    /// Setup:
    /// 1. Build a Button prefab (square icon + optional name label + a child
    ///    "selected" highlight border + optional count badge), add the
    ///    PlacementButton component to it, and wire those fields.
    /// 2. In your Canvas, make three panels side by side (or however you want
    ///    them laid out) - "Traps", "Spells", "Heroes" - each with a header
    ///    Text and a child RectTransform with a Horizontal/Grid Layout Group;
    ///    that child is what you assign to trapsContainer/spellsContainer/
    ///    heroesContainer below.
    /// 3. Put this component anywhere, assign objectManager, gameCamera,
    ///    buttonPrefab, the three containers, and fill in the three
    ///    definition lists with the Trap/Spell/Hero Definition assets you
    ///    want available.
    /// </summary>
    public class PlacementUIController : MonoBehaviour
    {
        [Header("Placement")]
        public GridObjectManager objectManager;
        [Tooltip("Camera used to convert clicks into a world ray. Defaults to Camera.main if left empty.")]
        public Camera gameCamera;

        [Header("Shared Button Prefab")]
        [Tooltip("Prefab with a PlacementButton component - one gets instantiated per definition, into whichever category container it belongs to.")]
        public PlacementButton buttonPrefab;

        [Header("Traps Block")]
        public RectTransform trapsContainer;
        public List<TrapDefinition> trapDefinitions = new List<TrapDefinition>();

        [Header("Spells Block")]
        public RectTransform spellsContainer;
        public List<SpellDefinition> spellDefinitions = new List<SpellDefinition>();

        [Header("Heroes Block")]
        public RectTransform heroesContainer;
        public List<HeroDefinition> heroDefinitions = new List<HeroDefinition>();

        [Header("Behaviour")]
        [Tooltip("If true, the selection stays active after placing so you can place several of the same thing in a row. If false, it deselects after each placement.")]
        public bool keepSelectedAfterPlacing = true;
        [Tooltip("Right-click (or Escape) cancels the current selection.")]
        public bool allowCancelSelection = true;

        /// <summary>Whichever single item is currently armed for placement, across all three categories.</summary>
        public GridObjectDefinition SelectedDefinition { get; private set; }

        private readonly List<PlacementButton> spawnedButtons = new List<PlacementButton>();

        private void Awake()
        {
            if (gameCamera == null) gameCamera = Camera.main;
        }

        private void Start()
        {
            BuildButtons();
        }

        private void BuildButtons()
        {
            if (buttonPrefab == null)
            {
                Debug.LogWarning("[PlacementUIController] Button Prefab not assigned - no UI will be shown.", this);
                return;
            }

            BuildButtonsForCategory(trapDefinitions, trapsContainer, "Traps");
            BuildButtonsForCategory(spellDefinitions, spellsContainer, "Spells");
            BuildButtonsForCategory(heroDefinitions, heroesContainer, "Heroes");
        }

        private void BuildButtonsForCategory<T>(List<T> definitions, RectTransform container, string categoryName)
            where T : GridObjectDefinition
        {
            if (definitions == null || definitions.Count == 0)
                return;

            if (container == null)
            {
                Debug.LogWarning($"[PlacementUIController] {categoryName} has {definitions.Count} definition(s) configured, but its container isn't assigned - skipping.", this);
                return;
            }

            int created = 0;

            for (int i = 0; i < definitions.Count; i++)
            {
                var definition = definitions[i];

                if (definition == null)
                {
                    Debug.LogWarning($"[PlacementUIController] {categoryName} list, slot {i}, is empty (None) in the Inspector - no button created for it.", this);
                    continue;
                }

                var buttonInstance = Instantiate(buttonPrefab, container);
                buttonInstance.Initialize(definition, Select);
                spawnedButtons.Add(buttonInstance);
                created++;
            }

            Debug.Log($"[PlacementUIController] {categoryName}: created {created}/{definitions.Count} button(s) under '{container.name}'.", this);
        }

        /// <summary>Selects (or, if already selected, deselects) a definition to place - shared across all three categories.</summary>
        public void Select(GridObjectDefinition definition)
        {
            SelectedDefinition = SelectedDefinition == definition ? null : definition;

            foreach (var button in spawnedButtons)
                button.SetSelected(button.Definition == SelectedDefinition);
        }

        public void ClearSelection()
        {
            SelectedDefinition = null;
            foreach (var button in spawnedButtons)
                button.SetSelected(false);
        }

        private void Update()
        {
            HandleCancelInput();
            HandlePlacementInput();
        }

        private void HandleCancelInput()
        {
            if (!allowCancelSelection || SelectedDefinition == null) return;

            if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
            {
                ClearSelection();
            }
        }

        private void HandlePlacementInput()
        {
            if (SelectedDefinition == null) return;
            if (objectManager == null || gameCamera == null) return;
            if (!Input.GetMouseButtonDown(0)) return;

            // Don't place through UI clicks (e.g. clicking a button itself).
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            Ray ray = gameCamera.ScreenPointToRay(Input.mousePosition);
            if (!objectManager.TryGetCellUnderRay(ray, out GridManager grid, out int x, out int z))
                return;

            bool placed = objectManager.TryPlaceObject(grid, x, z, SelectedDefinition);

            if (placed && !keepSelectedAfterPlacing)
            {
                ClearSelection();
            }
        }
    }
}