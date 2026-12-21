using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;
using FlyZone.EditorTools;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.Hangar.Parts;
using FlyZone.Hangar.Stands;
using FlyZone.UI;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.Tests.EditMode
{
    // Issue #176: seated overview camera at the workbench and crisp, readable cabinet labels and signs.
    public sealed class GarageViewTests
    {
        readonly List<Object> created = new List<Object>();
        AssemblyBench bench;
        PartDefinition[] parts;
        PartStand[] stands;
        Bounds[] places;
        PartsWall wall;

        [SetUp]
        public void SetUp()
        {
            Loc.Set(Language.English);
            bench = BenchFixture.Create(created);
            parts = created.OfType<PartDefinition>().ToArray();
            (stands, places) = GarageBuilder.Shelves(parts, bench, null);
            wall = stands[0].GetComponentInParent<PartsWall>();
            created.Add(wall.gameObject);
        }

        [TearDown]
        public void TearDown()
        {
            Loc.Set(Language.English);
            foreach (var o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        [Test]
        public void OverviewCameraSitsAtWorkbenchEyeHeightWithNaturalFov()
        {
            var eye = HangarSceneBuilder.OverviewAt;
            float behindBenchEdge = GarageBuilder.BenchFrontZ - eye.z;

            Assert.That(eye.y, Is.InRange(1.05f, 1.25f), "eye height of a person sitting on a chair (~1.15 m)");
            Assert.That(behindBenchEdge, Is.InRange(.50f, .75f), "distance behind the bench's front edge (~0.6 m)");
            Assert.That(HangarSceneBuilder.OverviewAngle, Is.InRange(50f, 60f), "natural field of view (50-60 degrees)");
            Assert.Less(Mathf.Abs(eye.x), GarageBuilder.RoomSize.x * .5f - .2f, "inside the room horizontally");
            Assert.Greater(eye.z, GarageBuilder.WallZ - GarageBuilder.RoomSize.z + .2f, "inside the room depth");
        }

        [Test]
        public void OverviewCameraFramesTheBenchAndPartsCabinetWithoutObstruction()
        {
            var eye = HangarSceneBuilder.OverviewAt;
            var invTurn = Quaternion.Inverse(HangarSceneBuilder.OverviewTurn);
            float tanHalfV = Mathf.Tan(HangarSceneBuilder.OverviewAngle * Mathf.Deg2Rad * .5f);
            float tanHalfH = tanHalfV * GarageBuilder.Aspect;

            Vector2 Project(Vector3 world, string label)
            {
                var seen = invTurn * (world - eye);
                Assert.Greater(seen.z, .3f, label + " must sit in front of the overview camera");
                return new Vector2(seen.x / (seen.z * tanHalfH), seen.y / (seen.z * tanHalfV));
            }

            // Workbench surface (cutting mat front and drone centre) is visible in the seated view.
            const float top = HangarBenchBuilder.TableHeight;
            var droneNdc = Project(new Vector3(0, top, 0), "drone on bench");
            var matFrontNdc = Project(new Vector3(0, top, -.32f), "cutting mat front");
            Assert.That(droneNdc.x, Is.InRange(-.95f, .95f), "drone horizontally framed");
            Assert.That(droneNdc.y, Is.InRange(-.95f, .95f), "drone vertically framed");
            Assert.That(matFrontNdc.y, Is.GreaterThan(-1f), "workbench surface in front of the drone is visible");

            // Every shelf bay of the parts cabinet and hanging frames sits inside the viewport.
            for (int i = 0; i < places.Length; i++)
            {
                var p = places[i];
                string slot = parts[i].data.slot;
                foreach (var corner in new[]
                {
                    new Vector3(p.min.x, p.min.y, p.min.z),
                    new Vector3(p.max.x, p.min.y, p.min.z),
                    new Vector3(p.min.x, p.max.y, p.min.z),
                    new Vector3(p.max.x, p.max.y, p.min.z),
                })
                {
                    var ndc = Project(corner, slot);
                    Assert.That(ndc.x, Is.InRange(-1f, 1f), $"{slot} horizontal fit");
                    Assert.That(ndc.y, Is.InRange(-1f, 1f), $"{slot} vertical fit");
                }
            }

            // Sightline to the bottom cabinet label rail clears the workbench collider.
            var benchHit = bench.GetComponent<BoxCollider>().bounds;
            float lowestCabinetY = places.Where((_, i) => parts[i].data.slot != "frame").Min(p => p.min.y);
            var bottomRail = new Vector3(0, lowestCabinetY, GarageBuilder.ShelfFrontZ - .012f);
            float tAtBack = (benchHit.max.z - eye.z) / (bottomRail.z - eye.z);
            float rayYAtBenchBack = Mathf.Lerp(eye.y, bottomRail.y, tAtBack);
            Assert.Greater(rayYAtBenchBack, benchHit.max.y, "bench collider must not block clicks on the bottom shelf");
        }

        [Test]
        public void PartAndBenchViewsBlendCleanlyFromTheSeatedOverview()
        {
            var settings = ScriptableObject.CreateInstance<HangarCameraSettings>();
            created.Add(settings);
            Assert.Greater(settings.blend.Time, 0f, "camera blend must be smooth, not an instant cut");

            CinemachineCamera MakeView(string name, Vector3 at, Quaternion turn, float fov)
            {
                var go = new GameObject(name);
                created.Add(go);
                var cam = go.AddComponent<CinemachineCamera>();
                cam.transform.SetPositionAndRotation(at, turn);
                cam.Lens.FieldOfView = fov;
                cam.Priority = 0;
                return cam;
            }

            var overview = MakeView("Overview View", HangarSceneBuilder.OverviewAt, HangarSceneBuilder.OverviewTurn, HangarSceneBuilder.OverviewAngle);
            var benchView = MakeView("Bench View", HangarBenchBuilder.ViewAt, HangarBenchBuilder.ViewTurn, HangarBenchBuilder.ViewAngle);
            var views = places.Select((p, i) =>
            {
                var (at, turn, angle) = GarageBuilder.ViewOf(p);
                return MakeView(parts[i].data.slot + " View", at, turn, angle);
            }).ToArray();

            var rig = new GameObject("OverviewCameraRig");
            created.Add(rig);
            rig.SetActive(false);
            rig.AddComponent<Camera>();
            rig.AddComponent<StandSelection>();
            var brain = rig.AddComponent<CinemachineBrain>();
            var controller = rig.AddComponent<HangarCameraController>();
            controller.Configure(settings, overview, stands, views, benchView);
            rig.SetActive(true);

            // EditMode does not run OnEnable, which applies the blend and the priorities in the game.
            typeof(HangarCameraController).GetMethod("OnEnable", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(controller, null);
            Assert.AreEqual(settings.blend.Time, brain.DefaultBlend.Time, 1e-4f);
            Assert.AreEqual(10, overview.Priority.Value, "starts at the seated overview");
            Assert.AreEqual(0, benchView.Priority.Value);
            Assert.IsTrue(views.All(v => v.Priority.Value == 0));
            Assert.IsNull(controller.CurrentPart);
            Assert.IsFalse(controller.AtBench);

            int motorIndex = System.Array.FindIndex(parts, p => p.data.slot == "motor");
            controller.ShowPart("motor");
            Assert.AreEqual(0, overview.Priority.Value);
            Assert.AreEqual(10, views[motorIndex].Priority.Value, "blends to a single-part shelf view");
            Assert.AreEqual("motor", controller.CurrentPart.data.slot);

            controller.ShowBench();
            Assert.AreEqual(0, overview.Priority.Value);
            Assert.AreEqual(0, views[motorIndex].Priority.Value);
            Assert.AreEqual(10, benchView.Priority.Value, "blends to the bench view");
            Assert.IsTrue(controller.AtBench);
            Assert.IsNull(controller.CurrentPart);
        }

        [Test]
        public void EveryPartLabelFitsWithoutTruncationTinyTextOrPixelOverflow()
        {
            // Resolution and contrast checks.
            float pxPerMmX = GarageTextures.TagPixels.x / (GarageTextures.TagMm.x * GarageTextures.TagColumns);
            float pxPerMmY = GarageTextures.TagPixels.y / (GarageTextures.TagMm.y * GarageTextures.TagRows);
            Assert.GreaterOrEqual(pxPerMmX, 5.5f, "high horizontal label resolution");
            Assert.GreaterOrEqual(pxPerMmY, 5.5f, "high vertical label resolution");
            Assert.GreaterOrEqual(ContrastRatio(GarageTextures.TagPaperColor, GarageTextures.TagInkColor), 10f, "high paper-to-ink contrast");
            Assert.GreaterOrEqual(ContrastRatio(GarageTextures.TagBadgeColor, GarageTextures.TagInkColor), 7f, "high badge contrast");

            // Check both the in-game names (used in the built Hangar scene) and the real catalog names (used by BenchFixture).
            var gameCatalog = Catalog.Parse(File.ReadAllText(HangarBenchBuilder.CatalogSourcePath), gameNames: true);
            foreach (var part in gameCatalog.Parts)
            {
                Assert.IsTrue(GarageTextures.CanWriteClean(part.Name), $"in-game name '{part.Name}' can be drawn");
                var layout = GarageTextures.LayoutTag(part.Name);
                Assert.IsTrue(layout.Fits, $"in-game label '{part.Name}' overflows safe box ({layout.TextBoundsMm} vs {layout.SafeBoxMm})");
                Assert.GreaterOrEqual(layout.FontSizeMm, 6.4f, // bold strokes read better than a thin larger font
                    $"in-game label '{part.Name}' text must not shrink tiny");
                string combined = layout.Second.Length > 0 ? layout.First + " " + layout.Second : layout.First;
                string expected = string.Join(" ", GarageTextures.Writable(part.Name).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries));
                Assert.AreEqual(expected, combined, $"in-game label '{part.Name}' must not cut or drop words");
            }

            var tags = parts.SelectMany(p => p.data.choices.Select((c, i) => (i + 1, c.displayName))).ToArray();
            var canvas = GarageTextures.Tags(tags);
            var pixels = canvas.Pixels;
            int w = GarageTextures.TagPixels.x, h = GarageTextures.TagPixels.y;
            float sheetWMm = GarageTextures.TagMm.x * GarageTextures.TagColumns;
            float sheetHMm = GarageTextures.TagMm.y * GarageTextures.TagRows;

            Color PixelAt(Vector2 mm)
            {
                int px = Mathf.Clamp(Mathf.FloorToInt((mm.x + sheetWMm * .5f) * (w / sheetWMm)), 0, w - 1);
                int py = Mathf.Clamp(Mathf.FloorToInt((mm.y + sheetHMm * .5f) * (h / sheetHMm)), 0, h - 1);
                return pixels[py * w + px];
            }

            for (int i = 0; i < tags.Length; i++)
            {
                string name = tags[i].displayName;
                Assert.IsTrue(GarageTextures.CanWriteClean(name), $"every character of '{name}' can be drawn");

                var layout = GarageTextures.LayoutTag(name);
                Assert.IsTrue(layout.Fits, $"label '{name}' overflows safe box ({layout.TextBoundsMm} vs {layout.SafeBoxMm})");
                Assert.GreaterOrEqual(layout.FontSizeMm, 6.2f, // the long catalog names, drawn with bold strokes
                    $"label '{name}' text must not shrink tiny");

                // All words preserved without cutting.
                string combined = layout.Second.Length > 0 ? layout.First + " " + layout.Second : layout.First;
                string expected = string.Join(" ", GarageTextures.Writable(name).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries));
                Assert.AreEqual(expected, combined, $"label '{name}' must not cut or drop words");

                // Pixel-level check: dark ink exists in both badge and text area, and never leaks onto the paper margins.
                var cell = GarageTextures.Cell(i, GarageTextures.TagColumns, GarageTextures.TagRows, GarageTextures.TagMm);
                float badgeCenterX = -GarageTextures.TagMm.x * .5f + GarageTextures.TagBadgeWidthMm * .5f;
                Assert.IsTrue(HasDarkInk(PixelAt, cell + new Vector2(badgeCenterX - 8, -12), cell + new Vector2(badgeCenterX + 8, 12), 16, 16),
                    $"number badge for '{name}' must draw a visible numeral");
                Assert.IsTrue(HasDarkInk(PixelAt, cell + layout.SafeBoxMm.min, cell + layout.SafeBoxMm.max, 24, 16),
                    $"text region for '{name}' must contain visible lettering");

                // Guard strips just outside the safe box (inside the paper margin, clear of the divider and border).
                float rightGuardX = GarageTextures.TagMm.x * .5f - 2.2f;
                float leftGuardX = -GarageTextures.TagMm.x * .5f + GarageTextures.TagBadgeWidthMm + 1.6f;
                float topGuardY = GarageTextures.TagMm.y * .5f - 2.2f;
                float bottomGuardY = -GarageTextures.TagMm.y * .5f + 2.2f;
                for (int s = 0; s <= 40; s++)
                {
                    float ty = Mathf.Lerp(bottomGuardY, topGuardY, s / 40f);
                    Assert.Greater(Luminance(PixelAt(cell + new Vector2(rightGuardX, ty))), .75f, $"label '{name}' ink overflowed right margin");
                    Assert.Greater(Luminance(PixelAt(cell + new Vector2(leftGuardX, ty))), .75f, $"label '{name}' ink bled into badge divider");
                    float tx = Mathf.Lerp(leftGuardX, rightGuardX, s / 40f);
                    Assert.Greater(Luminance(PixelAt(cell + new Vector2(tx, topGuardY))), .75f, $"label '{name}' ink overflowed top margin");
                    Assert.Greater(Luminance(PixelAt(cell + new Vector2(tx, bottomGuardY))), .75f, $"label '{name}' ink overflowed bottom margin");
                }
            }
        }

        [Test]
        public void EverySlotSignFitsInAllThreeLanguagesWithoutOverflow()
        {
            float pxPerMmX = GarageTextures.SignPixels.x / (GarageTextures.SignMm.x * GarageTextures.SignColumns);
            float pxPerMmY = GarageTextures.SignPixels.y / (GarageTextures.SignMm.y * GarageTextures.SignRows);
            Assert.GreaterOrEqual(pxPerMmX, 4.5f, "high horizontal sign resolution");
            Assert.GreaterOrEqual(pxPerMmY, 4.5f, "high vertical sign resolution");
            Assert.GreaterOrEqual(ContrastRatio(GarageTextures.SignTextColor, GarageTextures.SignBackgroundColor), 10f, "high sign contrast");

            var slots = parts.Select(p => p.data.slot).ToArray();
            int w = GarageTextures.SignPixels.x, h = GarageTextures.SignPixels.y;
            float sheetWMm = GarageTextures.SignMm.x * GarageTextures.SignColumns;
            float sheetHMm = GarageTextures.SignMm.y * GarageTextures.SignRows;

            foreach (var language in new[] { Language.English, Language.Turkish })
            {
                Loc.Set(language);
                var canvas = GarageTextures.Signs(slots);
                var pixels = canvas.Pixels;

                Color PixelAt(Vector2 mm)
                {
                    int px = Mathf.Clamp(Mathf.FloorToInt((mm.x + sheetWMm * .5f) * (w / sheetWMm)), 0, w - 1);
                    int py = Mathf.Clamp(Mathf.FloorToInt((mm.y + sheetHMm * .5f) * (h / sheetHMm)), 0, h - 1);
                    return pixels[py * w + px];
                }

                for (int i = 0; i < slots.Length; i++)
                {
                    string text = GarageTextures.SignText(slots[i]);
                    Assert.IsNotEmpty(text, $"{language} sign for {slots[i]}");
                    Assert.IsTrue(GarageTextures.CanWriteClean(text), $"{language} sign '{text}' has unsupported character");
                    var layout = GarageTextures.LayoutSign(text);
                    Assert.IsTrue(layout.Fits, $"{language} sign '{text}' overflows ({layout.TextBoundsMm} vs {layout.SafeBoxMm})");
                    Assert.GreaterOrEqual(layout.FontSizeMm, 15f, $"{language} sign '{text}' text is too small");

                    var cell = GarageTextures.Cell(i, GarageTextures.SignColumns, GarageTextures.SignRows, GarageTextures.SignMm);
                    Assert.IsTrue(HasBrightText(PixelAt, cell + layout.SafeBoxMm.min, cell + layout.SafeBoxMm.max, 36, 16),
                        $"{language} sign '{text}' must draw bright lettering");

                    // Guard ring between the text safe box and the inner edge of the amber border (white text has high blue).
                    float gx = GarageTextures.SignMm.x * .5f - 8.5f;
                    float gy = GarageTextures.SignMm.y * .5f - 4.8f;
                    for (int s = 0; s <= 40; s++)
                    {
                        float ty = Mathf.Lerp(-gy, gy, s / 40f);
                        Assert.Less(PixelAt(cell + new Vector2(-gx, ty)).b, .45f, $"{language} sign '{text}' overflowed left");
                        Assert.Less(PixelAt(cell + new Vector2(gx, ty)).b, .45f, $"{language} sign '{text}' overflowed right");
                        float tx = Mathf.Lerp(-gx, gx, s / 40f);
                        Assert.Less(PixelAt(cell + new Vector2(tx, gy)).b, .45f, $"{language} sign '{text}' overflowed top");
                        Assert.Less(PixelAt(cell + new Vector2(tx, -gy)).b, .45f, $"{language} sign '{text}' overflowed bottom");
                    }
                }
            }

            // Arabic signs are rendered into a RenderTexture 2048 wide, 109 pixels a row (3 columns), via UI Toolkit + NotoSansArabic.
            Loc.Set(Language.Arabic);
            var root = new VisualElement();
            GarageSigns.Draw(root, slots, GarageTextures.SignColumns, GarageTextures.SignRows);
            var labels = root.Query<Label>().ToList();
            Assert.AreEqual(slots.Length, labels.Count);
            for (int i = 0; i < slots.Length; i++)
            {
                string expected = GarageSigns.Text(slots[i]);
                Assert.IsNotEmpty(expected, $"Arabic sign for {slots[i]}");
                Assert.AreEqual(expected, labels[i].text);
                Assert.AreEqual(LanguageDirection.RTL, labels[i].languageDirection);
                Assert.AreEqual(TextGeneratorType.Advanced, labels[i].style.unityTextGenerator.value);
                Assert.LessOrEqual(expected.Length, 24, $"Arabic sign '{expected}' must stay concise enough for one cell");
            }
            CollectionAssert.IsEmpty(Loc.Missing);

            // Physical sign plaque matches the Arabic RenderTexture cell aspect ratio so Arabic lettering is not stretched.
            float plaqueAspect = GarageTextures.SignMm.x / GarageTextures.SignMm.y;
            float arabicCellAspect = (2048f / GarageTextures.SignColumns) / 109f;
            Assert.That(plaqueAspect, Is.EqualTo(arabicCellAspect).Within(arabicCellAspect * .02f),
                "SignMm must preserve the Arabic sign sheet's cell aspect ratio");
        }

        [Test]
        public void CabinetLabelsAndSignsDoNotOverlapAndUseHighResolutionTextures()
        {
            // The shelf tags hang on each part's holder; a part's own model has labels too.
            var labels = wall.GetComponentsInChildren<ShelfPart>().Select(p => p.transform.Find("Label")?.GetComponent<Renderer>()).Where(r => r).ToArray();
            Assert.AreEqual(parts.Sum(p => p.data.choices.Length), labels.Length);

            for (int i = 0; i < labels.Length; i++)
            {
                for (int j = i + 1; j < labels.Length; j++)
                    Assert.IsFalse(labels[i].bounds.Intersects(labels[j].bounds),
                        $"label {labels[i].transform.parent.name} overlaps {labels[j].transform.parent.name}");

                bool onCabinet = labels[i].GetComponentInParent<PartStand>().Definition.data.slot != "frame";
                if (onCabinet)
                {
                    Assert.GreaterOrEqual(labels[i].bounds.min.x, GarageBuilder.ShelfLeft - .001f, labels[i].transform.parent.name);
                    Assert.LessOrEqual(labels[i].bounds.max.x, GarageBuilder.ShelfLeft + GarageBuilder.ShelfWidth + .001f, labels[i].transform.parent.name);
                }
            }

            // Every slot sign fits horizontally inside its own bay.
            for (int i = 0; i < stands.Length; i++)
            {
                var sign = stands[i].GetComponentsInChildren<Renderer>().Single(r => r.name == "Sign");
                Assert.GreaterOrEqual(sign.bounds.min.x, places[i].min.x - .001f, parts[i].data.slot);
                Assert.LessOrEqual(sign.bounds.max.x, places[i].max.x + .001f, parts[i].data.slot);
            }

            var labelTex = labels[0].sharedMaterial.GetTexture("_BaseMap");
            Assert.IsNotNull(labelTex);
            Assert.GreaterOrEqual(labelTex.width, 2048, "label texture keeps high width without 2048 downscale");
            Assert.GreaterOrEqual(labelTex.height, 2048, "label texture keeps high height");

            var signTex = stands[0].GetComponentsInChildren<Renderer>().Single(r => r.name == "Sign").sharedMaterial.GetTexture("_BaseMap");
            Assert.IsNotNull(signTex);
            Assert.GreaterOrEqual(signTex.width, 4096, "sign texture keeps full 4096 width");
        }

        static bool HasDarkInk(System.Func<Vector2, Color> sample, Vector2 min, Vector2 max, int nx, int ny)
        {
            for (int iy = 0; iy <= ny; iy++)
            for (int ix = 0; ix <= nx; ix++)
                if (Luminance(sample(new Vector2(Mathf.Lerp(min.x, max.x, ix / (float)nx), Mathf.Lerp(min.y, max.y, iy / (float)ny)))) < .35f)
                    return true;
            return false;
        }

        static bool HasBrightText(System.Func<Vector2, Color> sample, Vector2 min, Vector2 max, int nx, int ny)
        {
            for (int iy = 0; iy <= ny; iy++)
            for (int ix = 0; ix <= nx; ix++)
            {
                var c = sample(new Vector2(Mathf.Lerp(min.x, max.x, ix / (float)nx), Mathf.Lerp(min.y, max.y, iy / (float)ny)));
                if (c.r > .8f && c.g > .8f && c.b > .8f) return true;
            }
            return false;
        }

        static float Luminance(Color c) => .2126f * Linear(c.r) + .7152f * Linear(c.g) + .0722f * Linear(c.b);
        static float Linear(float v) => v <= .04045f ? v / 12.92f : Mathf.Pow((v + .055f) / 1.055f, 2.4f);

        static float ContrastRatio(Color a, Color b)
        {
            float la = Luminance(a), lb = Luminance(b);
            return (Mathf.Max(la, lb) + .05f) / (Mathf.Min(la, lb) + .05f);
        }
    }
}
