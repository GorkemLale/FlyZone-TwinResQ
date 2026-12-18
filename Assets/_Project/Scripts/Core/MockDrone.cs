using System;
using UnityEngine;

namespace FlyZone.Core
{
    public sealed class MockDrone : MonoBehaviour, IDroneTelemetry
    {
        const float LandingHeight = 0.05f;

        [SerializeField, Tooltip("World positions in metres. Ground is at Y = 0.")]
        Vector3[] _waypoints = Array.Empty<Vector3>();
        [SerializeField, Min(0f), Tooltip("Speed in metres per second.")]
        float _speed = 1f;

        WaypointPath _path;
        bool _finished;

        public Vector3 Position => transform.position;
        public Vector3 Velocity => _finished || _path == null ? Vector3.zero : _path.Velocity;
        public Quaternion Attitude => transform.rotation;
        public float AltitudeAgl => _path?.AltitudeAgl ?? Mathf.Max(0f, Position.y);
        public event Action Crashed;
        public event Action Landed;

        void Awake() => StartPath(_waypoints, _speed);

        internal void StartPath(Vector3[] waypoints, float speed)
        {
            _path = new WaypointPath(waypoints, Position);
            _speed = speed;
            _finished = false;
            transform.position = _path.Position;
        }

        void FixedUpdate() => Advance(Time.fixedDeltaTime);

        internal void Advance(float deltaTime)
        {
            if (_finished) return;

            _path.Advance(deltaTime, _speed);
            transform.position = _path.Position;
            if (_path.Complete && AltitudeAgl <= LandingHeight)
                TriggerLanding();
        }

        public void TriggerCrash() => Finish(Crashed);
        public void TriggerLanding() => Finish(Landed);

        // A flight has one outcome, even if a listener triggers another event.
        void Finish(Action outcome)
        {
            if (_finished) return;

            _finished = true;
            outcome?.Invoke();
        }
    }
}
