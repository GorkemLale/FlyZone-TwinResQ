using UnityEngine;

namespace FlyZone.Core
{
    internal sealed class WaypointPath
    {
        readonly Vector3[] _points;
        readonly float[] _pauses;
        int _next = 1;
        float _wait;

        public Vector3 Position { get; private set; }
        public Vector3 Velocity { get; private set; }
        public bool Complete => _points.Length > 0 && _next >= _points.Length;

        // World-space waypoints, with a flat ground plane at y = 0.
        public float AltitudeAgl => Mathf.Max(0f, Position.y);

        /// <param name="pauses">Optional seconds to wait at each waypoint, by index; missing entries mean no wait.</param>
        public WaypointPath(Vector3[] points, Vector3 fallbackPosition, float[] pauses = null)
        {
            _points = points;
            _pauses = pauses ?? System.Array.Empty<float>();
            Position = points.Length == 0 ? fallbackPosition : points[0];
            _wait = points.Length == 0 ? 0f : PauseAt(0);
        }

        float PauseAt(int index) => index < _pauses.Length ? Mathf.Max(0f, _pauses[index]) : 0f;

        public void Advance(float deltaTime, float speed)
        {
            float time = Mathf.Max(0f, deltaTime);
            speed = Mathf.Max(0f, speed);
            Velocity = Vector3.zero;

            // Carry unused time through corners and pauses, and skip coincident points.
            while (true)
            {
                if (_wait > 0f)
                {
                    float used = Mathf.Min(time, _wait);
                    _wait -= used;
                    time -= used;
                    if (_wait > 0f) return;
                }

                if (_next >= _points.Length) return;

                Vector3 offset = _points[_next] - Position;
                float distance = offset.magnitude;
                float reach = time * speed;
                if (distance > reach)
                {
                    Vector3 direction = offset / distance;
                    Position += direction * reach;
                    Velocity = direction * speed;
                    return;
                }

                time = speed > 0f ? time - distance / speed : time;
                Position = _points[_next];
                _wait = PauseAt(_next++);
            }
        }
    }
}
