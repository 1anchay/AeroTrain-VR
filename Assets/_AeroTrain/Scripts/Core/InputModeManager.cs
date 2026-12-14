using System;
using System.Linq;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;

namespace AeroTrain
{
    public enum OperatorMode { Desktop, Vr }

    public static class InputModeManager
    {
        const string Preference = "AeroTrain.InputMode";
        public static OperatorMode Active { get; private set; }
        public static bool Resolved { get; private set; }
        public static string Notice { get; private set; }
        public static bool IsQa => Application.isEditor || QaRequested;
        public static bool QaRequested => HasArgument("--qa");
        public static bool IsDisplayRunning => Manager?.activeLoader?.GetLoadedSubsystem<XRDisplaySubsystem>()?.running == true;
        static XRManagerSettings Manager => XRGeneralSettings.Instance?.Manager;
        static bool HasArgument(string value) => Environment.GetCommandLineArgs().Contains(value);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Active = OperatorMode.Desktop;
            Resolved = false;
            Notice = null;
        }

        public static bool Restore()
        {
            if (Resolved) return true;
            if (HasArgument("--desktop")) return Select(OperatorMode.Desktop, false);
            if (HasArgument("--vr")) { Select(OperatorMode.Vr, false); return true; }
            if (HasArgument("--choose") || !PlayerPrefs.HasKey(Preference)) return false;
            Select(PlayerPrefs.GetInt(Preference) == 1 ? OperatorMode.Vr : OperatorMode.Desktop, false);
            return true;
        }

        public static bool Select(OperatorMode requested, bool remember = true)
        {
            bool available = requested == OperatorMode.Desktop || TryStartXr();
            Active = available ? requested : OperatorMode.Desktop;
            if (Active == OperatorMode.Desktop) StopXr();
            Notice = available ? null : "OpenXR: активная гарнитура недоступна. Продолжайте на компьютере.";
            Resolved = true;
            if (remember)
            {
                PlayerPrefs.SetInt(Preference, Active == OperatorMode.Vr ? 1 : 0);
                PlayerPrefs.Save();
            }
            return available;
        }

        static bool TryStartXr()
        {
            var manager = Manager;
            if (manager == null) return false;
            try
            {
                if (IsDisplayRunning) return true;
                if (!manager.isInitializationComplete) manager.InitializeLoaderSync();
                if (manager.activeLoader == null) return false;
                manager.StartSubsystems();
                return IsDisplayRunning;
            }
            catch (Exception error)
            {
                Debug.LogWarning("OpenXR: " + error.Message);
                return false;
            }
        }

        static void StopXr()
        {
            var manager = Manager;
            if (manager == null || !manager.isInitializationComplete) return;
            if (manager.activeLoader != null) manager.StopSubsystems();
            manager.DeinitializeLoader();
        }
    }
}
