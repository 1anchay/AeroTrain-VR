using System;

namespace AeroTrain
{
    public sealed class TrainingFlightModel : IFlightModel
    {
        public const string Version = "training-motion-1";
        public const double StepSeconds = .02;
        public const double MinX = -2.5, MaxX = 3.6, MinZ = -1.5, MaxZ = 5.2, Ceiling = 3.5;
        const double HorizontalSpeed = 2.4, VerticalSpeed = 1.2, YawRate = 80, Response = .35;

        public FlightState State { get; private set; }

        public FlightState Step(double seconds, FlightInput input)
        {
            if (!double.IsFinite(seconds) || Math.Abs(seconds - StepSeconds) > 1e-9)
                throw new ArgumentOutOfRangeException(nameof(seconds), "The model uses a fixed 20 ms step.");
            var s = State;
            double up = Axis(input.Throttle), right = Axis(input.Roll), forward = Axis(input.Pitch);
            double turn = Axis(input.Yaw);
            s.yaw = (s.yaw + turn * YawRate * seconds + 360) % 360;
            double angle = s.yaw * Math.PI / 180;
            double gain = 1 - Math.Exp(-seconds / Response);
            double length = Math.Max(1, Math.Sqrt(right * right + forward * forward));
            bool canTranslate = s.Airborne || up > 0;
            double targetX = canTranslate ? HorizontalSpeed * (right * Math.Cos(angle) + forward * Math.Sin(angle)) / length : 0;
            double targetZ = canTranslate ? HorizontalSpeed * (forward * Math.Cos(angle) - right * Math.Sin(angle)) / length : 0;
            s.vx += (targetX - s.vx) * gain;
            s.vz += (targetZ - s.vz) * gain;
            s.vy += (up * VerticalSpeed - s.vy) * gain;
            s.pitch += ((canTranslate ? forward * 12 : 0) - s.pitch) * gain;
            s.roll += ((canTranslate ? -right * 12 : 0) - s.roll) * gain;
            s.boundaryContact = false;
            if (!canTranslate) s.vx = s.vz = 0;
            s.x = Integrate(s.x, ref s.vx, MinX, MaxX, ref s.boundaryContact);
            s.z = Integrate(s.z, ref s.vz, MinZ, MaxZ, ref s.boundaryContact);
            bool verticalBoundary = false;
            s.y = Integrate(s.y, ref s.vy, 0, Ceiling, ref verticalBoundary);
            s.boundaryContact |= verticalBoundary && s.y >= Ceiling;
            State = s;
            return s;
        }

        public void Reset() => State = default;

        static double Axis(double value) => double.IsFinite(value) ? Math.Clamp(value, -1, 1) : 0;

        static double Integrate(double position, ref double speed, double low, double high, ref bool hit)
        {
            double next = position + speed * StepSeconds;
            if (next >= low && next <= high) return next;
            speed = 0;
            hit = true;
            return Math.Clamp(next, low, high);
        }
    }
}
