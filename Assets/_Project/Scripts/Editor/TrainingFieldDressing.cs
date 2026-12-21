using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlyZone.EditorTools
{
    internal enum PropKind
    {
        House,
        Warehouse,
        WaterTower,
        Rubble,
        Container,
        Truck,
        Car,
        Tent,
        PilotStation,
        WindSock,
        HeightMast,
        HoverBox,
        SlalomPole,
        SearchMarker,
    }

    internal enum GroundSurface
    {
        Mown,
        Concrete,
        Gravel,
        Dirt,
    }

    /// <summary>One placed prop. <see cref="Size"/> is its world-axis-aligned footprint (x, z) in metres.</summary>
    internal readonly struct PropSpec
    {
        public readonly string Group;
        public readonly string Name;
        public readonly PropKind Kind;
        public readonly Vector2 Center;
        public readonly Vector2 Size;
        public readonly float Height;
        public readonly float BaseY;
        public readonly int Variant;

        public PropSpec(string group, string name, PropKind kind, Vector2 center, Vector2 size, float height,
            int variant = 0, float baseY = 0f)
        {
            Group = group;
            Name = name;
            Kind = kind;
            Center = center;
            Size = size;
            Height = height;
            Variant = variant;
            BaseY = baseY;
        }

        public Rect Footprint => new Rect(Center - Size * 0.5f, Size);
        public float TopY => BaseY + Height;
    }

    /// <summary>A flat painted area lying just above the ground (no collider).</summary>
    internal readonly struct GroundPatch
    {
        public readonly string Name;
        public readonly Vector2 Center;
        public readonly Vector2 Size;
        public readonly GroundSurface Surface;

        public GroundPatch(string name, Vector2 center, Vector2 size, GroundSurface surface)
        {
            Name = name;
            Center = center;
            Size = size;
            Surface = surface;
        }

        public Rect Area => new Rect(Center - Size * 0.5f, Size);
    }

    internal readonly struct TreeSpec
    {
        public readonly Vector2 Position;
        public readonly float Height;
        public readonly float CanopyRadius;
        public readonly bool IsPine;
        public readonly float YawDegrees;

        public TreeSpec(Vector2 position, float height, float canopyRadius, bool isPine, float yawDegrees)
        {
            Position = position;
            Height = height;
            CanopyRadius = canopyRadius;
            IsPine = isPine;
            YawDegrees = yawDegrees;
        }
    }

    internal readonly struct HillSpec
    {
        public readonly Vector3 Position;
        public readonly Vector3 Scale;
        public readonly float YawDegrees;

        public HillSpec(Vector3 position, Vector3 scale, float yawDegrees)
        {
            Position = position;
            Scale = scale;
            YawDegrees = yawDegrees;
        }
    }

    /// <summary>
    /// Pure layout data for the dressed TrainingField: zones, props, ground patches, perimeter, trees and hills.
    /// Positions are in metres on the ground plane (x, z). The gate loop and pad come from
    /// <see cref="TrainingFieldLayout"/> and are never moved here. Generators are seeded, so the same
    /// call always returns the same layout (the scene builder stays idempotent).
    /// </summary>
    internal static class TrainingFieldDressing
    {
        public const string BaseCampGroup = "BaseCamp";
        public const string TrainingAidsGroup = "TrainingAids";
        public const string VillageGroup = "ResponseVillage";
        public const string ContainerYardGroup = "ContainerYard";

        public static readonly string[] PropGroups =
        {
            BaseCampGroup,
            TrainingAidsGroup,
            VillageGroup,
            ContainerYardGroup,
        };

        /// <summary>Clearance kept around the gate loop: no prop may stand in it.</summary>
        public const float CorridorMargin = 5f;

        /// <summary>Concrete apron around the landing pad.</summary>
        public const float ApronSize = 6f;

        /// <summary>Top of painted ground patches, above the ground (y = 0).</summary>
        public const float PatchTopY = 0.015f;

        /// <summary>Top of the apron around the pad (the pad itself is higher).</summary>
        public const float ApronTopY = 0.03f;

        /// <summary>Top of painted lines and markers, above every patch.</summary>
        public const float MarkingTopY = 0.03f;

        /// <summary>Half side of the square safety perimeter rope around the training area.</summary>
        public const float PerimeterHalfExtent = 47f;
        public const int PerimeterPostsPerSide = 16;
        public const float PerimeterPostHeight = 1.2f;
        public const float PerimeterRopeHeight = 1.05f;

        public const float ContainerLength = 6.06f;
        public const float ContainerWidth = 2.44f;
        public const float ContainerHeight = 2.59f;

        public const int TreeSeed = 47;
        public const int RubbleSeed = 4701;
        public const int HillSeed = 4702;
        public const float TreeMinSpacing = 4.5f;
        public const float TreeBandInner = 52f;
        public const float TreeBandOuter = 90f;
        public const int TreeBandCount = 130;
        public const int TreesPerGrove = 8;

        public const float HillMinRadius = 210f;
        public const float HillMaxRadius = 300f;
        public const int HillCount = 14;

        public const float RoadCenterX = 8.5f;
        public const float RoadWidth = 6f;

        /// <summary>Gate loop square expanded by <see cref="CorridorMargin"/>: kept free of props.</summary>
        public static Rect FlightCorridor
        {
            get
            {
                float min = -CorridorMargin;
                float size = TrainingFieldLayout.LoopSpan + CorridorMargin * 2f;
                return new Rect(min, min, size, size);
            }
        }

        public static Rect ApronArea
        {
            get
            {
                Vector3 pad = TrainingFieldLayout.LandingPadPosition;
                return new Rect(pad.x - ApronSize * 0.5f, pad.z - ApronSize * 0.5f, ApronSize, ApronSize);
            }
        }

        /// <summary>Area inside the perimeter rope.</summary>
        public static Rect PerimeterArea =>
            new Rect(-PerimeterHalfExtent, -PerimeterHalfExtent, PerimeterHalfExtent * 2f, PerimeterHalfExtent * 2f);

        public static readonly GroundPatch[] GroundPatches =
        {
            new GroundPatch("FlightZone", new Vector2(12f, 12f), new Vector2(36f, 36f), GroundSurface.Mown),
            new GroundPatch("BaseCampPad", new Vector2(-6f, -12f), new Vector2(12f, 10f), GroundSurface.Gravel),
            new GroundPatch("Parking", new Vector2(8.5f, -13f), new Vector2(12f, 10f), GroundSurface.Gravel),
            new GroundPatch("AccessRoad", new Vector2(8.5f, -39f), new Vector2(RoadWidth, 42f), GroundSurface.Gravel),
            new GroundPatch("VillageGround", new Vector2(14f, 40f), new Vector2(36f, 14f), GroundSurface.Dirt),
            new GroundPatch("ContainerYardSlab", new Vector2(39f, 12f), new Vector2(14f, 30f), GroundSurface.Concrete),
        };

        public static readonly PropSpec[] Props = BuildProps();

        private static PropSpec[] BuildProps()
        {
            var props = new List<PropSpec>
            {
                // Base camp, south of the pad: where the learner "stands".
                new PropSpec(BaseCampGroup, "PilotStation", PropKind.PilotStation, new Vector2(-9f, -9f), new Vector2(4f, 4f), 2.6f),
                new PropSpec(BaseCampGroup, "Tent", PropKind.Tent, new Vector2(-2f, -15f), new Vector2(4f, 4f), 2.5f),
                new PropSpec(BaseCampGroup, "ResponseTruck", PropKind.Truck, new Vector2(6f, -13f), new Vector2(2.5f, 6.6f), 2.9f),
                new PropSpec(BaseCampGroup, "Car", PropKind.Car, new Vector2(10.5f, -13f), new Vector2(1.9f, 4.4f), 1.5f),

                // Training aids, west of the loop.
                new PropSpec(TrainingAidsGroup, "WindSock", PropKind.WindSock, new Vector2(-8f, 3f), new Vector2(0.6f, 0.6f), 6f),
                new PropSpec(TrainingAidsGroup, "HeightMast", PropKind.HeightMast, new Vector2(-8f, 14f), new Vector2(0.5f, 0.5f), 6f),
                new PropSpec(TrainingAidsGroup, "HoverBox", PropKind.HoverBox, new Vector2(-17f, 8f), new Vector2(5f, 5f), 0.6f),
                new PropSpec(TrainingAidsGroup, "SearchMarker_01", PropKind.SearchMarker, new Vector2(14f, 33f), new Vector2(2.4f, 2.4f), 0.03f),
                new PropSpec(TrainingAidsGroup, "SearchMarker_02", PropKind.SearchMarker, new Vector2(31f, 35f), new Vector2(2.4f, 2.4f), 0.03f),

                // Response village, north of the loop. Scenery only: no flight inside structures (brief §8).
                new PropSpec(VillageGroup, "House_01", PropKind.House, new Vector2(2f, 38f), new Vector2(6f, 5f), 3f, variant: 0),
                new PropSpec(VillageGroup, "House_02", PropKind.House, new Vector2(11f, 39f), new Vector2(6f, 5f), 3.2f, variant: 1),
                new PropSpec(VillageGroup, "House_03", PropKind.House, new Vector2(20f, 38f), new Vector2(5f, 5f), 2.8f, variant: 2),
                new PropSpec(VillageGroup, "Warehouse", PropKind.Warehouse, new Vector2(5f, 44f), new Vector2(10f, 5f), 4.5f),
                new PropSpec(VillageGroup, "RubblePile", PropKind.Rubble, new Vector2(17f, 44f), new Vector2(6f, 4f), 1.5f),
                new PropSpec(VillageGroup, "WaterTower", PropKind.WaterTower, new Vector2(28f, 42f), new Vector2(3f, 3f), 10.1f),
            };

            for (int i = 0; i < 6; i++)
            {
                props.Add(new PropSpec(TrainingAidsGroup, $"SlalomPole_{i + 1:00}", PropKind.SlalomPole,
                    new Vector2(-17f, 18f + 5f * i), new Vector2(0.5f, 0.5f), 4.1f, variant: i % 2));
            }

            // Container yard, east of the loop. Containers stand on their long side along z unless noted.
            var alongZ = new Vector2(ContainerWidth, ContainerLength);
            var alongX = new Vector2(ContainerLength, ContainerWidth);
            props.Add(Container("Container_01", new Vector2(35f, 4f), alongZ, 0));
            props.Add(Container("Container_02", new Vector2(38f, 4f), alongZ, 1));
            props.Add(Container("Container_03", new Vector2(41f, 4f), alongZ, 2));
            props.Add(Container("Container_04", new Vector2(35f, 14f), alongZ, 3));
            props.Add(Container("Container_05", new Vector2(38f, 14f), alongZ, 0));
            props.Add(Container("Container_06", new Vector2(35f, 14f), alongZ, 1, ContainerHeight));
            props.Add(Container("Container_07", new Vector2(42f, 21f), alongX, 2));

            return props.ToArray();
        }

        private static PropSpec Container(string name, Vector2 center, Vector2 size, int variant, float baseY = 0f)
        {
            return new PropSpec(ContainerYardGroup, name, PropKind.Container, center, size, ContainerHeight, variant, baseY);
        }

        /// <summary>Post positions on the perimeter square, leaving a gap where the access road enters.</summary>
        public static Vector2[] BuildPerimeterPosts()
        {
            var posts = new List<Vector2>();
            float h = PerimeterHalfExtent;
            float step = h * 2f / PerimeterPostsPerSide;
            var corners = new[] { new Vector2(-h, -h), new Vector2(h, -h), new Vector2(h, h), new Vector2(-h, h) };
            for (int side = 0; side < 4; side++)
            {
                Vector2 a = corners[side];
                Vector2 b = corners[(side + 1) % 4];
                Vector2 dir = (b - a).normalized;
                for (int i = 0; i < PerimeterPostsPerSide; i++)
                {
                    Vector2 p = a + dir * (step * i);
                    if (!IsInRoadGap(p))
                    {
                        posts.Add(p);
                    }
                }
            }

            return posts.ToArray();
        }

        /// <summary>Rope segments (start, end) along the perimeter, split at the road gap.</summary>
        public static (Vector2 Start, Vector2 End)[] BuildPerimeterRopes()
        {
            float h = PerimeterHalfExtent;
            float gapMin = RoadCenterX - RoadWidth * 0.5f;
            float gapMax = RoadCenterX + RoadWidth * 0.5f;
            return new[]
            {
                (new Vector2(-h, -h), new Vector2(gapMin, -h)),
                (new Vector2(gapMax, -h), new Vector2(h, -h)),
                (new Vector2(h, -h), new Vector2(h, h)),
                (new Vector2(h, h), new Vector2(-h, h)),
                (new Vector2(-h, h), new Vector2(-h, -h)),
            };
        }

        public static bool IsInRoadGap(Vector2 point)
        {
            return Mathf.Abs(point.y + PerimeterHalfExtent) < 0.01f
                && Mathf.Abs(point.x - RoadCenterX) < RoadWidth * 0.5f;
        }

        /// <summary>
        /// Trees: a wide band outside the perimeter plus three small groves inside it.
        /// Seeded and spaced at least <see cref="TreeMinSpacing"/> apart.
        /// </summary>
        public static TreeSpec[] BuildTrees()
        {
            var random = new System.Random(TreeSeed);
            var trees = new List<TreeSpec>();

            Rect[] groves =
            {
                new Rect(-44f, -44f, 20f, 24f),
                new Rect(-44f, 28f, 20f, 16f),
                new Rect(20f, -44f, 24f, 16f),
            };

            foreach (Rect grove in groves)
            {
                Scatter(random, trees, TreesPerGrove, 400,
                    () => new Vector2(Range(random, grove.xMin, grove.xMax), Range(random, grove.yMin, grove.yMax)),
                    p => !IsBlockedForInnerTree(p));
            }

            Scatter(random, trees, TreeBandCount, 6000,
                () => new Vector2(Range(random, -TreeBandOuter, TreeBandOuter), Range(random, -TreeBandOuter, TreeBandOuter)),
                p =>
                {
                    float d = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y));
                    bool onRoad = Mathf.Abs(p.x - RoadCenterX) < RoadWidth && p.y < 0f;
                    return d >= TreeBandInner && d <= TreeBandOuter && !onRoad;
                });

            return trees.ToArray();
        }

        private static void Scatter(System.Random random, List<TreeSpec> trees, int count, int attempts,
            Func<Vector2> sample, Func<Vector2, bool> accept)
        {
            int added = 0;
            for (int attempt = 0; attempt < attempts && added < count; attempt++)
            {
                Vector2 p = sample();
                if (!accept(p) || IsTooClose(trees, p))
                {
                    continue;
                }

                bool pine = random.NextDouble() < 0.55;
                float height = Range(random, pine ? 6f : 5f, pine ? 10f : 8f);
                float canopy = pine ? Range(random, 1.3f, 1.9f) : Range(random, 1.6f, 2.4f);
                float yaw = Range(random, 0f, 360f);
                trees.Add(new TreeSpec(p, height, canopy, pine, yaw));
                added++;
            }
        }

        private static bool IsTooClose(List<TreeSpec> trees, Vector2 p)
        {
            foreach (TreeSpec tree in trees)
            {
                if ((tree.Position - p).sqrMagnitude < TreeMinSpacing * TreeMinSpacing)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>True when an inner-grove tree at <paramref name="p"/> would crowd the corridor, a patch or a prop.</summary>
        public static bool IsBlockedForInnerTree(Vector2 p)
        {
            const float clearance = 3f;
            if (Expand(FlightCorridor, clearance).Contains(p) || !Expand(PerimeterArea, -2f).Contains(p))
            {
                return true;
            }

            foreach (GroundPatch patch in GroundPatches)
            {
                if (Expand(patch.Area, clearance).Contains(p))
                {
                    return true;
                }
            }

            foreach (PropSpec prop in Props)
            {
                if (Expand(prop.Footprint, clearance).Contains(p))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Low far hills around the field for a horizon; fog softens them.</summary>
        public static HillSpec[] BuildHills()
        {
            var random = new System.Random(HillSeed);
            var hills = new HillSpec[HillCount];
            for (int i = 0; i < HillCount; i++)
            {
                float angle = (i + Range(random, -0.3f, 0.3f)) / HillCount * Mathf.PI * 2f;
                float radius = Range(random, HillMinRadius, HillMaxRadius);
                var scale = new Vector3(Range(random, 90f, 170f), Range(random, 22f, 48f), Range(random, 90f, 170f));
                var position = new Vector3(Mathf.Cos(angle) * radius, -scale.y * 0.3f, Mathf.Sin(angle) * radius);
                hills[i] = new HillSpec(position, scale, Range(random, 0f, 360f));
            }

            return hills;
        }

        public static Rect Expand(Rect rect, float amount)
        {
            return new Rect(rect.xMin - amount, rect.yMin - amount, rect.width + amount * 2f, rect.height + amount * 2f);
        }

        internal static float Range(System.Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }
    }
}
