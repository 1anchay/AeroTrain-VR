
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace AeroTrain
{
    internal sealed class PhotorealCameraProfile : IDisposable
    {
        readonly GameObject volumeObject;
        readonly VolumeProfile profile;

        public PhotorealCameraProfile(Transform parent, int weather)
        {
            volumeObject = new GameObject("Photoreal Camera Profile");
            volumeObject.transform.SetParent(parent, false);
            var volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 12;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = profile;
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var grade = profile.Add<ColorAdjustments>();
            grade.postExposure.Override(weather == 7 ? .18f : -.20f);
            grade.contrast.Override(2);
            grade.saturation.Override(-5);
            profile.Add<WhiteBalance>().temperature.Override(weather is 2 or 4 ? -4 : 1);
        }

        public void Dispose()
        {
            Object.Destroy(volumeObject);
            foreach (var component in profile.components) Object.Destroy(component);
            Object.Destroy(profile);
        }
    }
}
