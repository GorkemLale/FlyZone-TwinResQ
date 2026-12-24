using System.Linq;
using FlyZone.Core.Text;
using FlyZone.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.Tests.EditMode
{
    // Issue #145: what the panels need to show Arabic.
    public sealed class ArabicPanelTests
    {
        const string Ui = "Assets/_Project/Art/UI/";

        [TearDown]
        public void TearDown() => Loc.Set(Language.English);

        [Test]
        public void APanelTurnsForArabicAndBack()
        {
            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(Ui + "Rtl.uss");
            Assert.IsNotNull(sheet);
            var tree = new VisualElement();
            foreach (var language in new[] { Language.Arabic, Language.Arabic, Language.Turkish, Language.Arabic, Language.English })
            {
                Loc.Set(language);
                PanelLanguage.Apply(tree, sheet);
                bool arabic = language == Language.Arabic;
                Assert.AreEqual(arabic, tree.ClassListContains(PanelLanguage.RtlClass), language.ToString());
                Assert.AreEqual(arabic ? 1 : 0, tree.styleSheets.count, language.ToString());
                Assert.AreEqual(arabic ? LanguageDirection.RTL : LanguageDirection.LTR, tree.languageDirection);
            }
        }

        [TestCase("Assets/_Project/Settings/HangarPanel.asset")]
        [TestCase("Assets/_Project/Settings/GameplayPanel.asset")]
        [TestCase("Assets/_Project/Settings/GarageSignsPanel.asset")]
        public void EveryPanelHasTheArabicFontAndUnitysLanguageData(string path)
        {
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            Assert.IsNotNull(panel, path);
            Assert.IsNotNull(panel.textSettings, path);
            var font = panel.textSettings.fallbackFontAssets.Single();
            Assert.AreEqual("NotoSansArabic-Regular", font.name);
            Assert.AreEqual("NotoSansArabic-Bold", font.fontWeightTable[7].regularTypeface.name);
            Assert.IsNotNull(new SerializedObject(panel).FindProperty("m_ICUDataAsset").objectReferenceValue, "without it a player cannot join the letters");
        }

        [Test]
        public void TheSignSheetHasOneArabicSignPerShelfInOrder()
        {
            Loc.Set(Language.Arabic);
            var root = new VisualElement();
            GarageSigns.Draw(root, new[] { "motor", "esc", "battery" }, 3, 4);
            CollectionAssert.AreEqual(new[] { "motor", "esc", "battery" }.Select(GarageSigns.Text), root.Query<Label>().ToList().Select(l => l.text));
            CollectionAssert.IsEmpty(Loc.Missing);
        }

        // The buttons at the top of the screen were dead once the game had been in Arabic: the sheet lay over them.
        [Test]
        public void TheSignSheetTakesNoClicksFromTheScreen()
        {
            Loc.Set(Language.Arabic);
            var root = new VisualElement();
            GarageSigns.Draw(root, new[] { "motor", "esc", "battery" }, 3, 4);
            Assert.AreEqual(PickingMode.Ignore, root.pickingMode);
            CollectionAssert.IsEmpty(root.Query().Where(e => e.pickingMode != PickingMode.Ignore).ToList());
        }
    }
}
