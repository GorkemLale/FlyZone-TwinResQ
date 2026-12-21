using FlyZone.Missions;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.UI.Missions
{
    /// <summary>
    /// The picture beside each pre-flight step, drawn with Painter2D: the quad from above with each rotor's spin
    /// arrow, the battery with one block per cell, or the arm switch. Text labels are child elements.
    /// </summary>
    public sealed class PreflightDiagram : VisualElement
    {
        public static readonly Color ClockwiseColor = new Color32(0xf5, 0xa5, 0x24, 0xff);
        public static readonly Color AnticlockwiseColor = new Color32(0x4f, 0xb3, 0xff, 0xff);
        static readonly Color Frame = new Color32(0x8f, 0xa6, 0xb6, 0xff);
        static readonly Color Body = new Color32(0x28, 0x50, 0x6a, 0xff);
        static readonly Color Cell = new Color32(0x54, 0xe1, 0x8a, 0xff);
        static readonly Color Outline = new Color32(0xf2, 0xf8, 0xfc, 0xff);

        readonly Label front = new Label();
        readonly Label tag = new Label();
        PreflightStep step;
        int? cells;
        RotorSpin[] rotors = PreflightViewModel.Rotors;

        public PreflightDiagram()
        {
            AddToClassList("preflight-diagram");
            front.AddToClassList("diagram-front");
            tag.AddToClassList("diagram-tag");
            Add(front);
            Add(tag);
            generateVisualContent += Draw;
        }

        public void Show(PreflightStep shownStep, int? batteryCells, bool propsOut = false)
        {
            step = shownStep;
            rotors = PreflightViewModel.RotorsFor(propsOut);
            cells = batteryCells;
            front.text = PreflightViewModel.Front;
            front.style.display = step == PreflightStep.Propellers ? DisplayStyle.Flex : DisplayStyle.None;
            tag.text = step == PreflightStep.Battery ? PreflightViewModel.BatteryTag(cells) : "";
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            Rect box = contentRect;
            float size = Mathf.Min(box.width, box.height);
            if (size <= 1f) return;
            var centre = new Vector2(box.center.x, box.center.y);
            Painter2D painter = context.painter2D;
            switch (step)
            {
                case PreflightStep.Propellers: DrawQuad(painter, centre, size); break;
                case PreflightStep.Battery: DrawBattery(painter, centre, size); break;
                default: DrawPower(painter, centre, size); break;
            }
        }

        // Screen y grows downwards, so the front of the drone is up and a growing angle turns clockwise on screen.
        static Vector2 CornerOffset(RotorCorner corner)
        {
            switch (corner)
            {
                case RotorCorner.FrontRight: return new Vector2(1, -1);
                case RotorCorner.FrontLeft: return new Vector2(-1, -1);
                case RotorCorner.RearRight: return new Vector2(1, 1);
                default: return new Vector2(-1, 1);
            }
        }

        void DrawQuad(Painter2D painter, Vector2 centre, float size)
        {
            float reach = size * .3f, rotor = size * .17f;
            painter.lineCap = LineCap.Round;
            painter.lineWidth = size * .045f;
            painter.strokeColor = Frame;
            foreach (RotorSpin spin in rotors)
            {
                painter.BeginPath();
                painter.MoveTo(centre);
                painter.LineTo(centre + CornerOffset(spin.Corner) * reach);
                painter.Stroke();
            }

            // Body, with a nose triangle pointing to the front.
            float half = size * .09f;
            painter.fillColor = Body;
            painter.BeginPath();
            painter.MoveTo(centre + new Vector2(-half, -half));
            painter.LineTo(centre + new Vector2(half, -half));
            painter.LineTo(centre + new Vector2(half, half));
            painter.LineTo(centre + new Vector2(-half, half));
            painter.ClosePath();
            painter.Fill();
            painter.fillColor = Outline;
            painter.BeginPath();
            painter.MoveTo(centre + new Vector2(0, -half * .8f));
            painter.LineTo(centre + new Vector2(half * .55f, half * .1f));
            painter.LineTo(centre + new Vector2(-half * .55f, half * .1f));
            painter.ClosePath();
            painter.Fill();

            foreach (RotorSpin spin in rotors)
            {
                Vector2 hub = centre + CornerOffset(spin.Corner) * reach;
                Color colour = spin.Clockwise ? ClockwiseColor : AnticlockwiseColor;
                painter.fillColor = new Color(colour.r, colour.g, colour.b, .22f);
                painter.BeginPath();
                painter.Arc(hub, rotor, 0f, 360f);
                painter.Fill();
                painter.fillColor = colour;
                painter.BeginPath();
                painter.Arc(hub, size * .025f, 0f, 360f);
                painter.Fill();
                DrawSpinArrow(painter, hub, rotor * .72f, spin.Clockwise, colour, size * .03f);
            }
        }

        // A 270° arc with an arrowhead at its end, drawn as a polyline so the direction is explicit.
        static void DrawSpinArrow(Painter2D painter, Vector2 hub, float radius, bool clockwise, Color colour, float width)
        {
            const int Segments = 24;
            float start = -135f * Mathf.Deg2Rad, sweep = 270f * Mathf.Deg2Rad * (clockwise ? 1 : -1);
            painter.strokeColor = colour;
            painter.lineWidth = width;
            painter.BeginPath();
            for (int i = 0; i <= Segments; i++)
            {
                float a = start + sweep * i / Segments;
                Vector2 p = hub + radius * new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                if (i == 0) painter.MoveTo(p);
                else painter.LineTo(p);
            }
            painter.Stroke();

            float end = start + sweep;
            Vector2 tip = hub + radius * new Vector2(Mathf.Cos(end), Mathf.Sin(end));
            Vector2 along = new Vector2(-Mathf.Sin(end), Mathf.Cos(end)) * (clockwise ? 1 : -1);
            Vector2 across = new Vector2(-along.y, along.x);
            float head = width * 2.6f;
            painter.fillColor = colour;
            painter.BeginPath();
            painter.MoveTo(tip + along * head);
            painter.LineTo(tip + across * head * .8f);
            painter.LineTo(tip - across * head * .8f);
            painter.ClosePath();
            painter.Fill();
        }

        void DrawBattery(Painter2D painter, Vector2 centre, float size)
        {
            int count = cells > 0 ? Mathf.Clamp(cells.Value, 1, 12) : 4;
            float w = size * .78f, h = size * .34f, gap = size * .018f;
            var corner = new Vector2(centre.x - w / 2, centre.y - h / 2 - size * .06f);

            painter.lineWidth = size * .025f;
            painter.strokeColor = Outline;
            painter.lineJoin = LineJoin.Round;
            painter.BeginPath();
            painter.MoveTo(corner);
            painter.LineTo(corner + new Vector2(w, 0));
            painter.LineTo(corner + new Vector2(w, h));
            painter.LineTo(corner + new Vector2(0, h));
            painter.ClosePath();
            painter.Stroke();

            // Terminal nub on the right.
            painter.fillColor = Outline;
            float nubH = h * .36f;
            FillRect(painter, corner + new Vector2(w + gap, (h - nubH) / 2), new Vector2(size * .04f, nubH));

            float inner = w - 2 * gap * 2, cellW = (inner - gap * (count - 1)) / count;
            painter.fillColor = Cell;
            for (int i = 0; i < count; i++)
                FillRect(painter, corner + new Vector2(gap * 2 + i * (cellW + gap), gap * 2), new Vector2(cellW, h - gap * 4));
        }

        static void DrawPower(Painter2D painter, Vector2 centre, float size)
        {
            float radius = size * .26f;
            painter.lineCap = LineCap.Round;
            painter.lineWidth = size * .06f;
            painter.strokeColor = Cell;
            painter.BeginPath();
            painter.Arc(centre, radius, -60f, 240f);
            painter.Stroke();
            painter.BeginPath();
            painter.MoveTo(centre + new Vector2(0, -radius * 1.25f));
            painter.LineTo(centre + new Vector2(0, -radius * .2f));
            painter.Stroke();
        }

        static void FillRect(Painter2D painter, Vector2 corner, Vector2 size)
        {
            painter.BeginPath();
            painter.MoveTo(corner);
            painter.LineTo(corner + new Vector2(size.x, 0));
            painter.LineTo(corner + size);
            painter.LineTo(corner + new Vector2(0, size.y));
            painter.ClosePath();
            painter.Fill();
        }
    }
}
