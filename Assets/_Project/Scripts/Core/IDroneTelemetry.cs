using UnityEngine;

namespace FlyZone.Core
{
    public interface IDroneTelemetry
    {
        Vector3 Position { get; }
        Vector3 Velocity { get; }
        Quaternion Attitude { get; }
        float AltitudeAgl { get; }

        /// <summary>
        /// True while the drone touches the ground or whatever it stands on. Being low is not enough: a drone in a low
        /// hover says false. A drone that cannot sense contact always says false; then only <see cref="Landed"/> ends a landing.
        /// </summary>
        bool OnGround { get; }
        event System.Action Crashed;
        event System.Action Landed;
    }
}
