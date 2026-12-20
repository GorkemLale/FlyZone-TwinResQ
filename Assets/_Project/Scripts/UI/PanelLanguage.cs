using FlyZone.Core.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.UI
{
    /// <summary>
    /// Turns a whole panel (every document that shares its PanelSettings) to the direction of the language: in Arabic the
    /// class "rtl" and Rtl.uss mirror the contents, and the text engine that joins Arabic letters takes over.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class PanelLanguage : MonoBehaviour
    {
        public const string RtlClass = "rtl";

        [SerializeField, Tooltip("Rtl.uss")] StyleSheet rightToLeft;

        public void Configure(StyleSheet sheet) => rightToLeft = sheet;

        void OnEnable()
        {
            Loc.Changed += Redraw;
            Redraw();
        }

        void OnDisable() => Loc.Changed -= Redraw;

        void Redraw() => Apply(GetComponent<UIDocument>().rootVisualElement?.panel?.visualTree, rightToLeft);

        internal static void Apply(VisualElement tree, StyleSheet sheet)
        {
            if (tree == null) return;
            bool rtl = Loc.RightToLeft;
            if (sheet && rtl != tree.styleSheets.Contains(sheet))
            {
                if (rtl) tree.styleSheets.Add(sheet);
                else tree.styleSheets.Remove(sheet);
            }
            tree.EnableInClassList(RtlClass, rtl);
            tree.languageDirection = rtl ? LanguageDirection.RTL : LanguageDirection.LTR;
        }
    }
}
