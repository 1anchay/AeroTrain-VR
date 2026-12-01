using System.Collections.Generic;
using UnityEngine;

namespace AeroTrain
{
    public sealed class WorldAudio : MonoBehaviour
    {
        readonly List<AudioSource> loops = new();
        readonly List<(AudioSource source, float gain)> ambience = new();
        AudioSource signal, motor;
        AudioClip alert, confirm;
        int warnings;

        public void Setup(Transform aircraft, EnvironmentProfile profile)
        {
            AddAmbience(transform, "Wind", profile?.wind ?? .19f);
            AddAmbience(transform, "Birds", profile?.birds ?? .09f);
            var warehouse = GameObject.Find("Склад приёмки");
            var hangar = GameObject.Find("Ангар обслуживания");
            AddAmbience((warehouse != null ? warehouse : hangar)?.transform, warehouse != null ? "IndustrialYard" : "Motor",
                warehouse != null ? profile?.industry ?? .15f : .065f, spatial: true, pitch: warehouse != null ? 1 : .60f);
            AddAmbience(GameObject.Find("Погрузчик у перрона")?.transform, "Equipment", .035f, spatial: true);
            motor = Loop(aircraft, "Motor", 0, true);
            signal = gameObject.AddComponent<AudioSource>();
            signal.playOnAwake = false;
            alert = Clip("Alert");
            confirm = Clip("Confirm");
        }

        public void Display(TrainingSession session, float delta)
        {
            if (session.Warnings > warnings) Play(alert, .30f);
            warnings = session.Warnings;
            bool running = session.Phase == SessionPhase.Running && session.HasFlight;
            float gain = running ? session.Flight.Airborne ? .26f : .065f : 0;
            foreach (var (source, baseGain) in ambience)
                source.volume = Mathf.MoveTowards(source.volume, baseGain * OperatorPreferences.AmbienceVolume, delta * .35f);
            if (motor == null) return;
            gain *= OperatorPreferences.AircraftVolume;
            motor.volume = Mathf.MoveTowards(motor.volume, gain, delta * .8f);
            motor.pitch = Mathf.MoveTowards(motor.pitch, session.Flight.Airborne ? 1.35f : .82f, delta * 1.5f);
        }

        public void Confirm() => Play(confirm, .21f);
        public void Reject() => Play(alert, .18f);

        public void StopAudio()
        {
            foreach (var source in loops)
                if (source != null) source.Stop();
            if (signal != null) signal.Stop();
        }

        void Play(AudioClip clip, float volume)
        {
            if (clip != null && signal != null) signal.PlayOneShot(clip, volume * OperatorPreferences.InterfaceVolume);
        }

        void AddAmbience(Transform parent, string clip, float gain, bool spatial = false, float pitch = 1)
        {
            var source = Loop(parent, clip, 0, spatial);
            if (source == null) return;
            source.pitch = pitch;
            ambience.Add((source, gain));
        }

        AudioSource Loop(Transform parent, string name, float volume, bool spatial)
        {
            if (parent == null) return null;
            var clip = Clip(name);
            if (clip == null) return null;
            var emitter = new GameObject(name + " audio");
            emitter.transform.SetParent(parent, false);
            var source = emitter.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.volume = volume;
            source.spatialBlend = spatial ? 1 : 0;
            source.minDistance = name == "IndustrialYard" ? 17 : 1.2f;
            source.maxDistance = name == "IndustrialYard" ? 58 : 18;
            source.dopplerLevel = 0;
            loops.Add(source);
            source.Play();
            return source;
        }

        static AudioClip Clip(string id) => Resources.Load<AudioClip>("WorldAudio/" + id);
    }
}
