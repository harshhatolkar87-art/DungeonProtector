using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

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
        [Tooltip("Shown in the Traps panel. Mix TrapDefinition and WallDefinition assets here if you want Walls selectable from this same block.")]
        public RectTransform trapsContainer;
        public List<GridObjectDefinition> trapDefinitions = new List<GridObjectDefinition>();
        [Tooltip("Walls show up in the SAME block as Traps (not a separate panel) - both lists feed into trapsContainer above.")]
        public List<WallDefinition> wallDefinitions = new List<WallDefinition>();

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
                Debug.LogWarning(
                    "[PlacementUIController] Button Prefab not assigned.",
                    this);
                return;
            }

            // Traps: Vertical
            EnsureLayoutGroup(trapsContainer, true);
            BuildButtonsForCategory(trapDefinitions, trapsContainer, "Traps");
            BuildButtonsForCategory(wallDefinitions, trapsContainer, "Walls");

            // Spells: Vertical
            EnsureLayoutGroup(spellsContainer, true);
            BuildButtonsForCategory(spellDefinitions, spellsContainer, "Spells");

            // Heroes: Horizontal
            EnsureLayoutGroup(heroesContainer, false);
            BuildButtonsForCategory(heroDefinitions, heroesContainer, "Heroes");
        }


        private void BuildButtonsForCategory<T>(
            List<T> definitions,
            RectTransform container,
            string categoryName)
            where T : GridObjectDefinition
        {
            if (definitions == null || definitions.Count == 0)
                return;

            if (container == null)
            {
                Debug.LogWarning(
                    $"[PlacementUIController] {categoryName} container is not assigned.",
                    this);
                return;
            }

            int created = 0;

            for (int i = 0; i < definitions.Count; i++)
            {
                var definition = definitions[i];

                if (definition == null)
                {
                    Debug.LogWarning(
                        $"[PlacementUIController] {categoryName} slot {i} is empty.",
                        this);
                    continue;
                }

                PlacementButton buttonInstance =
                    Instantiate(buttonPrefab, container);

                EnsureButtonHasSize(buttonInstance);

                buttonInstance.Initialize(definition, Select);

                spawnedButtons.Add(buttonInstance);

                created++;
            }

            Debug.Log(
                $"[PlacementUIController] {categoryName}: created {created}/{definitions.Count} buttons.",
                this);
        }


        /// <summary>
        /// Makes sure a container actually lays its children out in a row instead of
        /// stacking them all at the same position (which happens with a plain
        /// RectTransform and no Layout Group - looks like "only one button" when
        /// there are really several, perfectly overlapping). Adds a
        /// HorizontalLayoutGroup + ContentSizeFitter automatically if missing, so
        /// this works regardless of whether the container was set up correctly by
        /// hand. Safe to call multiple times - does nothing if already present.
        /// </summary>



        private void EnsureLayoutGroup(RectTransform container, bool vertical)
        {
            if (container == null)
            {
                Debug.LogError(
                    "[PlacementUIController] Container is missing!",
                    this);
                return;
            }

            // Remove conflicting layout components.
            HorizontalLayoutGroup horizontal =
                container.GetComponent<HorizontalLayoutGroup>();

            VerticalLayoutGroup verticalGroup =
                container.GetComponent<VerticalLayoutGroup>();

            GridLayoutGroup grid =
                container.GetComponent<GridLayoutGroup>();

            if (horizontal != null)
                Destroy(horizontal);

            if (verticalGroup != null)
                Destroy(verticalGroup);

            if (grid != null)
                Destroy(grid);

            if (vertical)
            {
                VerticalLayoutGroup layout =
                    container.gameObject.AddComponent<VerticalLayoutGroup>();

                layout.spacing = 10f;
                layout.padding = new RectOffset(8, 8, 8, 8);
                layout.childAlignment = TextAnchor.UpperCenter;
                layout.childControlWidth = false;
                layout.childControlHeight = false;
                layout.childForceExpandWidth = false;
                layout.childForceExpandHeight = false;
            }
            else
            {
                HorizontalLayoutGroup layout =
                    container.gameObject.AddComponent<HorizontalLayoutGroup>();

                layout.spacing = 10f;
                layout.padding = new RectOffset(8, 8, 8, 8);
                layout.childAlignment = TextAnchor.MiddleLeft;
                layout.childControlWidth = false;
                layout.childControlHeight = false;
                layout.childForceExpandWidth = false;
                layout.childForceExpandHeight = false;
            }

            ContentSizeFitter fitter =
                container.GetComponent<ContentSizeFitter>();

            if (fitter == null)
                fitter = container.gameObject.AddComponent<ContentSizeFitter>();

            // Only expand in the direction of the layout.
            fitter.horizontalFit = vertical
                ? ContentSizeFitter.FitMode.Unconstrained
                : ContentSizeFitter.FitMode.PreferredSize;

            fitter.verticalFit = vertical
                ? ContentSizeFitter.FitMode.PreferredSize
                : ContentSizeFitter.FitMode.Unconstrained;
        }



        /// <summary>
        /// With childControlWidth/Height off, a layout group uses each child's own
        /// RectTransform size. A prefab with stretched anchors or a zero size
        /// collapses to nothing (looks like the button never appeared). Give it a
        /// fixed center anchor and a sane size in that case.
        /// </summary>
        private void EnsureButtonHasSize(PlacementButton button)
        {
            var rect = (RectTransform)button.transform;

            if (rect.anchorMin != rect.anchorMax)
            {
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(90f, 90f);
            }
            else if (rect.sizeDelta.x < 1f || rect.sizeDelta.y < 1f)
            {
                rect.sizeDelta = new Vector2(90f, 90f);
            }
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