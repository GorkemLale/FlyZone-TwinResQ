using System;
using System.Collections.Generic;
using System.Linq;
using FlyZone.UI;
using FlyZone.Core.Text;
using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>The garage's surfaces, signs and labels, painted in code: no imported images.</summary>
    internal static class GarageTextures
    {
        /// <summary>Sanded planks, the grain along x: one square metre, five planks wide.</summary>
        internal static SurfaceMap Planks(int size) => SurfaceTextures.Paint(size, (u, v) =>
        {
            const int planks = 5;
            int plank = Mathf.Min(planks - 1, (int)(v * planks));
            float across = v * planks - plank;
            // Each plank has its own tone and its own stretch of grain; the lines wander a little along the plank.
            float tone = Noise(plank, 0, planks, 1, 71);
            float wander = SurfaceTextures.Fbm(u, plank / (float)planks, 5, 2, 72 + plank) * .06f;
            float grain = Noise(u * 6 + plank * 2, (v + wander) * 130, 6, 130, 73);
            float fine = Noise(u * 24, v * 420, 24, 420, 74);
            float ring = Mathf.Abs(Mathf.Sin((across + wander * 6 + .22f * Noise(u * 3, plank, 3, planks, 75)) * 19));
            float shade = Mathf.Lerp(.74f, 1, tone) * Mathf.Lerp(.84f, 1.04f, grain) * Mathf.Lerp(.92f, 1.03f, fine) * Mathf.Lerp(.9f, 1, ring);
            float seam = Mathf.Min(across, 1 - across) * .2f; // metres
            float gap = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.0008f, .0028f, seam));
            shade *= 1 - .6f * gap;
            return (new Color(shade, shade * Mathf.Lerp(.9f, .96f, tone), shade * Mathf.Lerp(.74f, .86f, tone)), .7f + .12f * grain - .7f * gap);
        });

        /// <summary>Painted concrete blocks in running bond, 400 × 200 mm: a tile 0.8 m square.</summary>
        internal static SurfaceMap Blocks(int size) => SurfaceTextures.Paint(size, (u, v) =>
        {
            float row = v * 4;
            int r = (int)row;
            float x = Mathf.Repeat(u * 2 + (r % 2) * .5f, 1), y = row - r;
            float edge = Mathf.Min(Mathf.Min(x, 1 - x) * .4f, Mathf.Min(y, 1 - y) * .2f); // metres
            // Slight variation in the painted mortar edge, continuous across tiles.
            float wear = .002f * (SurfaceTextures.Fbm(u, v, 36, 3, 83) - .5f);
            float joint = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.002f, .008f, edge + wear));
            float grain = SurfaceTextures.Fbm(u, v, 60, 3, 81), stain = SurfaceTextures.Fbm(u, v, 3, 3, 82);
            float shade = Mathf.Lerp(.9f, 1, stain) * Mathf.Lerp(.93f, 1.02f, grain) * (1 - .11f * joint);
            return (new Color(shade, shade, shade), .75f + .16f * grain - .45f * joint);
        });

        /// <summary>Hardboard with a hole every 25 mm: a tile 0.1 m square.</summary>
        internal static SurfaceMap Pegboard(int size) => SurfaceTextures.Paint(size, (u, v) =>
        {
            float x = Mathf.Repeat(u * 4, 1) - .5f, y = Mathf.Repeat(v * 4, 1) - .5f;
            float r = Mathf.Sqrt(x * x + y * y) * 25; // millimetres
            float hole = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.2f, 2.9f, r));
            float shade = Mathf.Lerp(.95f, 1.02f, SurfaceTextures.Fbm(u, v, 16, 2, 91)) * (1 - .82f * hole);
            return (new Color(shade, shade, shade), 1 - hole);
        });

        static float Noise(float x, float y, int periodX, int periodY, int seed) => TileableNoise.Sample(x, y, periodX, periodY, seed);

        // ---- signs & shelf labels ----

        internal const int SignColumns = 3, SignRows = 5, TagColumns = 4, TagRows = 14;
        // SignMm keeps the 6.26:1 aspect of the Arabic RenderTexture (2048 wide, 109 pixels a row, 3 columns).
        internal static readonly Vector2 SignMm = new Vector2(280, 45), TagMm = new Vector2(110, 40);
        internal static readonly Vector2Int SignPixels = new Vector2Int(4096, 1098);
        internal static readonly Vector2Int TagPixels = new Vector2Int(2816, 3584);

        internal static readonly Color TagPaperColor = new Color(.98f, .975f, .95f);
        internal static readonly Color TagBadgeColor = new Color(.96f, .62f, .10f);
        internal static readonly Color TagInkColor = new Color(.06f, .08f, .11f);
        internal static readonly Color TagBorderColor = new Color(.74f, .77f, .80f);
        internal static readonly Color TagDividerColor = new Color(.14f, .18f, .22f);
        internal static readonly Color SignBackgroundColor = new Color(.05f, .12f, .20f);
        internal static readonly Color SignFrameColor = new Color(.96f, .65f, .14f);
        internal static readonly Color SignTextColor = new Color(.98f, .99f, 1f);

        // Tag layout metrics in cell-local millimetres (origin at cell centre).
        internal const float TagBadgeWidthMm = 26f;
        const float TagTextPadLeftMm = 4f, TagTextPadRightMm = 4f, TagTextPadYmm = 3.5f;
        const float TagSingleLineSizeMm = 11.2f, TagTwoLineSizeMm = 10.2f;
        const float TagTextWeight = .18f, TagBadgeWeight = .21f, TagBadgeFontSizeMm = 20f;
        const float SignMaxFontSizeMm = 18.5f, SignTextWeight = .18f;
        const float SignPadXmm = 13f, SignPadYmm = 5.5f;

        internal static Rect TagSafeBoxMm => Rect.MinMaxRect(
            -TagMm.x / 2f + TagBadgeWidthMm + TagTextPadLeftMm,
            -TagMm.y / 2f + TagTextPadYmm,
            TagMm.x / 2f - TagTextPadRightMm,
            TagMm.y / 2f - TagTextPadYmm);

        internal static Rect SignSafeBoxMm => Rect.MinMaxRect(
            -SignMm.x / 2f + SignPadXmm,
            -SignMm.y / 2f + SignPadYmm,
            SignMm.x / 2f - SignPadXmm,
            SignMm.y / 2f - SignPadYmm);

        internal readonly struct TagLayout
        {
            public readonly string First, Second;
            public readonly float FontSizeMm;
            public readonly float Baseline1Mm, Baseline2Mm;
            public readonly Rect TextBoundsMm;
            public readonly Rect SafeBoxMm;

            public TagLayout(string first, string second, float fontSizeMm, float baseline1Mm, float baseline2Mm, Rect textBoundsMm, Rect safeBoxMm)
            {
                First = first;
                Second = second;
                FontSizeMm = fontSizeMm;
                Baseline1Mm = baseline1Mm;
                Baseline2Mm = baseline2Mm;
                TextBoundsMm = textBoundsMm;
                SafeBoxMm = safeBoxMm;
            }

            public bool Fits =>
                TextBoundsMm.xMin >= SafeBoxMm.xMin - 1e-3f &&
                TextBoundsMm.xMax <= SafeBoxMm.xMax + 1e-3f &&
                TextBoundsMm.yMin >= SafeBoxMm.yMin - 1e-3f &&
                TextBoundsMm.yMax <= SafeBoxMm.yMax + 1e-3f;
        }

        internal readonly struct SignLayout
        {
            public readonly string Text;
            public readonly float FontSizeMm;
            public readonly float BaselineMm;
            public readonly Rect TextBoundsMm;
            public readonly Rect SafeBoxMm;

            public SignLayout(string text, float fontSizeMm, float baselineMm, Rect textBoundsMm, Rect safeBoxMm)
            {
                Text = text;
                FontSizeMm = fontSizeMm;
                BaselineMm = baselineMm;
                TextBoundsMm = textBoundsMm;
                SafeBoxMm = safeBoxMm;
            }

            public bool Fits =>
                TextBoundsMm.xMin >= SafeBoxMm.xMin - 1e-3f &&
                TextBoundsMm.xMax <= SafeBoxMm.xMax + 1e-3f &&
                TextBoundsMm.yMin >= SafeBoxMm.yMin - 1e-3f &&
                TextBoundsMm.yMax <= SafeBoxMm.yMax + 1e-3f;
        }

        internal static Vector2 Cell(int i, int columns, int rows, Vector2 size) =>
            new Vector2((i % columns - (columns - 1) / 2f) * size.x, ((rows - 1) / 2f - i / columns) * size.y);

        /// <summary>Where cell i of a sheet lies in its texture.</summary>
        internal static Rect Uv(int i, int columns, int rows) =>
            new Rect(i % columns / (float)columns, (rows - 1 - i / columns) / (float)rows, 1f / columns, 1f / rows);

        /// <summary>What a shelf's sign says, in the language that is set.</summary>
        internal static string SignText(string slot) => GarageSigns.Text(slot);

        /// <summary>Computes the exact non-squashed layout of a part's shelf label.</summary>
        internal static TagLayout LayoutTag(string name)
        {
            string clean = CleanWords(Writable(name));
            var safe = TagSafeBoxMm;
            float maxWidth = safe.width;

            // Keep short names on one crisp line; otherwise split into two width-balanced lines.
            string first, second;
            float singleUnitW = ShelfFont.MeasureWidth(clean, TagTextWeight);
            if (singleUnitW * TagSingleLineSizeMm <= maxWidth || !clean.Contains(' '))
            {
                first = clean;
                second = "";
            }
            else
            {
                (first, second) = Split(clean);
            }

            bool twoLines = second.Length > 0;
            float maxLineUnitW = twoLines
                ? Mathf.Max(ShelfFont.MeasureWidth(first, TagTextWeight), ShelfFont.MeasureWidth(second, TagTextWeight))
                : singleUnitW;
            float targetSize = twoLines ? TagTwoLineSizeMm : TagSingleLineSizeMm;
            float size = maxLineUnitW > 1e-4f ? Mathf.Min(targetSize, maxWidth / maxLineUnitW) : targetSize;

            // Clamp vertically if descenders/ascenders would exceed the safe box.
            float yMin1, yMax1, yMin2 = 0, yMax2 = 0;
            ShelfFont.MeasureVertical(first, TagTextWeight, out yMin1, out yMax1);
            if (twoLines) ShelfFont.MeasureVertical(second, TagTextWeight, out yMin2, out yMax2);

            float baseline1, baseline2 = 0;
            if (!twoLines)
            {
                float span = yMax1 - yMin1;
                if (span * size > safe.height) size = safe.height / span;
                baseline1 = safe.center.y - (yMin1 + yMax1) * .5f * size;
            }
            else
            {
                const float linePitch = 1.48f;
                float totalSpan = (linePitch + yMax1 - yMin2);
                if (totalSpan * size > safe.height) size = safe.height / totalSpan;
                // Place both lines centred around the safe box middle using their actual vertical ink extents.
                float midOffset = (yMax1 + yMin2) * .5f;
                baseline1 = safe.center.y + (linePitch * .5f - midOffset) * size;
                baseline2 = safe.center.y + (-linePitch * .5f - midOffset) * size;
            }

            float left = safe.xMin;
            float right = left + maxLineUnitW * size;
            float top = baseline1 + yMax1 * size;
            float bottom = twoLines ? baseline2 + yMin2 * size : baseline1 + yMin1 * size;
            var bounds = Rect.MinMaxRect(left, bottom, right, top);
            return new TagLayout(first, second, size, baseline1, baseline2, bounds, safe);
        }

        /// <summary>Computes the exact non-squashed layout of a shelf slot sign (English or Turkish).</summary>
        internal static SignLayout LayoutSign(string text)
        {
            string clean = CleanWords(Writable(text));
            var safe = SignSafeBoxMm;
            float unitW = ShelfFont.MeasureWidth(clean, SignTextWeight);
            float size = unitW > 1e-4f ? Mathf.Min(SignMaxFontSizeMm, safe.width / unitW) : SignMaxFontSizeMm;
            ShelfFont.MeasureVertical(clean, SignTextWeight, out float yMin, out float yMax);
            float span = yMax - yMin;
            if (span * size > safe.height) size = safe.height / span;
            // Centre on the cap height (0.5) when diacritics still fit inside safe, otherwise centre on ink bounds.
            float baseline = safe.center.y - .5f * size;
            if (baseline + yMax * size > safe.yMax || baseline + yMin * size < safe.yMin)
                baseline = safe.center.y - (yMin + yMax) * .5f * size;

            float halfW = unitW * size * .5f;
            var bounds = Rect.MinMaxRect(safe.center.x - halfW, baseline + yMin * size, safe.center.x + halfW, baseline + yMax * size);
            return new SignLayout(clean, size, baseline, bounds, safe);
        }

        /// <summary>The shelves' signs on one sheet, in the language that is set: crisp white on dark blue enamel.</summary>
        internal static PartCanvas Signs(string[] slots)
        {
            float wMm = SignMm.x * SignColumns, hMm = SignMm.y * SignRows;
            var sheet = new PartCanvas(wMm, hMm, SignPixels.x, SignPixels.y, SignBackgroundColor);
            var painter = new SheetPainter(sheet, wMm, hMm, SignPixels.x, SignPixels.y);
            for (int i = 0; i < slots.Length; i++)
            {
                var at = Cell(i, SignColumns, SignRows, SignMm);
                sheet.Frame(at, SignMm - Vector2.one * 7, 1.3f, SignFrameColor, 4);
                var layout = LayoutSign(SignText(slots[i]));
                painter.DrawCentered(layout.Text, at.x, at.y + layout.BaselineMm, layout.FontSizeMm, SignTextWeight, SignTextColor);
            }
            return sheet;
        }

        /// <summary>The parts' labels on one sheet: high-contrast number badge and crisp printed name on 1 or 2 lines.</summary>
        internal static PartCanvas Tags((int number, string name)[] tags)
        {
            float wMm = TagMm.x * TagColumns, hMm = TagMm.y * TagRows;
            var sheet = new PartCanvas(wMm, hMm, TagPixels.x, TagPixels.y, TagPaperColor);
            var painter = new SheetPainter(sheet, wMm, hMm, TagPixels.x, TagPixels.y);
            float badgeCenterX = -TagMm.x / 2f + TagBadgeWidthMm / 2f;
            float dividerX = -TagMm.x / 2f + TagBadgeWidthMm;
            for (int i = 0; i < tags.Length; i++)
            {
                var at = Cell(i, TagColumns, TagRows, TagMm);
                // Crisp printed sticker frame, amber shortcut badge on the left, dark vertical rule.
                sheet.Frame(at, TagMm - Vector2.one * 1.4f, .8f, TagBorderColor);
                sheet.Rect(at + new Vector2(badgeCenterX, 0), new Vector2(TagBadgeWidthMm, TagMm.y), TagBadgeColor);
                sheet.Rect(at + new Vector2(dividerX, 0), new Vector2(1.0f, TagMm.y), TagDividerColor);
                string num = tags[i].number.ToString();
                painter.DrawCentered(num, at.x + badgeCenterX, at.y - TagBadgeFontSizeMm * .5f, TagBadgeFontSizeMm, TagBadgeWeight, TagInkColor);

                var layout = LayoutTag(tags[i].name);
                painter.DrawLeft(layout.First, at.x + layout.SafeBoxMm.xMin, at.y + layout.Baseline1Mm, layout.FontSizeMm, TagTextWeight, TagInkColor);
                if (layout.Second.Length > 0)
                    painter.DrawLeft(layout.Second, at.x + layout.SafeBoxMm.xMin, at.y + layout.Baseline2Mm, layout.FontSizeMm, TagTextWeight, TagInkColor);
            }
            return sheet;
        }

        internal static bool CanWriteClean(string text) => text.All(c => c == ' ' || ShelfFont.Has(c));

        internal static string Writable(string text) => new string(text.Select(c => ShelfFont.Has(c) || c == ' ' ? c : ' ').ToArray());

        static string CleanWords(string text) => string.Join(" ", text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));

        /// <summary>Two lines of about the same rendered width.</summary>
        internal static (string first, string second) Split(string name)
        {
            var words = name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string First(int n) => string.Join(" ", words.Take(n));
            string Rest(int n) => string.Join(" ", words.Skip(n));
            if (words.Length < 2) return (First(1), "");
            int best = Enumerable.Range(1, words.Length - 1)
                .OrderBy(n => Mathf.Max(ShelfFont.MeasureWidth(First(n), TagTextWeight), ShelfFont.MeasureWidth(Rest(n), TagTextWeight)))
                .First();
            return (First(best), Rest(best));
        }

        /// <summary>A workshop poster: the drone from above and which way each propeller turns, as the pre-flight check shows it.</summary>
        internal static PartCanvas Poster()
        {
            var blue = new Color(.07f, .22f, .4f);
            var line = new Color(.85f, .93f, 1);
            var accent = new Color(1, .68f, .2f);
            var c = new PartCanvas(420, 594, 840, 1188, blue);
            for (int x = -200; x <= 200; x += 20) c.Line(new Vector2(x, -290), new Vector2(x, 290), .4f, new Color(.2f, .38f, .58f));
            for (int y = -280; y <= 280; y += 20) c.Line(new Vector2(-205, y), new Vector2(205, y), .4f, new Color(.2f, .38f, .58f));
            c.Frame(Vector2.zero, new Vector2(396, 570), 2, line);
            c.Text("FLYZONE", new Vector2(0, 245), 34, line, .16f);
            c.Text("ZD550", new Vector2(0, 205), 15, accent);
            for (int i = 0; i < 4; i++)
            {
                var dir = new Vector2(i % 3 == 0 ? 1 : -1, i < 2 ? 1 : -1);
                var motor = dir * 95 + Vector2.up * 10;
                c.Line(Vector2.up * 10, motor, 7, line);
                c.Ring(motor, 112, 1.6f, line);
                c.Dot(motor, 24, line);
                c.Dot(motor, 15, blue);
                // Front left and rear right turn clockwise.
                bool clockwise = dir.x * dir.y < 0;
                for (int k = 0; k < 2; k++)
                {
                    float a = (k * 180 + 40) * Mathf.Deg2Rad, s = clockwise ? -1 : 1;
                    var tip = motor + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 56;
                    var along = new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * s;
                    var side = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    c.Polygon(accent, tip + along * 14, tip + side * 8 - along * 3, tip - side * 8 - along * 3);
                }
            }
            c.Rect(Vector2.up * 10, new Vector2(62, 84), line, 8);
            c.Polygon(accent, new Vector2(0, 40), new Vector2(13, 14), new Vector2(-13, 14));
            c.Line(new Vector2(-95, -165), new Vector2(95, -165), 1.4f, line);
            foreach (int s in new[] { -1, 1 }) c.Line(new Vector2(95 * s, -158), new Vector2(95 * s, -172), 1.4f, line);
            c.Text("550 MM", new Vector2(0, -182), 13, line);
            c.Text("3.0 KG   6S   14 X 4.8", new Vector2(0, -232), 13, line);
            return c;
        }

        // ---- clean geometric sans-serif SDF font for shelf labels and signs ----

        readonly struct SheetPainter
        {
            readonly Color[] pixels;
            readonly int width, height;
            readonly float widthMm, heightMm, scaleX, scaleY, pixelMm;

            public SheetPainter(PartCanvas canvas, float widthMm, float heightMm, int width, int height)
            {
                pixels = canvas.Pixels;
                this.width = width;
                this.height = height;
                this.widthMm = widthMm;
                this.heightMm = heightMm;
                scaleX = width / widthMm;
                scaleY = height / heightMm;
                pixelMm = (1f / scaleX + 1f / scaleY) * .5f;
            }

            public void DrawCentered(string text, float centerX, float baselineY, float sizeMm, float weight, Color color)
            {
                float w = ShelfFont.MeasureWidth(text, weight) * sizeMm;
                DrawLeft(text, centerX - w * .5f, baselineY, sizeMm, weight, color);
            }

            public void DrawLeft(string text, float leftX, float baselineY, float sizeMm, float weight, Color color)
            {
                if (string.IsNullOrEmpty(text)) return;
                float radius = sizeMm * weight * .5f;
                float cursor = leftX + radius; // left ink edge starts at leftX
                float gap = ShelfFont.Tracking * sizeMm;
                float space = ShelfFont.SpaceAdvance * sizeMm;
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    if (c == ' ')
                    {
                        cursor += space;
                        continue;
                    }
                    if (!ShelfFont.TryGet(c, out var g)) continue;
                    PaintGlyph(g, cursor, baselineY, sizeMm, radius, color);
                    cursor += g.Width * sizeMm + 2f * radius + gap;
                }
            }

            void PaintGlyph(ShelfFont.Glyph g, float originX, float baselineY, float sizeMm, float radius, Color color)
            {
                if (g.Segments.Length == 0 && g.Dots.Length == 0) return;
                float pad = radius * 1.15f + pixelMm * 1.5f;
                float minX = originX + g.Min.x * sizeMm - pad;
                float maxX = originX + g.Max.x * sizeMm + pad;
                float minY = baselineY + g.Min.y * sizeMm - pad;
                float maxY = baselineY + g.Max.y * sizeMm + pad;

                int x0 = Mathf.Max(0, Mathf.FloorToInt((minX + widthMm * .5f) * scaleX));
                int x1 = Mathf.Min(width - 1, Mathf.CeilToInt((maxX + widthMm * .5f) * scaleX));
                int y0 = Mathf.Max(0, Mathf.FloorToInt((minY + heightMm * .5f) * scaleY));
                int y1 = Mathf.Min(height - 1, Mathf.CeilToInt((maxY + heightMm * .5f) * scaleY));

                float invSize = 1f / sizeMm;
                float normRadius = radius * invSize;
                float normDotRadius = normRadius * 1.14f;
                float normPixel = pixelMm * invSize;

                for (int py = y0; py <= y1; py++)
                {
                    float wy = ((py + .5f) / scaleY - heightMm * .5f - baselineY) * invSize;
                    int row = py * width;
                    for (int px = x0; px <= x1; px++)
                    {
                        if (px <= 1 && py >= height - 2) continue;
                        float wx = ((px + .5f) / scaleX - widthMm * .5f - originX) * invSize;
                        float d = float.MaxValue;
                        for (int s = 0; s < g.Segments.Length; s++)
                        {
                            var seg = g.Segments[s];
                            float dx = seg.Bx - seg.Ax, dy = seg.By - seg.Ay;
                            float len2 = dx * dx + dy * dy;
                            float t = len2 < 1e-10f ? 0f : Mathf.Clamp01(((wx - seg.Ax) * dx + (wy - seg.Ay) * dy) / len2);
                            float qx = wx - (seg.Ax + dx * t), qy = wy - (seg.Ay + dy * t);
                            float dist = Mathf.Sqrt(qx * qx + qy * qy) - normRadius;
                            if (dist < d) d = dist;
                        }
                        for (int k = 0; k < g.Dots.Length; k++)
                        {
                            var dot = g.Dots[k];
                            float qx = wx - dot.x, qy = wy - dot.y;
                            float dist = Mathf.Sqrt(qx * qx + qy * qy) - normDotRadius;
                            if (dist < d) d = dist;
                        }
                        float cover = Mathf.Clamp01(.5f - d / normPixel) * color.a;
                        if (cover <= 0f) continue;
                        int idx = row + px;
                        pixels[idx] = Color.Lerp(pixels[idx], color, cover);
                        pixels[idx].a = 1f;
                    }
                }
            }
        }

        // Proportional DIN-inspired geometric sans-serif: smooth curves, mixed case, digits and Turkish diacritics.
        // Co-ordinates are normalised to cap height = 1 (baseline = 0, x-height = 0.72, descender = -0.24).
        static class ShelfFont
        {
            public const float Tracking = .12f;
            public const float SpaceAdvance = .28f;

            public readonly struct Seg
            {
                public readonly float Ax, Ay, Bx, By;
                public Seg(float ax, float ay, float bx, float by) => (Ax, Ay, Bx, By) = (ax, ay, bx, by);
            }

            public sealed class Glyph
            {
                public readonly float Width;
                public readonly Seg[] Segments;
                public readonly Vector2[] Dots;
                public readonly Vector2 Min, Max;

                public Glyph(float width, Seg[] segments, Vector2[] dots)
                {
                    Width = width;
                    Segments = segments;
                    Dots = dots;
                    Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
                    Vector2 max = new Vector2(float.MinValue, float.MinValue);
                    foreach (var s in segments)
                    {
                        min = Vector2.Min(min, Vector2.Min(new Vector2(s.Ax, s.Ay), new Vector2(s.Bx, s.By)));
                        max = Vector2.Max(max, Vector2.Max(new Vector2(s.Ax, s.Ay), new Vector2(s.Bx, s.By)));
                    }
                    foreach (var d in dots)
                    {
                        min = Vector2.Min(min, d);
                        max = Vector2.Max(max, d);
                    }
                    if (segments.Length == 0 && dots.Length == 0) min = max = Vector2.zero;
                    Min = min;
                    Max = max;
                }
            }

            static readonly Dictionary<char, Glyph> Glyphs = BuildGlyphs();

            public static bool Has(char c) => Glyphs.ContainsKey(c);
            public static bool TryGet(char c, out Glyph g) => Glyphs.TryGetValue(c, out g);

            /// <summary>Total inked width in multiples of cap height (from left ink edge to right ink edge).</summary>
            public static float MeasureWidth(string text, float weight)
            {
                if (string.IsNullOrEmpty(text)) return 0f;
                float cursor = 0f;
                float inkedRight = 0f;
                bool any = false;
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    if (c == ' ')
                    {
                        cursor += SpaceAdvance;
                        continue;
                    }
                    if (!Glyphs.TryGetValue(c, out var g)) continue;
                    float glyphEnd = cursor + g.Width + weight;
                    if (glyphEnd > inkedRight) inkedRight = glyphEnd;
                    cursor = glyphEnd + Tracking;
                    any = true;
                }
                return any ? inkedRight : 0f;
            }

            /// <summary>Exact vertical ink extents (yMin, yMax) in multiples of cap height.</summary>
            public static void MeasureVertical(string text, float weight, out float yMin, out float yMax)
            {
                float r = weight * .5f;
                float dotR = r * 1.14f;
                yMin = 0f - r;
                yMax = 1f + r;
                if (string.IsNullOrEmpty(text)) return;
                bool found = false;
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (char c in text)
                {
                    if (!Glyphs.TryGetValue(c, out var g)) continue;
                    foreach (var s in g.Segments)
                    {
                        lo = Mathf.Min(lo, Mathf.Min(s.Ay, s.By) - r);
                        hi = Mathf.Max(hi, Mathf.Max(s.Ay, s.By) + r);
                        found = true;
                    }
                    foreach (var d in g.Dots)
                    {
                        lo = Mathf.Min(lo, d.y - dotR);
                        hi = Mathf.Max(hi, d.y + dotR);
                        found = true;
                    }
                }
                if (found) (yMin, yMax) = (lo, hi);
            }

            sealed class Builder
            {
                readonly List<Seg> segs = new List<Seg>();
                readonly List<Vector2> dots = new List<Vector2>();

                public Builder L(float x0, float y0, float x1, float y1) { segs.Add(new Seg(x0, y0, x1, y1)); return this; }
                public Builder P(params float[] xy)
                {
                    for (int i = 0; i + 3 < xy.Length; i += 2) segs.Add(new Seg(xy[i], xy[i + 1], xy[i + 2], xy[i + 3]));
                    return this;
                }
                public Builder A(float cx, float cy, float rx, float ry, float a0, float a1, int steps = 14)
                {
                    float px = cx + Mathf.Cos(a0 * Mathf.Deg2Rad) * rx, py = cy + Mathf.Sin(a0 * Mathf.Deg2Rad) * ry;
                    for (int i = 1; i <= steps; i++)
                    {
                        float a = Mathf.Lerp(a0, a1, i / (float)steps) * Mathf.Deg2Rad;
                        float nx = cx + Mathf.Cos(a) * rx, ny = cy + Mathf.Sin(a) * ry;
                        segs.Add(new Seg(px, py, nx, ny));
                        (px, py) = (nx, ny);
                    }
                    return this;
                }
                public Builder D(float x, float y) { dots.Add(new Vector2(x, y)); return this; }
                public Builder Copy(Glyph g) { segs.AddRange(g.Segments); dots.AddRange(g.Dots); return this; }
                public Builder Cedilla(float cx) => L(cx, 0, cx, -.08f).A(cx - .02f, -.135f, .055f, .055f, 50, -145, 8);
                public Builder Breve(float cx, float cy) => A(cx, cy, .11f, .08f, 200, 340, 8);
                public Glyph End(float width) => new Glyph(width, segs.ToArray(), dots.ToArray());
            }

            static Builder B() => new Builder();

            static Dictionary<char, Glyph> BuildGlyphs()
            {
                var m = new Dictionary<char, Glyph>
                {
                    // Uppercase A-Z
                    ['A'] = B().P(0, 0, .22f, 1, .44f, 0).L(.075f, .34f, .365f, .34f).End(.44f),
                    ['B'] = B().P(0, 0, 0, 1, .22f, 1).A(.22f, .765f, .16f, .235f, 90, -90).L(0, .53f, .24f, .53f).A(.24f, .265f, .16f, .265f, 90, -90).L(0, 0, .24f, 0).End(.40f),
                    ['C'] = B().A(.22f, .50f, .22f, .50f, 42, 318, 18).End(.39f),
                    ['D'] = B().P(0, 0, 0, 1, .16f, 1).A(.16f, .50f, .26f, .50f, 90, -90, 16).L(.16f, 0, 0, 0).End(.42f),
                    ['E'] = B().P(.36f, 1, 0, 1, 0, 0, .36f, 0).L(0, .52f, .30f, .52f).End(.36f),
                    ['F'] = B().P(.34f, 1, 0, 1, 0, 0).L(0, .52f, .28f, .52f).End(.34f),
                    ['G'] = B().A(.22f, .50f, .22f, .50f, 42, 354, 20).L(.24f, .45f, .439f, .45f).End(.44f),
                    ['H'] = B().L(0, 0, 0, 1).L(.42f, 0, .42f, 1).L(0, .52f, .42f, .52f).End(.42f),
                    ['I'] = B().L(0, 1, .16f, 1).L(.08f, 0, .08f, 1).L(0, 0, .16f, 0).End(.16f),
                    ['J'] = B().L(.34f, 1, .34f, .22f).A(.17f, .22f, .17f, .22f, 0, -165).End(.34f),
                    ['K'] = B().L(0, 0, 0, 1).L(.38f, 1, 0, .44f).L(.12f, .62f, .40f, 0).End(.40f),
                    ['L'] = B().P(0, 1, 0, 0, .34f, 0).End(.34f),
                    ['M'] = B().P(0, 0, 0, 1, .29f, .24f, .58f, 1, .58f, 0).End(.58f),
                    ['N'] = B().P(0, 0, 0, 1, .44f, 0, .44f, 1).End(.44f),
                    ['O'] = B().A(.23f, .50f, .23f, .50f, 0, 360, 24).End(.46f),
                    ['P'] = B().P(0, 0, 0, 1, .22f, 1).A(.22f, .74f, .18f, .26f, 90, -90).L(.22f, .48f, 0, .48f).End(.40f),
                    ['Q'] = B().A(.23f, .50f, .23f, .50f, 0, 360, 24).L(.28f, .22f, .46f, -.05f).End(.46f),
                    ['R'] = B().P(0, 0, 0, 1, .22f, 1).A(.22f, .74f, .18f, .26f, 90, -90).L(.22f, .48f, 0, .48f).L(.23f, .48f, .41f, 0).End(.41f),
                    ['S'] = B().A(.20f, .755f, .19f, .245f, 28, 270, 16).A(.20f, .255f, .20f, .255f, 90, -152, 16).End(.40f),
                    ['T'] = B().L(0, 1, .42f, 1).L(.21f, 1, .21f, 0).End(.42f),
                    ['U'] = B().L(0, 1, 0, .24f).A(.21f, .24f, .21f, .24f, 180, 360).L(.42f, .24f, .42f, 1).End(.42f),
                    ['V'] = B().P(0, 1, .22f, 0, .44f, 1).End(.44f),
                    ['W'] = B().P(0, 1, .15f, 0, .31f, .72f, .47f, 0, .62f, 1).End(.62f),
                    ['X'] = B().L(0, 1, .42f, 0).L(.42f, 1, 0, 0).End(.42f),
                    ['Y'] = B().L(0, 1, .21f, .48f).L(.42f, 1, .21f, .48f).L(.21f, .48f, .21f, 0).End(.42f),
                    ['Z'] = B().P(0, 1, .40f, 1, 0, 0, .40f, 0).End(.40f),

                    // Digits 0-9
                    ['0'] = B().L(0, .24f, 0, .76f).A(.20f, .76f, .20f, .24f, 0, 180, 12).L(.40f, .76f, .40f, .24f).A(.20f, .24f, .20f, .24f, 180, 360, 12).End(.40f),
                    ['1'] = B().L(.02f, .80f, .16f, 1).L(.16f, 1, .16f, 0).L(.02f, 0, .28f, 0).End(.28f),
                    ['2'] = B().A(.20f, .76f, .20f, .24f, 165, -35, 16).L(.364f, .622f, 0, 0).L(0, 0, .40f, 0).End(.40f),
                    ['3'] = B().A(.19f, .76f, .19f, .24f, 155, -90, 14).L(.13f, .52f, .20f, .52f).A(.20f, .26f, .20f, .26f, 90, -155, 14).End(.40f),
                    ['4'] = B().L(.30f, 0, .30f, 1).P(.30f, 1, 0, .30f, .42f, .30f).End(.42f),
                    ['5'] = B().P(.37f, 1, .05f, 1, .03f, .56f, .20f, .56f).A(.20f, .28f, .20f, .28f, 90, -155, 14).End(.40f),
                    ['6'] = B().A(.22f, .50f, .22f, .50f, 55, 180, 12).L(0, .50f, 0, .30f).A(.20f, .30f, .20f, .30f, 0, 360, 20).End(.40f),
                    ['7'] = B().P(0, 1, .38f, 1, .12f, 0).End(.38f),
                    ['8'] = B().A(.20f, .76f, .18f, .24f, 0, 360, 18).A(.20f, .26f, .20f, .26f, 0, 360, 18).End(.40f),
                    ['9'] = B().A(.20f, .70f, .20f, .30f, 0, 360, 20).L(.40f, .70f, .40f, .50f).A(.18f, .50f, .22f, .50f, 0, -125, 12).End(.40f),

                    // Lowercase a-z
                    ['a'] = B().A(.17f, .56f, .17f, .16f, 155, 0, 12).L(.34f, .56f, .34f, 0).L(.34f, .38f, .16f, .38f).A(.16f, .19f, .16f, .19f, 90, 270, 12).L(.16f, 0, .34f, 0).End(.34f),
                    ['b'] = B().L(0, 1, 0, 0).A(.18f, .36f, .18f, .36f, 0, 360, 20).End(.36f),
                    ['c'] = B().A(.18f, .36f, .18f, .36f, 42, 318, 16).End(.32f),
                    ['d'] = B().L(.36f, 1, .36f, 0).A(.18f, .36f, .18f, .36f, 0, 360, 20).End(.36f),
                    ['e'] = B().L(0, .36f, .36f, .36f).A(.18f, .36f, .18f, .36f, 0, 322, 18).End(.36f),
                    ['f'] = B().A(.22f, .86f, .12f, .14f, 80, 180, 8).L(.10f, .86f, .10f, 0).L(0, .68f, .24f, .68f).End(.25f),
                    ['g'] = B().A(.18f, .36f, .18f, .36f, 0, 360, 20).L(.36f, .72f, .36f, -.06f).A(.18f, -.06f, .18f, .18f, 0, -155, 12).End(.36f),
                    ['h'] = B().L(0, 1, 0, 0).A(.18f, .50f, .18f, .22f, 180, 0, 12).L(.36f, .50f, .36f, 0).End(.36f),
                    ['i'] = B().L(.02f, .70f, .02f, 0).D(.02f, .94f).End(.04f),
                    ['j'] = B().L(.18f, .70f, .18f, -.08f).A(.06f, -.08f, .12f, .16f, 0, -115, 8).D(.18f, .94f).End(.20f),
                    ['k'] = B().L(0, 1, 0, 0).L(.32f, .72f, 0, .32f).L(.11f, .45f, .34f, 0).End(.34f),
                    ['l'] = B().L(.04f, 1, .04f, .10f).A(.14f, .10f, .10f, .10f, 180, 255, 6).End(.12f),
                    ['m'] = B().L(0, .72f, 0, 0).A(.145f, .52f, .145f, .20f, 180, 0, 10).L(.29f, .52f, .29f, 0).A(.435f, .52f, .145f, .20f, 180, 0, 10).L(.58f, .52f, .58f, 0).End(.58f),
                    ['n'] = B().L(0, .72f, 0, 0).A(.18f, .50f, .18f, .22f, 180, 0, 12).L(.36f, .50f, .36f, 0).End(.36f),
                    ['o'] = B().A(.18f, .36f, .18f, .36f, 0, 360, 20).End(.36f),
                    ['p'] = B().L(0, .72f, 0, -.24f).A(.18f, .36f, .18f, .36f, 0, 360, 20).End(.36f),
                    ['q'] = B().L(.36f, .72f, .36f, -.24f).A(.18f, .36f, .18f, .36f, 0, 360, 20).End(.36f),
                    ['r'] = B().L(0, .72f, 0, 0).A(.16f, .50f, .16f, .22f, 180, 68, 8).End(.22f),
                    ['s'] = B().A(.17f, .54f, .16f, .18f, 28, 270, 14).A(.17f, .18f, .17f, .18f, 90, -152, 14).End(.34f),
                    ['t'] = B().L(.10f, .92f, .10f, .14f).A(.22f, .14f, .12f, .14f, 180, 265, 8).L(0, .68f, .24f, .68f).End(.24f),
                    ['u'] = B().L(0, .72f, 0, .22f).A(.18f, .22f, .18f, .22f, 180, 360, 12).L(.36f, .72f, .36f, 0).End(.36f),
                    ['v'] = B().P(0, .72f, .18f, 0, .36f, .72f).End(.36f),
                    ['w'] = B().P(0, .72f, .135f, 0, .27f, .56f, .405f, 0, .54f, .72f).End(.54f),
                    ['x'] = B().L(0, .72f, .34f, 0).L(.34f, .72f, 0, 0).End(.34f),
                    ['y'] = B().L(0, .72f, .18f, .02f).L(.36f, .72f, .12f, -.24f).End(.36f),
                    ['z'] = B().P(0, .72f, .34f, .72f, 0, 0, .34f, 0).End(.34f),

                    // Punctuation
                    ['-'] = B().L(0, .38f, .24f, .38f).End(.24f),
                    ['.'] = B().D(.02f, .04f).End(.04f),
                    [','] = B().D(.06f, .04f).L(.06f, .04f, .02f, -.14f).End(.08f),
                    ['/'] = B().L(0, 0, .26f, 1).End(.26f),
                    ['\''] = B().L(.02f, 1, .02f, .78f).End(.04f),
                    ['+'] = B().L(0, .44f, .34f, .44f).L(.17f, .27f, .17f, .61f).End(.34f),
                    ['('] = B().A(.26f, .50f, .26f, .62f, 125, 235, 10).End(.16f),
                    [')'] = B().A(-.10f, .50f, .26f, .62f, -55, 55, 10).End(.16f),
                };

                // Turkish letters
                m['Ç'] = B().Copy(m['C']).Cedilla(.22f).End(m['C'].Width);
                m['Ğ'] = B().Copy(m['G']).Breve(.22f, 1.24f).End(m['G'].Width);
                m['İ'] = B().Copy(m['I']).D(.08f, 1.22f).End(m['I'].Width);
                m['Ö'] = B().Copy(m['O']).D(.14f, 1.20f).D(.32f, 1.20f).End(m['O'].Width);
                m['Ş'] = B().Copy(m['S']).Cedilla(.20f).End(m['S'].Width);
                m['Ü'] = B().Copy(m['U']).D(.12f, 1.20f).D(.30f, 1.20f).End(m['U'].Width);

                m['ç'] = B().Copy(m['c']).Cedilla(.18f).End(m['c'].Width);
                m['ğ'] = B().Copy(m['g']).Breve(.18f, .96f).End(m['g'].Width);
                m['ı'] = B().L(.02f, .70f, .02f, 0).End(.04f);
                m['ö'] = B().Copy(m['o']).D(.10f, .92f).D(.26f, .92f).End(m['o'].Width);
                m['ş'] = B().Copy(m['s']).Cedilla(.17f).End(m['s'].Width);
                m['ü'] = B().Copy(m['u']).D(.10f, .92f).D(.26f, .92f).End(m['u'].Width);

                return m;
            }
        }
    }
}
