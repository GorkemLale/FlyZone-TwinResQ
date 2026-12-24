using FlyZone.Core.Text;
using FlyZone.UI.Hangar;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.UI
{
    /// <summary>
    /// The garage's Arabic shelf signs, drawn by the text engine into a texture: the stroke font that paints the English and
    /// Turkish signs cannot join letters. One cell per shelf, in the same order and grid as the painted sheets.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class GarageSigns : MonoBehaviour
    {
        [SerializeField] string[] slots = System.Array.Empty<string>();
        [SerializeField] int columns = 1, rows = 1;

        public void Configure(string[] shelves, int across, int down) => (slots, columns, rows) = (shelves, across, down);

        void OnEnable()
        {
            Loc.Changed += Redraw;
            Redraw();
        }

        void OnDisable() => Loc.Changed -= Redraw;

        void Redraw()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            if (root == null || !Loc.RightToLeft) return;
            Draw(root, slots, columns, rows);
        }

        internal static void Draw(VisualElement root, string[] slots, int columns, int rows)
        {
            root.Clear();
            // For the pointer this panel lies, unseen, over the top left of the screen: its texture's size, in pixels.
            // Whatever is in it must let clicks through to the menus.
            root.pickingMode = PickingMode.Ignore;
            root.style.position = Position.Absolute;
            root.style.left = root.style.right = root.style.top = root.style.bottom = 0;
            root.style.flexDirection = FlexDirection.Row;
            root.style.flexWrap = Wrap.Wrap;
            root.style.alignContent = Align.FlexStart;
            foreach (var slot in slots)
            {
                var cell = new VisualElement { pickingMode = PickingMode.Ignore };
                cell.style.width = Length.Percent(100f / columns);
                cell.style.height = Length.Percent(100f / rows);
                cell.style.backgroundColor = new Color(.05f, .12f, .2f);
                cell.style.paddingLeft = cell.style.paddingRight = cell.style.paddingTop = cell.style.paddingBottom = 9;
                var sign = new Label(Text(slot)) { languageDirection = LanguageDirection.RTL, pickingMode = PickingMode.Ignore };
                sign.style.flexGrow = 1;
                sign.style.marginLeft = sign.style.marginRight = sign.style.marginTop = sign.style.marginBottom = 0;
                sign.style.paddingLeft = sign.style.paddingRight = sign.style.paddingTop = sign.style.paddingBottom = 0;
                sign.style.borderLeftWidth = sign.style.borderRightWidth = sign.style.borderTopWidth = sign.style.borderBottomWidth = 3;
                sign.style.borderLeftColor = sign.style.borderRightColor = sign.style.borderTopColor = sign.style.borderBottomColor = new Color(.96f, .65f, .14f);
                sign.style.borderTopLeftRadius = sign.style.borderTopRightRadius = sign.style.borderBottomLeftRadius = sign.style.borderBottomRightRadius = 12;
                sign.style.color = new Color(.97f, .98f, 1);
                sign.style.fontSize = 41;
                sign.style.unityFontStyleAndWeight = FontStyle.Bold;
                sign.style.unityTextAlign = TextAnchor.MiddleCenter;
                sign.style.unityTextGenerator = TextGeneratorType.Advanced;
                cell.Add(sign);
                root.Add(cell);
            }
        }

        /// <summary>What a shelf's sign says, in the language that is set.</summary>
        public static string Text(string slot) => Loc.Upper(BenchPanelViewModel.SlotLabel(slot).Replace("×4", "").Trim());
    }
}
