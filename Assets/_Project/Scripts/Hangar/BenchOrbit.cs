using UnityEngine;

namespace FlyZone.Hangar.Cameras
{
    /// <summary>
    /// Plain orbit-and-zoom maths for the bench view camera: smooth damped yaw, pitch and distance around a pivot,
    /// clamped so the camera never enters the drone, drops below the bench top or clips outside the garage.
    /// </summary>
    public sealed class BenchOrbit
    {
        readonly float defaultOffsetX, defaultOffsetY;
        readonly Bounds? roomBounds;

        public Vector3 Pivot { get; }
        public float DefaultYaw { get; }
        public float DefaultPitch { get; }
        public float DefaultDistance { get; }

        public float MinDistance { get; private set; }
        public float MaxDistance { get; }
        public float MinPitch { get; }
        public float MaxPitch { get; }
        public float MinHeight { get; }
        public float Damping { get; }

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public float Distance { get; private set; }

        public float TargetYaw { get; private set; }
        public float TargetPitch { get; private set; }
        public float TargetDistance { get; private set; }

        public Vector3 Position { get; private set; }
        public Quaternion Rotation { get; private set; }

        public bool IsAtDefault =>
            Mathf.Abs(Mathf.DeltaAngle(Yaw, DefaultYaw)) < .01f &&
            Mathf.Abs(Pitch - DefaultPitch) < .01f &&
            Mathf.Abs(Distance - DefaultDistance) < .001f &&
            Mathf.Abs(Mathf.DeltaAngle(TargetYaw, DefaultYaw)) < .01f &&
            Mathf.Abs(TargetPitch - DefaultPitch) < .01f &&
            Mathf.Abs(TargetDistance - DefaultDistance) < .001f;

        public BenchOrbit(Vector3 pivot, Vector3 defaultPosition, Quaternion defaultRotation,
            float minDistance = .5f, float maxDistance = 2.8f,
            float minPitch = -5f, float maxPitch = 78f,
            float minHeight = .83f, float damping = 12f,
            Bounds? roomBounds = null)
        {
            Pivot = pivot;
            MinDistance = Mathf.Max(.05f, minDistance);
            MaxDistance = Mathf.Max(MinDistance, maxDistance);
            MaxPitch = Mathf.Clamp(maxPitch, -85f, 89f);
            MinPitch = Mathf.Clamp(minPitch, -85f, MaxPitch);
            MinHeight = minHeight;
            Damping = Mathf.Max(.01f, damping);
            this.roomBounds = roomBounds;

            Vector3 forward = defaultRotation * Vector3.forward;
            Vector3 right = defaultRotation * Vector3.right;
            Vector3 up = defaultRotation * Vector3.up;
            DefaultYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            DefaultPitch = Mathf.Asin(Mathf.Clamp(-forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            DefaultDistance = Mathf.Clamp(Vector3.Dot(pivot - defaultPosition, forward), MinDistance, MaxDistance);

            // Framing offset in camera space (keeps the drone clear of the left bench panel and shelves above).
            Vector3 residual = defaultPosition - (pivot - forward * DefaultDistance);
            defaultOffsetX = Vector3.Dot(residual, right);
            defaultOffsetY = Vector3.Dot(residual, up);

            SnapToDefault();
        }

        /// <summary>Orbits the target view by yaw and pitch deltas in degrees.</summary>
        public void Orbit(float deltaYawDegrees, float deltaPitchDegrees)
        {
            TargetYaw += deltaYawDegrees;
            TargetPitch = ClampPitch(TargetPitch + deltaPitchDegrees, TargetDistance);
        }

        /// <summary>Changes target distance by an additive delta in metres (negative zooms in, positive zooms out).</summary>
        public void Zoom(float deltaDistance)
        {
            TargetDistance = Mathf.Clamp(TargetDistance + deltaDistance, MinDistance, MaxDistance);
            TargetPitch = ClampPitch(TargetPitch, TargetDistance);
        }

        /// <summary>Zooms multiplicatively in steps (positive zooms in, negative zooms out).</summary>
        public void ZoomSteps(float steps, float stepFactor = 1.16f)
        {
            float factor = Mathf.Pow(Mathf.Max(1.01f, stepFactor), -steps);
            TargetDistance = Mathf.Clamp(TargetDistance * factor, MinDistance, MaxDistance);
            TargetPitch = ClampPitch(TargetPitch, TargetDistance);
        }

        /// <summary>Updates the minimum safe distance from the pivot (e.g. when a larger frame or propellers are mounted).</summary>
        public void SetMinDistance(float minDistance)
        {
            MinDistance = Mathf.Clamp(minDistance, .05f, MaxDistance);
            TargetDistance = Mathf.Clamp(TargetDistance, MinDistance, MaxDistance);
            Distance = Mathf.Clamp(Distance, MinDistance, MaxDistance);
            TargetPitch = ClampPitch(TargetPitch, TargetDistance);
            Pitch = ClampPitch(Pitch, Distance);
            Evaluate();
        }

        /// <summary>Smoothly returns to the default view along the shortest yaw arc.</summary>
        public void Reset()
        {
            Yaw = DefaultYaw + Mathf.DeltaAngle(DefaultYaw, Yaw);
            TargetYaw = DefaultYaw;
            TargetDistance = Mathf.Clamp(DefaultDistance, MinDistance, MaxDistance);
            TargetPitch = ClampPitch(DefaultPitch, TargetDistance);
        }

        /// <summary>Immediately sets both current and target pose to the default view.</summary>
        public void SnapToDefault()
        {
            Yaw = TargetYaw = DefaultYaw;
            Distance = TargetDistance = Mathf.Clamp(DefaultDistance, MinDistance, MaxDistance);
            Pitch = TargetPitch = ClampPitch(DefaultPitch, Distance);
            Evaluate();
        }

        /// <summary>Advances the damped pose by <paramref name="deltaTime"/> seconds.</summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime > 0f)
            {
                float k = 1f - Mathf.Exp(-Damping * deltaTime);
                Yaw = Mathf.Lerp(Yaw, TargetYaw, k);
                Distance = Mathf.Lerp(Distance, TargetDistance, k);
                Pitch = ClampPitch(Mathf.Lerp(Pitch, TargetPitch, k), Distance);
            }
            Evaluate();
        }

        float ClampPitch(float pitch, float distance)
        {
            float d = Mathf.Max(.01f, distance);
            float floorSin = Mathf.Clamp((MinHeight - Pivot.y) / d, -1f, 1f);
            float floorPitch = Mathf.Asin(floorSin) * Mathf.Rad2Deg;
            float low = Mathf.Clamp(Mathf.Max(MinPitch, floorPitch), MinPitch, MaxPitch);
            return Mathf.Clamp(pitch, low, MaxPitch);
        }

        void Evaluate()
        {
            Rotation = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 forward = Rotation * Vector3.forward;
            Vector3 right = Rotation * Vector3.right;
            Vector3 up = Rotation * Vector3.up;

            float scaleX = DefaultDistance > 1e-4f ? Distance / DefaultDistance : 0f;
            float scaleY = DefaultDistance > MinDistance
                ? Mathf.Clamp01((Distance - MinDistance) / (DefaultDistance - MinDistance))
                : 0f;
            Vector3 pos = Pivot - forward * Distance + right * (defaultOffsetX * scaleX) + up * (defaultOffsetY * scaleY);

            if (roomBounds is Bounds room)
            {
                Vector3 ray = pos - Pivot;
                float t = 1f;
                t = ClipAxis(t, Pivot.x, ray.x, room.min.x, room.max.x);
                t = ClipAxis(t, Pivot.z, ray.z, room.min.z, room.max.z);
                if (ray.y > 1e-5f && pos.y > room.max.y)
                    t = Mathf.Min(t, Mathf.Max(0f, (room.max.y - Pivot.y) / ray.y));
                float length = ray.magnitude;
                if (t < 1f && length > 1e-4f)
                {
                    float minT = Mathf.Min(1f, MinDistance / length);
                    pos = Pivot + ray * Mathf.Max(t, minT);
                }
            }

            if (pos.y < MinHeight) pos.y = MinHeight;
            Position = pos;
        }

        static float ClipAxis(float t, float origin, float delta, float min, float max)
        {
            if (delta > 1e-5f && origin + delta > max)
                t = Mathf.Min(t, Mathf.Max(0f, (max - origin) / delta));
            else if (delta < -1e-5f && origin + delta < min)
                t = Mathf.Min(t, Mathf.Max(0f, (min - origin) / delta));
            return t;
        }
    }
}
