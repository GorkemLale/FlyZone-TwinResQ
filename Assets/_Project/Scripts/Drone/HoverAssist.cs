using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// The hover assist (G) as a whole, plain C#: let go of everything and the drone stays where it is. It joins the hold
    /// on the height (<see cref="AltitudeHold"/>), the hold on the place (<see cref="PositionHold"/>) and the gentle start
    /// of W and S.
    /// </summary>
    public sealed class HoverAssist
    {
        private readonly AltitudeHold height = new AltitudeHold();
        private readonly PositionHold place = new PositionHold();
        private float heldFor, lastKey;

        /// <summary>The height being held (m), or null while it changes.</summary>
        public float? TargetAltitude => height.TargetAltitude;

        /// <summary>The place being held (world x and z, m), or null while the drone moves or stands.</summary>
        public Vector2? TargetPlace => place.Target;

        /// <summary>The climb command in use, in [-1, 1]: a key's gentle start included.</summary>
        public float Climb { get; private set; }

        /// <summary>The drone stands on the ground with its motors idling, until the pilot climbs.</summary>
        public bool Landed => height.Landed;

        public void Reset()
        {
            height.Reset();
            place.Reset();
            heldFor = lastKey = Climb = 0f;
        }

        /// <param name="pilot">The pilot's sticks, already in the controller's signs (<see cref="PilotMapping"/>).</param>
        /// <param name="climb">Climb command in [-1, 1].</param>
        /// <param name="fromKeys">The climb command comes from W and S, not from a stick.</param>
        /// <param name="clearance">Height above what is below the drone (m).</param>
        /// <returns>What the attitude controller gets instead of the pilot's sticks.</returns>
        public PilotCommand Step(PilotCommand pilot, float climb, bool fromKeys, Vector3 position, Vector3 velocity,
            Quaternion attitude, float clearance, bool onGround, float dt, DroneConfig config)
        {
            if (fromKeys) climb = Ramp(climb, onGround, dt, config);
            Climb = climb;
            float throttle = height.Step(climb, position.y, velocity.y, (attitude * Vector3.up).y, dt, config, clearance, onGround);
            if (height.Landed)
            {
                // Standing on the ground: nothing to lean against, and an arrow key must not tip the drone over.
                place.Reset();
                return new PilotCommand(throttle, 0f, 0f, 0f, pilot.Armed);
            }

            if (pilot.Roll != 0f || pilot.Pitch != 0f)
            {
                place.Release();
                return new PilotCommand(throttle, pilot.Roll, pilot.Pitch, pilot.Yaw, pilot.Armed);
            }

            var (roll, pitch) = place.Step(position, velocity, attitude, dt, config);
            return new PilotCommand(throttle, roll, pitch, pilot.Yaw, pilot.Armed);
        }

        // A key is all or nothing: a tap asks for a little, and a key that stays down grows to the full rate.
        private float Ramp(float key, bool onGround, float dt, DroneConfig config)
        {
            if (key * lastKey <= 0f) heldFor = 0f;
            lastKey = key;
            // On the ground S means "land": it counts in full at once.
            if (key == 0f || onGround && key < 0f) return key;
            float share = Mathf.Lerp(config.AltHoldKeyStart, 1f, heldFor / Mathf.Max(0.01f, config.AltHoldKeyRampSeconds));
            heldFor += dt;
            return key * share;
        }
    }
}
