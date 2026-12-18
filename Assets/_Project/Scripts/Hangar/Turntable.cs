using System;
using UnityEngine;

namespace FlyZone.Hangar.Stands
{
    [Serializable]
    public sealed class TurntableSettings
    {
        [Min(0)] public float degreesPerSecond = 45;
        [Min(0)] public float easeInSeconds = .4f;
    }

    public static class TurntableMotion
    {
        // Integrate a linear speed ramp, including frames crossing the end of the ramp.
        public static float Step(TurntableSettings settings, float elapsed, float deltaTime)
        {
            float ramp = settings.easeInSeconds;
            float SecondsAtFullSpeed(float t) =>
                t < ramp ? t * t / (2 * ramp) : t - ramp / 2;

            return settings.degreesPerSecond * (elapsed >= ramp ? deltaTime :
                SecondsAtFullSpeed(elapsed + deltaTime) - SecondsAtFullSpeed(elapsed));
        }
    }

    public sealed class Turntable : MonoBehaviour
    {
        [SerializeField] TurntableSettings settings = new TurntableSettings();
        float elapsed;

        void OnEnable() => elapsed = 0;

        void Update()
        {
            transform.Rotate(Vector3.up, TurntableMotion.Step(settings, elapsed, Time.deltaTime));
            elapsed += Time.deltaTime;
        }
    }
}
