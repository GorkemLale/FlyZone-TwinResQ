using System.Globalization;
using FlyZone.Core;
using System.IO;
using System.Linq;
using FlyZone.Core.Rules;
using FlyZone.Hangar.Parts;
using UnityEngine;

namespace FlyZone.EditorTools
{
    // Propellers (#116): smooth blades at the catalog's diameter, pitch and blade count, and a mirrored pair for the
    // two rotors that turn clockwise. The blade's outline (chord, thickness) is a visual approximation.
    internal static partial class HangarPartModels
    {
        static Catalog catalog;

        /// The real catalog, for numbers the models follow (propeller size, battery label).
        static Part CatalogPart(string id)
        {
            catalog ??= Catalog.Parse(File.ReadAllText("data/parts/catalog.json"));
            return catalog.Parts.FirstOrDefault(p => p.Id == id);
        }

        static float Spec(Part part, string key, float fallback) =>
            part != null && part.Specs.TryGetValue(key, out var value) && value != null
                ? System.Convert.ToSingle(value, CultureInfo.InvariantCulture) : fallback;

        // Where an MN motor's bell has its propeller screws, from the axis (mm): MN3508 and MN4014.
        const float BellSlotIn = 6, BellSlotOut = 7.5f;

        static void Propeller(Kit k, PartDefinitionData data, bool clockwise)
        {
            var part = CatalogPart(data.id);
            float diameter = Spec(part, "diameterIn", 14) * 25.4f, pitch = Spec(part, "pitchIn", 4.8f) * 25.4f;
            int blades = Mathf.RoundToInt(Spec(part, "blades", 2));
            bool small = diameter < 200; // a 5-inch racing propeller: short hub, wide blades
            bool carbon = data.id.StartsWith("tmotor"), pale = data.id.StartsWith("hqprop");
            var material = carbon ? M.CarbonWeave : pale ? M.PropPale : M.PropDark;
            float hub = small ? 13 : Mathf.Clamp(diameter * .07f, 20, 28), height = small ? 6.5f : 9;
            float chord = diameter * (small ? .115f : carbon ? .082f : .095f), thickness = small ? 1.9f : carbon ? 2.6f : 3.2f;

            string key = data.id;
            // A big propeller's hub also has four slots for the screws of an MN motor's bell, whose holes are 12 or 15 mm apart (#189).
            k.Solid("Hub", key + " hub v2", () => PartMeshes.Plate(PartMeshes.Circle(hub, 28), height, small ? height * .12f : .5f, // a narrow edge, clear of the slots
                small ? new[] { PartMeshes.Circle(5, 16) } : new[] { PartMeshes.Circle(6, 16) }.Concat(Enumerable.Range(0, 4).Select(i =>
                    PartMeshes.Move(PartMeshes.Move(PartMeshes.RoundedRect(BellSlotOut - BellSlotIn + 3.2f, 3.2f, 1.55f), new Vector2((BellSlotIn + BellSlotOut) / 2, 0)),
                        Vector2.zero, 45 + 90 * i))).ToArray()), material);
            for (int i = 0; i < blades; i++)
                k.Solid("Blade", $"{key} blade {(clockwise ? "cw" : "ccw")}", () => PartMeshes.Blade(hub / 2, diameter / 2, pitch, chord, thickness, height / 2, clockwise),
                    material, rotation: Quaternion.Euler(0, i * 360f / blades, 0));
            var acc = k.Group(AccessoriesName);
            // The nut that holds it on the motor shaft.
            var onShaft = k.Group(DroneBuildView.PropNutName, parent: acc);
            k.Hole("Hole", new Vector3(0, height, 0), Quaternion.identity, onShaft);
            var held = k.Group(FastenersName, parent: onShaft);
            float nut = small ? 8 : 10;
            k.Solid("Washer", $"Washer {nut}", () => PartMeshes.Plate(PartMeshes.Circle(nut * 1.5f, 24), .6f, .1f), M.AnodBlack, new Vector3(0, height, 0), parent: held);
            k.Solid("Nut", $"Nut {nut}", () => PartMeshes.Plate(PartMeshes.Circle(nut, 6), nut * .55f, nut * .06f), small ? M.AnodRed : M.Aluminium, new Vector3(0, height + .6f, 0), parent: held);
            if (small) return;
            // On a motor whose bell takes screws (MN), four screws through the hub hold it instead (#189). The bench moves
            // each seat onto the bell's holes and shows these in place of the nut.
            var onBell = k.Group(DroneBuildView.PropScrewsName, parent: acc);
            onBell.gameObject.SetActive(false);
            for (int i = 0; i < 4; i++)
            {
                var seat = k.Group("Seat", parent: onBell);
                float a = (45 + 90 * i) * Mathf.Deg2Rad;
                seat.localPosition = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 4.2f;
                k.Hole("Hole", new Vector3(0, height, 0), Quaternion.identity, seat);
                k.Solid("Screw", "Screw 5.5", () => Screw(5.5f), M.Steel, new Vector3(0, height, 0), parent: k.Group(FastenersName, parent: seat));
            }
        }
    }
}
