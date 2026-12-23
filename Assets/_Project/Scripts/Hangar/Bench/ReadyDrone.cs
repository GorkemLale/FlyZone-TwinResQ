using System.Collections.Generic;
using FlyZone.Core.Rules;

namespace FlyZone.Hangar.Bench
{
    /// <summary>
    /// The drone for who wants to fly before building: the catalog's ZD550-class reference build with the parts that show
    /// where it is and what it sees. A test keeps it free of errors and of estimated numbers.
    /// </summary>
    public static class ReadyDrone
    {
        public static readonly IReadOnlyDictionary<string, string> Parts = new Dictionary<string, string>
        {
            ["frame"] = "readytosky-zd550",
            ["motor"] = "tmotor-mn3508-kv380",
            ["esc"] = "tmotor-air-40a",
            ["propeller"] = "tmotor-p14x4-8-cf",
            ["battery"] = "tattu-10000mah-6s-25c",
            ["flightController"] = "holybro-pixhawk-6c",
            // The single ESCs share the battery through it, and it powers the Pixhawk (#199).
            ["powerBoard"] = "holybro-pm07",
            ["receiver"] = "radiomaster-rp1-v2",
            ["gnss"] = "holybro-m10-gps-v2",
            ["camera"] = "caddx-ratel-2",
            ["gimbalCamera"] = "siyi-zr10",
        };

        public static DroneBuild Build(Catalog catalog) => new DroneBuild(catalog, Parts);
    }
}
