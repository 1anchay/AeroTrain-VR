using UnityEngine;
using UnityEngine.UI;

namespace AeroTrain
{
    public sealed class OperatorStation : MonoBehaviour
    {
        public RawImage monitor;
        public Text battery, task;
        public void Display(RenderTexture feed, BatteryReading reading, string instruction)
        {
            if (monitor != null)
            {
                monitor.texture = feed;
                monitor.color = feed != null ? Color.white : new Color(.04f, .10f, .16f);
            }
            if (battery != null) battery.text = $"{reading.chargePercent:F0}%\n{reading.volts:F1} В";
            if (task != null) task.text = instruction;
        }
    }
}
