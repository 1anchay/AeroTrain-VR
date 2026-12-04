namespace AeroTrain
{
    public interface IFlightModel
    {
        FlightState State { get; }
        FlightState Step(double seconds, FlightInput input);
        void Reset();
    }

    public readonly struct FlightInput
    {
        public readonly double Throttle, Roll, Pitch, Yaw;

        public FlightInput(double throttle, double roll, double pitch, double yaw)
        {
            Throttle = double.IsFinite(throttle) ? System.Math.Clamp(throttle, -1, 1) : 0;
            Roll = double.IsFinite(roll) ? System.Math.Clamp(roll, -1, 1) : 0;
            Pitch = double.IsFinite(pitch) ? System.Math.Clamp(pitch, -1, 1) : 0;
            Yaw = double.IsFinite(yaw) ? System.Math.Clamp(yaw, -1, 1) : 0;
        }
    }

    [System.Serializable]
    public struct FlightState
    {
        public double x, y, z, roll, pitch, yaw, vx, vy, vz;
        public bool boundaryContact;
        public readonly bool Moving => vx * vx + vy * vy + vz * vz > .0025;
        public readonly bool Airborne => y > .005;
    }
}
