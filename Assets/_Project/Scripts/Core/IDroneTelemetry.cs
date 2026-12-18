using UnityEngine;

namespace FlyZone.Core
{
    public interface IDroneTelemetry
    {
        Vector3 Position { get; }
        Vector3 Velocity { get; }
        Quaternion Attitude { get; }
        float AltitudeAgl { get; }
        event System.Action Crashed;
        event System.Action Landed;
    }
}
