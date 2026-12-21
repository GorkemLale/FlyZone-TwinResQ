using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>Square field centred on the pad at world origin. The ground handles the lower limit.</summary>
    internal readonly struct FlightArea
    {
        // Signed distances to the nearest face on each axis. Negative means outside.
        private readonly Vector3 clearance;
        private readonly Vector3 position;
        private readonly DroneConfig config;

        public FlightArea(Vector3 position, DroneConfig config)
        {
            this.config = config;
            this.position = position;
            clearance = new Vector3(config.FieldHalfExtent - Mathf.Abs(position.x),
                config.FlightCeiling - position.y, config.FieldHalfExtent - Mathf.Abs(position.z));
        }

        public bool NearEdge => Mathf.Min(clearance.x, clearance.z) <= config.FenceWarningDistance;
        public bool NearCeiling => clearance.y <= config.FenceWarningDistance;
        public bool NeedsReset => Mathf.Min(clearance.y, Mathf.Min(clearance.x, clearance.z)) <= -config.FenceResetDistance;

        /// <summary>Ease outward speed toward zero at each face and back inward beyond it. Leave escape and
        /// tangential motion alone, including when approaching two faces at a corner.</summary>
        public Vector3 Assist(Vector3 velocity, float dt)
        {
            float x = Mathf.Sign(position.x);
            float z = Mathf.Sign(position.z);
            return new Vector3(x * Limit(x * velocity.x, clearance.x, dt),
                Limit(velocity.y, clearance.y, dt), z * Limit(z * velocity.z, clearance.z, dt));
        }

        private float Limit(float outwardSpeed, float remaining, float dt)
        {
            if (remaining > config.FenceWarningDistance) return outwardSpeed;
            float limit = remaining * config.FenceSpeedGain;
            return outwardSpeed <= limit ? outwardSpeed : Mathf.MoveTowards(outwardSpeed, limit, config.FenceBraking * dt);
        }
    }
}
