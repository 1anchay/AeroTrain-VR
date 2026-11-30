using System.Collections.Generic;
using UnityEngine;

namespace AeroTrain
{
    public sealed class WorldAudio : MonoBehaviour
    {
        readonly List<AudioSource> loops = new();
        AudioSource signal, motor;
        AudioClip alert, confirm;
        int warnings;

        public void Setup(Transform aircraft)
        {
            Loop(transform, "Wind", .19f, false);
            Loop(transform, "Birds", .09f, false);
            var hangar = GameObject.Find("Ангар обслуживания");
            var equipment = Loop(hangar?.transform, "Motor", .065f, true);
            if (equipment != null) equipment.pitch = .6f;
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
            if (motor == null) return;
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
            if (clip != null && signal != null) signal.PlayOneShot(clip, volume);
        }

        AudioSource Loop(Transform parent, string name, float volume, bool spatial)
        {
            var clip = Clip(name);
            if (clip == null || parent == null) return null;
            var emitter = new GameObject(name + " audio");
            emitter.transform.SetParent(parent, false);
            var source = emitter.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.volume = volume;
            source.spatialBlend = spatial ? 1 : 0;
            source.minDistance = 1.2f;
            source.maxDistance = 18;
            source.dopplerLevel = 0;
            loops.Add(source);
            source.Play();
            return source;
        }

        static AudioClip Clip(string id) => Resources.Load<AudioClip>("WorldAudio/" + id);
    }
}
