using System;
using UnityEngine;

namespace AeroTrain
{
    internal enum PilotingGoal { Arm, Lift, Hover, Zone, Turn, Gate, Orbit, Frame, Follow, Land }
    internal readonly struct FlightObservation
    {
        public readonly Vector3 Position;
        public readonly float Yaw, Height, Speed;
        public readonly bool Motors, Landed, Visible, Capture;
        public FlightObservation(Vector3 position, float yaw, float height, float speed,
            bool motors, bool landed, bool visible, bool capture)
        {
            Position = position; Yaw = yaw; Height = height; Speed = speed;
            Motors = motors; Landed = landed; Visible = visible; Capture = capture;
        }
    }

    internal sealed class PilotingMission
    {
        readonly PilotingGoal[] steps;
        readonly Vector3 home, target;
        readonly Vector3[] route;
        Vector3 previous;
        float yawAtStart, hold;
        bool observed;
        public int Index { get; private set; }
        public int Progress { get; private set; }
        public int Count => steps.Length;
        public bool Finished => Count > 0 && Index == Count;
        public PilotingGoal? Current => Index < Count ? steps[Index] : null;
        public Vector3 Target => target;
        public Vector3 Focus => Current switch
        {
            PilotingGoal.Land => home,
            PilotingGoal.Zone or PilotingGoal.Gate or PilotingGoal.Orbit or PilotingGoal.Frame => route[Mathf.Min(Progress, route.Length - 1)],
            _ => home
        };
        public string Hint => Current switch
        {
            PilotingGoal.Arm => "Запустите двигатели · G или кнопка на пульте",
            PilotingGoal.Lift => "Наберите высоту 2 м · R или левый стик вверх",
            PilotingGoal.Hover => "Удержите положение 2 секунды",
            PilotingGoal.Zone => $"Долетите до метки {Progress + 1}/{route.Length}",
            PilotingGoal.Turn => "Поверните дрон минимум на 70° · Q / E",
            PilotingGoal.Gate => $"Пройдите створ {Progress + 1}/{route.Length} по направлению маршрута",
            PilotingGoal.Orbit => $"Облетите объект. Сторона {Progress + 1}/{route.Length} · объект в бортовом кадре",
            PilotingGoal.Frame => "Подлетите к метке, наведите бортовую камеру на объект и сделайте снимок · X",
            PilotingGoal.Follow => $"Удерживайте машину в бортовом кадре с дистанции 3–12 м · {hold:F0}/12 с",
            PilotingGoal.Land => "Вернитесь к посадочной метке и мягко снизитесь · F",
            _ => "Свободный полёт"
        };

        public PilotingMission(PilotingGoal[] steps, Vector3 home, Vector3 target, Vector3[] route)
        { this.steps = steps; this.home = home; this.target = target; this.route = route; }

        public void Observe(FlightObservation sample, float dt, Vector3 followTarget)
        {
            if (!observed) { previous = sample.Position; yawAtStart = sample.Yaw; observed = true; }
            bool advance = Current switch
            {
                PilotingGoal.Arm => sample.Motors,
                PilotingGoal.Lift => sample.Height >= 2,
                PilotingGoal.Hover => Hold(sample.Height > 1 && sample.Speed < .55f, dt) >= 2,
                PilotingGoal.Zone => Visit(Vector3.Distance(sample.Position, Focus) < 1.7f),
                PilotingGoal.Turn => Mathf.Abs(Mathf.DeltaAngle(yawAtStart, sample.Yaw)) >= 70,
                PilotingGoal.Gate => Visit(Crosses(previous, sample.Position, Focus)),
                PilotingGoal.Orbit => Visit(sample.Visible && Vector3.Distance(sample.Position, Focus) < 3.8f),
                PilotingGoal.Frame => sample.Capture && sample.Visible && Vector3.Distance(sample.Position, Focus) < 3,
                PilotingGoal.Follow => Hold(sample.Visible && sample.Height > 1 && Vector3.Distance(sample.Position, followTarget) is > 3 and < 12, dt) >= 12,
                PilotingGoal.Land => sample.Landed && Vector2.Distance(new Vector2(sample.Position.x, sample.Position.z), new Vector2(home.x, home.z)) < 1.8f,
                _ => false
            };
            previous = sample.Position;
            if (!advance) return;
            Index++;
            Progress = 0;
            hold = 0;
            yawAtStart = sample.Yaw;
        }

        float Hold(bool condition, float dt)
        {
            hold = condition ? hold + dt : 0;
            return hold;
        }

        bool Visit(bool inside)
        {
            if (inside) Progress++;
            return Progress == route.Length;
        }

        internal static bool Crosses(Vector3 previous, Vector3 next, Vector3 gate)
        {
            if (previous.z >= gate.z || next.z < gate.z) return false;
            Vector3 crossing = Vector3.Lerp(previous, next, (gate.z - previous.z) / (next.z - previous.z));
            return Mathf.Abs(crossing.x - gate.x) < 1.35f && Mathf.Abs(crossing.y - gate.y) < 1.05f;
        }
    }
}
