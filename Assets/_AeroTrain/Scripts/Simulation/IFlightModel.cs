namespace AeroTrain
{
    public interface IFlightModel
    {
        FlightState Step(double seconds, FlightInput input);
    }

    public readonly struct FlightInput
    {
        public readonly double Throttle, Roll, Pitch, Yaw;

        public FlightInput(double throttle, double roll, double pitch, double yaw)
        {
            Throttle = throttle;
            Roll = roll;
            Pitch = pitch;
            Yaw = yaw;
        }
    }

    public readonly struct FlightState
    {
        public readonly double X, Y, Z, Roll, Pitch, Yaw;

        public FlightState(double x, double y, double z, double roll, double pitch, double yaw)
        {
            X = x;
            Y = y;
            Z = z;
            Roll = roll;
            Pitch = pitch;
            Yaw = yaw;
        }
    }
}
