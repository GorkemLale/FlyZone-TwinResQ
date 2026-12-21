using System.Collections.Generic;
using FlyZone.Hangar.Bench;
using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// TBS Source One V5 5-inch FPV frame, in millimetres, for the bench model and the flight visual.
    /// Origin on the frame's centre axis at the underside of the arms; +Y up. Published values cite their source
    /// (https://oscarliang.com/source-one-v5 and https://www.racedayquads.com/products/tbs-source-one-v5-5-freestyle-long-range-frame);
    /// the rest are visual approximations marked TODO(human), to replace from the open-source drawings or a measurement.
    /// </summary>
    internal static class SourceOneSpec
    {
        /// <summary>Catalog ids of frames drawn with this model instead of the ZD550 one.</summary>
        internal static readonly HashSet<string> FrameIds = new HashSet<string>(AssemblyGuide.SourceOneFrames);

        // Published.
        public const float Wheelbase = 226;        // "Wheelbase (diagonal motor to motor distance): 226mm"
        public const float Reach = Wheelbase / 2;  // motor axis from the frame centre, true X
        public const float ArmThickness = 6;       // "Arm thickness: 6mm"
        public const float BottomPlate = 2.5f;     // "Bottom Plate: 2.5mm"
        public const float TopPlate = 2;           // "Top Plate: 2mm"
        public const float CameraPlate = 2;        // "Camera plate: 2mm"
        public const float FrontStandoff = 30;     // "4x M3 30mm standoffs (front ...)"
        public const float RearStandoff = 22;      // "4x M3 22mm standoffs (back ...)"
        public const float StandoffDiameter = 5;   // "outer diameter 5mm"
        public const float CameraWidth = 19;       // "Supports Micro FPV Camera (19mm width)"

        // TODO(human): not published; visual approximations.
        public const float ArmWidth = 14;
        public const float ArmTipBeyondMotor = 12; // "the protruded arm tip provides some protection to the motor"
        public const float MotorPadDiameter = 30;
        public const float MotorSlotTo = 10;       // slots for motors with holes on a 16 to 19 mm circle, as 5-inch motors have
        public const float PlateWidth = 42, PlateLength = 150;
        public const float TopPlateWidth = 36, TopPlateLength = 130;
        public const float StandoffX = 14, StandoffZ = 58;
        public const float CameraPlateLength = 26, CameraPlateFrontZ = -76;
        public const float CameraSlotLow = 7, CameraSlotHigh = 13, CameraScrewZ = -62.5f; // above the deck; the camera's side screws

        // Derived heights.
        public const float ArmTop = ArmThickness;                        // motor pads are flush with the arm top
        public const float DeckTop = ArmTop + BottomPlate;               // the stack and the camera sit here
        public const float TopPlateFrontUnderside = DeckTop + FrontStandoff;
        public const float TopPlateRearUnderside = DeckTop + RearStandoff;

        /// <summary>The top plate's slope, front up (degrees about +X with the front at -Z).</summary>
        public static float TopPlateSlope => Mathf.Atan2(FrontStandoff - RearStandoff, 2 * StandoffZ) * Mathf.Rad2Deg;

        /// <summary>Height of the top plate's upper face above <paramref name="z"/> (front is -Z).</summary>
        public static float TopPlateTop(float z)
        {
            float mid = (TopPlateFrontUnderside + TopPlateRearUnderside) / 2;
            return mid - z * Mathf.Tan(TopPlateSlope * Mathf.Deg2Rad) + TopPlate;
        }

        /// <summary>Direction of arm <paramref name="i"/> in the bench's 45° + 90°·i order.</summary>
        public static Vector3 ArmDirection(int i)
        {
            float a = (45 + 90 * i) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
        }
    }
}
