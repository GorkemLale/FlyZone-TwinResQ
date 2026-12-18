using UnityEngine;

namespace FlyZone.Drone
{
    public sealed class Pid
    {
        private float integral;
        private float? previousMeasurement;

        // Supply gains per step so Inspector edits don't discard controller history.
        public float Step(float setpoint, float measurement, float dt, PidGains gains, float outputLimit)
        {
            if (dt <= 0f) throw new System.ArgumentOutOfRangeException(nameof(dt));

            float error = setpoint - measurement;
            integral = Mathf.Clamp(integral + gains.ki * error * dt, -gains.maxIntegral, gains.maxIntegral);
            float slope = (measurement - (previousMeasurement ?? measurement)) / dt;
            previousMeasurement = measurement;
            return Mathf.Clamp(gains.kp * error + integral - gains.kd * slope, -outputLimit, outputLimit);
        }

        public void Reset()
        {
            integral = 0f;
            previousMeasurement = null;
        }
    }
}
