using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Example gameplay input for placing objects on the grid at runtime.
    /// Not required by the system - feel free to replace with your own UI/input
    /// (drag-and-drop from an inventory panel, touch input, etc). This just
    /// demonstrates the GridObjectManager API end to end so you have something
    /// to press Play and test immediately. Works automatically no matter how
    /// many grids GridObjectManager is watching.
    ///
    /// Controls: number keys 1-4 select Wall/Trap/Spell/Hero, left-click places
    /// the selected one on the cell under the cursor, right-click removes
    /// whatever is on the cell under the cursor.
    /// </summary>
    public class GridPlacementController : MonoBehaviour
    {
        [Header("References")]
        public GridObjectManager objectManager;
        [Tooltip("Camera used to convert mouse position into a world ray. Defaults to Camera.main if left empty.")]
        public Camera gameCamera;

        [Header("Definitions To Place (assign your ScriptableObject assets)")]
        public WallDefinition wallDefinition;
        public TrapDefinition trapDefinition;
        public SpellDefinition spellDefinition;
        public HeroDefinition heroDefinition;

        private GridObjectDefinition selectedDefinition;

        private void Awake()
        {
            if (gameCamera == null) gameCamera = Camera.main;

            if (objectManager == null)
                Debug.LogWarning("[GridPlacementController] 'Object Manager' isn't assigned - placement input will be ignored.", this);

            if (gameCamera == null)
                Debug.LogWarning("[GridPlacementController] No camera assigned and no Camera.main found (is a camera tagged 'MainCamera' in the scene?) - placement input will be ignored.", this);
        }

        private void Update()
        {
            HandleSelectionInput();
            HandlePlacementInput();
        }

        private void HandleSelectionInput()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) SelectDefinition(wallDefinition, "Wall");
            if (Input.GetKeyDown(KeyCode.Alpha2)) SelectDefinition(trapDefinition, "Trap");
            if (Input.GetKeyDown(KeyCode.Alpha3)) SelectDefinition(spellDefinition, "Spell");
            if (Input.GetKeyDown(KeyCode.Alpha4)) SelectDefinition(heroDefinition, "Hero");
        }

        private void SelectDefinition(GridObjectDefinition definition, string label)
        {
            selectedDefinition = definition;
            if (definition == null)
                Debug.LogWarning($"[GridPlacementController] Selected {label}, but its Definition field isn't assigned in the inspector - nothing will place.", this);
        }

        private void HandlePlacementInput()
        {
            if (objectManager == null || gameCamera == null)
                return;

            // Left click: place the currently selected object on the hovered cell,
            // on whichever grid the cursor happens to be over.
            if (Input.GetMouseButtonDown(0))
            {
                if (selectedDefinition == null)
                {
                    Debug.LogWarning("[GridPlacementController] Left-clicked, but nothing is selected yet - press 1/2/3/4 first to pick Wall/Trap/Spell/Hero.");
                }
                else
                {
                    Ray ray = gameCamera.ScreenPointToRay(Input.mousePosition);
                    if (objectManager.TryGetCellUnderRay(ray, out GridManager hitGrid, out int x, out int z))
                    {
                        objectManager.TryPlaceObject(hitGrid, x, z, selectedDefinition);
                    }
                }
            }

            // Right click: remove whatever is on the hovered cell.
            if (Input.GetMouseButtonDown(1))
            {
                Ray ray = gameCamera.ScreenPointToRay(Input.mousePosition);
                if (objectManager.TryGetCellUnderRay(ray, out GridManager hitGrid, out int x, out int z))
                {
                    objectManager.RemoveObjectAt(hitGrid, x, z);
                }
            }
        }
    }
}