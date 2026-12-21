using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using M = FlyZone.EditorTools.TrainingFieldAssets;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// 3D grass on the training field: square cells of rough grass around the mown strip, a fringe along hard edges
    /// and a clump at the foot of gates and poles. Looks only: no colliders and no shadows, so flight, altitude
    /// and landing are unchanged. The layout is pure data; <see cref="Build"/> turns it into objects.
    /// </summary>
    internal static class GrassTufts
    {
        public const string RootName = "GrassTufts";

        /// <summary>Side of one rough-grass cell. The mown strip is a whole number of cells wide.</summary>
        public const float CellSize = 3f;

        /// <summary>Width of the rough ring around the mown strip, in cells.</summary>
        public const int RingCells = 6;

        public const float FringeLength = 3f;
        public const float FringeWidth = 0.20f;
        public const float ClumpSize = 0.75f;

        // Switch distances for the 65 degree chase camera. The wider FPV lens reaches them sooner.
        private const float ThinDistance = 12f;
        private const float CullDistance = 36f;
        private const float ChaseFov = 65f;
        private const float PcLodBias = 2f;

        internal readonly struct Fringe
        {
            public readonly Vector2 Center;
            public readonly float Length;
            public readonly bool AlongX;

            public Fringe(Vector2 center, float length, bool alongX)
            {
                Center = center;
                Length = length;
                AlongX = alongX;
            }

            public Rect Area
            {
                get
                {
                    Vector2 size = AlongX ? new Vector2(Length, FringeWidth) : new Vector2(FringeWidth, Length);
                    return new Rect(Center - size * 0.5f, size);
                }
            }
        }

        public static Rect MownArea
        {
            get
            {
                foreach (GroundPatch patch in TrainingFieldDressing.GroundPatches)
                {
                    if (patch.Surface == GroundSurface.Mown)
                    {
                        return patch.Area;
                    }
                }

                return default;
            }
        }

        public static Rect RoughArea => TrainingFieldDressing.Expand(MownArea, RingCells * CellSize);

        /// <summary>Centres of the rough-grass cells: the ring around the mown strip minus everything that must stay clear.</summary>
        public static List<Vector2> Cells()
        {
            var cells = new List<Vector2>();
            Rect rough = RoughArea;
            int columns = Mathf.RoundToInt(rough.width / CellSize);
            int rows = Mathf.RoundToInt(rough.height / CellSize);
            for (int j = 0; j < rows; j++)
            {
                for (int i = 0; i < columns; i++)
                {
                    var cell = new Rect(rough.xMin + i * CellSize, rough.yMin + j * CellSize, CellSize, CellSize);
                    if (!IsKeptClear(TrainingFieldDressing.Expand(cell, -0.01f)))
                    {
                        cells.Add(cell.center);
                    }
                }
            }

            return cells;
        }

        /// <summary>Uncut grass along the edges of the pad apron and of every hard patch within the rough area.</summary>
        public static List<Fringe> Fringes()
        {
            var fringes = new List<Fringe>();
            AddEdges(fringes, TrainingFieldDressing.ApronArea, mownAround: true);
            foreach (GroundPatch patch in TrainingFieldDressing.GroundPatches)
            {
                if (patch.Surface != GroundSurface.Mown)
                {
                    AddEdges(fringes, patch.Area, mownAround: false);
                }
            }

            return fringes;
        }

        /// <summary>Spots a mower cannot reach: both feet of every gate and the foot of every pole.</summary>
        public static List<Vector2> Clumps()
        {
            var clumps = new List<Vector2>();
            float post = (TrainingFieldLayout.GateOpeningWidth + TrainingFieldLayout.GateBeamThickness) * 0.5f;
            foreach (TrainingFieldLayout.GatePose gate in TrainingFieldLayout.Gates)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 foot = gate.BasePosition + Quaternion.Euler(0f, gate.YawDegrees, 0f) * new Vector3(side * post, 0f, 0f);
                    clumps.Add(new Vector2(foot.x, foot.z));
                }
            }

            foreach (PropSpec prop in TrainingFieldDressing.Props)
            {
                if (prop.Kind == PropKind.SlalomPole || prop.Kind == PropKind.HeightMast || prop.Kind == PropKind.WindSock)
                {
                    clumps.Add(prop.Center);
                }
            }

            Vector3 windsock = TrainingFieldLayout.WindsockPosition;
            clumps.Add(new Vector2(windsock.x, windsock.z));
            return clumps;
        }

        private static void AddEdges(List<Fringe> fringes, Rect area, bool mownAround)
        {
            const float offset = FringeWidth * 0.5f + 0.01f;
            AddEdge(fringes, new Vector2(area.xMin, area.yMin - offset), area.width, true, mownAround);
            AddEdge(fringes, new Vector2(area.xMin, area.yMax + offset), area.width, true, mownAround);
            AddEdge(fringes, new Vector2(area.xMin - offset, area.yMin), area.height, false, mownAround);
            AddEdge(fringes, new Vector2(area.xMax + offset, area.yMin), area.height, false, mownAround);
        }

        private static void AddEdge(List<Fringe> fringes, Vector2 start, float length, bool alongX, bool mownAround)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(length / FringeLength));
            float step = length / count;
            for (int i = 0; i < count; i++)
            {
                Vector2 center = start + (alongX ? Vector2.right : Vector2.up) * (step * (i + 0.5f));
                var fringe = new Fringe(center, step, alongX);
                // The apron lies inside the mown strip; its own fringe is the one exception to "nothing on mown grass".
                if (RoughArea.Contains(center) && (mownAround || !IsKeptClear(fringe.Area)))
                {
                    fringes.Add(fringe);
                }
            }
        }

        /// <summary>True when <paramref name="area"/> touches the mown strip, a hard patch or a painted training mark.</summary>
        public static bool IsKeptClear(Rect area)
        {
            foreach (GroundPatch patch in TrainingFieldDressing.GroundPatches)
            {
                if (patch.Area.Overlaps(area))
                {
                    return true;
                }
            }

            foreach (PropSpec prop in TrainingFieldDressing.Props)
            {
                bool flat = prop.Kind == PropKind.HoverBox || prop.Kind == PropKind.SearchMarker || prop.Kind == PropKind.PilotStation;
                if (flat && prop.Footprint.Overlaps(area))
                {
                    return true;
                }
            }

            return false;
        }

        public static void Build(Transform parent)
        {
            var root = new GameObject(RootName).transform;
            root.SetParent(parent, false);

            var cell = new Vector2(CellSize, CellSize);
            var near = new Mesh[2];
            var far = new Mesh[2];
            for (int i = 0; i < near.Length; i++)
            {
                int seed = 1140 + i;
                near[i] = M.GetMesh($"TF_Rough_{i}", () => RoughCell(cell, seed, 1));
                far[i] = M.GetMesh($"TF_Rough_{i}_Far", () => RoughCell(cell, seed, 4));
            }

            List<Vector2> cells = Cells();
            for (int i = 0; i < cells.Count; i++)
            {
                // Two meshes in four turns: neighbouring cells never match.
                int variant = (i * 7 + i / 5) % 8;
                // The outermost cells are thin from the start, so the rough grass does not end at a line.
                bool border = !TrainingFieldDressing.Expand(RoughArea, -CellSize).Contains(cells[i]);
                Mesh thin = far[variant % 2];
                Place($"Rough_{i:000}", root, cells[i], (variant / 2) * 90f, Vector3.one, border ? thin : near[variant % 2], thin);
            }

            Mesh fringeMesh = M.GetMesh("TF_Fringe", () => FoliageMeshes.Tufts(new Vector2(FringeLength, FringeWidth), 60, 6, 0.04f, 0.14f, 1150));
            List<Fringe> fringes = Fringes();
            for (int i = 0; i < fringes.Count; i++)
            {
                Place($"Fringe_{i:000}", root, fringes[i].Center, (fringes[i].AlongX ? 0f : 90f) + (i % 2) * 180f,
                    new Vector3(fringes[i].Length / FringeLength, 1f, 1f), fringeMesh, null);
            }

            Mesh clumpMesh = M.GetMesh("TF_Clump", () => FoliageMeshes.Tufts(new Vector2(ClumpSize, ClumpSize), 26, 7, 0.07f, 0.18f, 1160));
            List<Vector2> clumps = Clumps();
            for (int i = 0; i < clumps.Count; i++)
            {
                Place($"Clump_{i:00}", root, clumps[i], i * 90f, Vector3.one, clumpMesh, null);
            }
        }

        private static Mesh RoughCell(Vector2 size, int seed, int keepEvery)
        {
            return FoliageMeshes.Tufts(size, 240, 5, 0.04f, 0.17f, seed, keepEvery);
        }

        private static void Place(string name, Transform parent, Vector2 at, float yaw, Vector3 scale, Mesh near, Mesh far)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(at.x, 0f, at.y);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
            MeshRenderer nearRenderer = AddRenderer(go, near);

            var group = go.AddComponent<LODGroup>();
            group.fadeMode = LODFadeMode.CrossFade;
            if (far == null)
            {
                group.SetLODs(new[] { new LOD(0.5f, new Renderer[] { nearRenderer }) });
                group.RecalculateBounds();
                group.SetLODs(new[] { Level(group, CullDistance * 0.7f, nearRenderer) });
                return;
            }

            var farGo = new GameObject("Far");
            farGo.transform.SetParent(go.transform, false);
            MeshRenderer farRenderer = AddRenderer(farGo, far);
            group.SetLODs(new[] { new LOD(0.5f, new Renderer[] { nearRenderer }), new LOD(0.1f, new Renderer[] { farRenderer }) });
            group.RecalculateBounds();
            group.SetLODs(new[] { Level(group, ThinDistance, nearRenderer), Level(group, CullDistance, farRenderer) });
        }

        /// <summary>A LOD that hands over at <paramref name="distance"/> metres with the chase lens and the PC quality level.</summary>
        private static LOD Level(LODGroup group, float distance, Renderer renderer)
        {
            float height = PcLodBias * group.size / (2f * distance * Mathf.Tan(ChaseFov * 0.5f * Mathf.Deg2Rad));
            return new LOD(height, new[] { renderer }) { fadeTransitionWidth = 0.25f };
        }

        private static MeshRenderer AddRenderer(GameObject go, Mesh mesh)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = M.Get(M.GrassBlade);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }
    }
}
