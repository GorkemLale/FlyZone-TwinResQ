using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FlyZone.Core.Rules;

namespace FlyZone.Hangar.Parts
{
    public static class PartDefinitionMapper
    {
        private const double NewtonsPerGramForce = 0.00980665;

        public static PartDefinitionData[] Map(Catalog catalog)
        {
            var defaults = catalog.ReferenceBuilds["zd550-class-reference"];
            return catalog.Parts.GroupBy(p => p.Slot).Select(group =>
            {
                defaults.TryGetValue(group.Key, out var id);
                var part = id == null ? group.First() : group.Single(p => p.Id == id);
                var data = Card(part);
                data.slot = part.Slot;
                data.id = part.Id;
                data.displayName = part.Name;
                data.dimensionsMm = new Dimensions
                {
                    length = new Measurement(part.LengthMm),
                    width = new Measurement(part.WidthMm),
                    height = new Measurement(part.HeightMm)
                };
                // Per catalog item. Nullable arithmetic preserves missing measurements.
                data.choices = group.Select(choice => new PartChoice
                {
                    id = choice.Id,
                    displayName = choice.Name,
                    specs = Card(choice).specs,
                    massDeltaKg = new Measurement((choice.MassG - part.MassG) / 1000),
                    // Only motors carry a thrust rating; for every other slot the thrust effect is zero, not unknown.
                    thrustDeltaN = part.Slot == "motor"
                        ? new Measurement((choice.MaxThrustG - part.MaxThrustG) * NewtonsPerGramForce)
                        : new Measurement(0)
                }).ToArray();
                // The description is shown to learners: unknown values are flagged per value
                // (Measurement.known, "TODO(human)" specs) instead of in this text.
                return data;
            }).ToArray();
        }

        // TODO(human) Translate card text and labels into Turkish.
        private static PartDefinitionData Card(Part part)
        {
            var specs = new List<PartSpec> { Spec("Mass", part.MassG, "g") };
            void Add(string key, string label, string unit = "")
            {
                part.Specs.TryGetValue(key, out var value);
                specs.Add(Spec(label, value, unit));
            }

            PartDefinitionData Create(string text, float distance, float angle, string socket = null) =>
                new PartDefinitionData
                {
                    description = text, cameraDistanceM = distance, cameraAngleDeg = angle,
                    socketName = socket, specs = specs.ToArray()
                };

            switch (part.Slot)
            {
                case "frame":
                    Add("wheelbaseMm", "Wheelbase", "mm");
                    Add("maxPropIn", "Largest propeller", "in");
                    return Create("Holds the drone together and spaces the motors apart.", 1.2f, 35);
                case "motor":
                    Add("kv", "Speed constant", "rpm/V");
                    Add("maxCurrentA", "Peak current", "A");
                    Add("maxThrustG", "Peak thrust", "gf");
                    return Create("Spins a propeller to produce thrust.", .2f, 25);
                case "esc":
                    Add("channels", "Channels");
                    Add("continuousCurrentA", "Continuous current", "A");
                    Add("protocols", "Protocols");
                    return Create("Controls motor speed by switching power to the motor.", .2f, 40);
                case "propeller":
                    Add("diameterIn", "Diameter", "in");
                    Add("pitchIn", "Pitch", "in");
                    Add("blades", "Blades");
                    return Create("Pushes air downward to lift the drone.", .7f, 50);
                case "battery":
                    Add("chemistry", "Chemistry");
                    Add("cells", "Cells in series");
                    Add("capacityMah", "Capacity", "mAh");
                    // The lesson on C ratings (#201) works out the most current from it: capacity in Ah × C.
                    Add("cRating", "Discharge rating", "C");
                    return Create("Stores energy for the motors and electronics.", .5f, 25);
                case "flightController":
                    Add("firmware", "Firmware");
                    Add("escProtocols", "ESC protocols");
                    return Create("Uses sensor readings to adjust motor speeds and stabilize flight.", .3f, 45);
                case "powerBoard":
                    Add("escOutputs", "ESC outputs");
                    Add("continuousCurrentA", "Continuous current", "A");
                    Add("maxCells", "Most cells");
                    return Create("Shares the battery's current between the ESCs and powers the flight controller.", .25f, 45);
                case "camera":
                    Add("type", "Video type");
                    Add("inputVoltageV", "Input voltage", "V");
                    return Create("Shows the pilot a view from the drone.", .15f, 15, "FpvCamera");
                case "receiver":
                    Add("protocol", "Radio protocol");
                    Add("bus", "Bus");
                    Add("frequency", "Frequency");
                    return Create("Passes radio commands from the pilot to the flight controller.", .15f, 40, "Receiver");
                case "companionComputer":
                    Add("cpu", "Processor");
                    Add("ramGb", "Memory", "GB");
                    Add("powerW", "Power", "W");
                    return Create("Processes sensor data for tasks such as mapping.", .3f, 45, "CompanionComputer");
                case "gnss":
                    Add("receiver", "Receiver");
                    Add("compass", "Compass");
                    Add("constellations", "Constellations");
                    return Create("Uses satellite signals to estimate the drone's position.", .2f, 40, "GNSS");
                case "gimbalCamera":
                    Add("sensor", "Sensor");
                    Add("videoResolution", "Video");
                    Add("gimbalAxes", "Stabilized axes");
                    return Create("Keeps the camera steady as the drone tilts.", .3f, 15, "GimbalCamera");
                case "lidar":
                    Add("rangeM", "Range", "m");
                    Add("fovDeg", "Field of view", "°");
                    Add("pointsPerSecond", "Scan rate", "points/s");
                    return Create("Uses laser pulses to measure distances and map surroundings.", .3f, 25, "LiDAR");
                default:
                    throw new ArgumentException($"Unsupported hangar slot {part.Slot}");
            }
        }

        private static PartSpec Spec(string label, object value, string unit) => new PartSpec
        {
            label = label, unit = unit,
            value = value == null ? "TODO(human)" :
                value is IEnumerable<object> items ? string.Join(", ", items) :
                Convert.ToString(value, CultureInfo.InvariantCulture)
        };
    }
}
