using UnityEngine;

namespace FlyZone.Core
{
    internal sealed class WaypointPath
    {
        readonly Vector3[] _points;
        int _next = 1;

        public Vector3 Position { get; private set; }
        public Vector3 Velocity { get; private set; }
        public bool Complete => _points.Length > 0 && _next >= _points.Length;

        // World-space waypoints, with a flat ground plane at y = 0.
        public float AltitudeAgl => Mathf.Max(0f, Position.y);

        public WaypointPath(Vector3[] points, Vector3 fallbackPosition)
        {
            _points = points;
            Position = points.Length == 0 ? fallbackPosition : points[0];
        }

        public void Advance(float deltaTime, float speed)
        {
            float remaining = Mathf.Max(0f, deltaTime) * Mathf.Max(0f, speed);
            Velocity = Vector3.zero;

            // Carry unused distance through corners and skip coincident points.
            while (_next < _points.Length)
            {
                Vector3 offset = _points[_next] - Position;
                float distance = offset.magnitude;
                if (distance > remaining)
                {
                    Vector3 direction = offset / distance;
                    Position += direction * remaining;
                    Velocity = direction * Mathf.Max(0f, speed);
                    return;
                }

                remaining -= distance;
                Position = _points[_next++];
            }
        }
    }
}
