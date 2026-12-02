using UnityEngine;

namespace AeroTrain
{
    internal sealed class DroneCameraGimbal
    {
        readonly Transform mount, craft;
        readonly DroneDamageSystem damage;
        public float Pitch { get; private set; } = 12;

        public DroneCameraGimbal(Transform mount, Transform craft, DroneDamageSystem damage)
        {
            this.mount = mount;
            this.craft = craft;
            this.damage = damage;
        }

        public void Aim(float degrees) => Pitch = Mathf.Clamp(Pitch + degrees, -7, 85);

        public void Render(float delta, float clock)
        {
            float health = Mathf.Min(damage[DroneDamageSystem.Camera], damage[DroneDamageSystem.Stabilizer]);
            Quaternion hullAim = craft.rotation * Quaternion.Euler(Pitch, 0, 0);
            Quaternion levelAim = Quaternion.Euler(Pitch, craft.eulerAngles.y, 0);
            Quaternion stabilized = Quaternion.RotateTowards(hullAim, levelAim, 53 * health);
            float shake = Mathf.Min(2.2f, (1 - health) * 1.5f + (1 - damage.Lift) * 2.0f);
            stabilized *= Quaternion.Euler(Mathf.Sin(clock * 29) * shake, 0, Mathf.Cos(clock * 37) * shake * .6f);
            mount.rotation = Quaternion.Slerp(mount.rotation, stabilized, 1 - Mathf.Exp(-16 * delta));
        }
    }
}
