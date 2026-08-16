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
        }

        private void Update()
        {
            HandleSelectionInput();
            HandlePlacementInput();
        }

        private void HandleSelectionInput()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) selectedDefinition = wallDefinition;
            if (Input.GetKeyDown(KeyCode.Alpha2)) selectedDefinition = trapDefinition;
            if (Input.GetKeyDown(KeyCode.Alpha3)) selectedDefinition = spellDefinition;
            if (Input.GetKeyDown(KeyCode.Alpha4)) selectedDefinition = heroDefinition;
        }

        private void HandlePlacementInput()
        {
            if (objectManager == null || gameCamera == null)
                return;

            // Left click: place the currently selected object on the hovered cell,
            // on whichever grid the cursor happens to be over.
            if (selectedDefinition != null && Input.GetMouseButtonDown(0))
            {
                Ray ray = gameCamera.ScreenPointToRay(Input.mousePosition);
                if (objectManager.TryGetCellUnderRay(ray, out GridManager hitGrid, out int x, out int z))
                {
                    objectManager.TryPlaceObject(hitGrid, x, z, selectedDefinition);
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