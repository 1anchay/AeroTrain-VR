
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
        readonly ColorAdjustments grade;
        readonly float outdoors;
        float exposureVelocity;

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
            grade = profile.Add<ColorAdjustments>();
            outdoors = weather == 7 ? .68f : weather == 0 ? .16f : .14f;
            grade.postExposure.Override(outdoors);
            grade.contrast.Override(-4);
            grade.saturation.Override(-8);
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1.12f);
            bloom.intensity.Override(weather == 7 ? .22f : .095f);
            bloom.scatter.Override(.52f);
            var vignette = profile.Add<Vignette>();
            vignette.intensity.Override(.12f);
            vignette.smoothness.Override(.58f);
            profile.Add<WhiteBalance>().temperature.Override(weather is 2 or 4 ? -4 : 1);
        }

        public void Adapt(Vector3 eye, float step)
        {
            Vector2 point = new(eye.x, eye.z);
            Vector2 first = OpenRegionLayout.Yard + new Vector2(0, 10);
            Vector2 second = OpenRegionLayout.Yard + new Vector2(30, 16);
            float cover = Mathf.Max(Interior(first), Interior(second));
            float target = outdoors + cover * 1.18f;
            grade.postExposure.value = Mathf.SmoothDamp(grade.postExposure.value, target, ref exposureVelocity, .68f, 1.1f, step);

            float Interior(Vector2 center)
            {
                Vector2 proximity = point - center;
                float edge = Mathf.Max(Mathf.Abs(proximity.x), Mathf.Abs(proximity.y));
                return (1 - Mathf.SmoothStep(0, 1, (edge - 5.2f) / 4.2f)) *
                    (1 - Mathf.SmoothStep(0, 1, (eye.y - 3.8f) / 2.6f));
            }
        }

        public void Dispose()
        {
            Object.Destroy(volumeObject);
            foreach (var component in profile.components) Object.Destroy(component);
            Object.Destroy(profile);
        }
    }
}
