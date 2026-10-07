using UnityEngine;
using UnityEngine.UI;

namespace GridSystem
{
    /// <summary>
    /// One icon button in the placement UI, representing a single placeable
    /// GridObjectDefinition (a specific Trap, Spell, or Hero). Put this on a
    /// square Button prefab alongside:
    ///  - an Image for the icon
    ///  - a Text for the name label (optional)
    ///  - a child Image/GameObject used as the "selected" highlight border
    ///  - a Text used as a small count badge in the corner (optional, COC-style)
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class PlacementButton : MonoBehaviour
    {
        [Header("References (assign on the prefab)")]
        [Tooltip("Shows the definition's icon sprite.")]
        public Image icon;
        [Tooltip("Shows the definition's display name. Optional - leave unassigned to hide.")]
        public Text label;
        [Tooltip("Enabled while this button is the selected one - a colored border/glow Image works well.")]
        public GameObject selectedHighlight;
        [Tooltip("Small badge in the corner showing a count (e.g. how many are available). Optional - leave unassigned to hide.")]
        public Text countBadge;

        public GridObjectDefinition Definition { get; private set; }

        private Button button;

        private void Awake()
        {
            button = GetComponent<Button>();
        }

        /// <summary>
        /// count: pass null to hide the count badge entirely (unlimited placements),
        /// or a number to show it (e.g. "x2") - handy if you later want to limit how
        /// many of something can be placed, COC-army-style.
        /// </summary>
        public void Initialize(GridObjectDefinition definition, System.Action<GridObjectDefinition> onClicked, int? count = null)
        {
            Definition = definition;

            if (icon != null)
            {
                icon.sprite = definition.icon;
                icon.enabled = definition.icon != null;
            }

            if (label != null)
            {
                label.text = !string.IsNullOrEmpty(definition.displayName) ? definition.displayName : definition.name;
            }
            else
            {
                Debug.LogWarning($"[PlacementButton] '{name}' has no Label assigned - the display name for '{definition.name}' won't show. Drag a Text component into the Label field on this prefab.", this);
            }

            SetCount(count);
            SetSelected(false);

            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClicked?.Invoke(Definition));
        }

        public void SetCount(int? count)
        {
            if (countBadge == null) return;

            countBadge.gameObject.SetActive(count.HasValue);
            if (count.HasValue) countBadge.text = "x" + count.Value;
        }

        public void SetSelected(bool selected)
        {
            if (selectedHighlight != null)
                selectedHighlight.SetActive(selected);
        }
    }
}