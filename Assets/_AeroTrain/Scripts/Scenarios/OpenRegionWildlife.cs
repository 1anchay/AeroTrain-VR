
using System.Collections.Generic;
using UnityEngine;

namespace AeroTrain
{
    internal sealed class OpenRegionWildlife : MonoBehaviour
    {
        readonly List<Transform> flock = new();
        readonly List<(Transform plant, Quaternion rest, float phase)> understory = new();
        readonly List<Transform> fans = new();
        readonly List<(Transform model, Vector3 origin)> butterflies = new();
        Transform viewer;
        Vector3 center;
        float refresh;

        public void SetViewer(Transform eye, Vector3 routeCenter)
        {
            viewer = eye;
            center = routeCenter;
        }

        public void AddButterfly(Transform model) => butterflies.Add((model, model.position + Vector3.up * .74f));

        public void AddFan(Transform fan) => fans.Add(fan);

        public void AddBird(Transform bird) => flock.Add(bird);

        public void AddPlant(Transform plant, float phase) => understory.Add((plant, plant.localRotation, phase));

        void LateUpdate()
        {
            float now = Time.time;
            if (viewer == null || now < refresh) return;
            refresh = now + 1f / 24;
            bool nearby = (viewer.position - center).sqrMagnitude < 210 * 210;
            for (int i = 0; i < flock.Count; i++)
            {
                var bird = flock[i];
                if (nearby != bird.gameObject.activeSelf) bird.gameObject.SetActive(nearby);
                if (!nearby) continue;
                float phase = now * .19f - i * .056f;
                float r = 43 + i % 2 * 4.1f;
                float x = Mathf.Cos(phase), z = Mathf.Sin(phase);
                bird.SetPositionAndRotation(center + new Vector3(x * r, Mathf.Sin(phase * 2.4f) * 2.5f + i * .42f, z * r),
                    Quaternion.LookRotation(new Vector3(-z, .06f, x)) * Quaternion.Euler(0, 0, -9));
            }
            for (int i = 0; i < butterflies.Count; i++)
            {
                var (model, origin) = butterflies[i];
                bool visible = (viewer.position - origin).sqrMagnitude < 42 * 42;
                if (model.gameObject.activeSelf != visible) model.gameObject.SetActive(visible);
                if (!visible) continue;
                float angle = now * 2.4f + i * 3.1f;
                var offset = new Vector3(Mathf.Cos(angle) * .76f, Mathf.Sin(angle * 2.17f) * .31f, Mathf.Sin(angle) * .89f);
                model.SetPositionAndRotation(origin + offset, Quaternion.LookRotation(new Vector3(-Mathf.Sin(angle), .03f, Mathf.Cos(angle))) *
                    Quaternion.Euler(0, 0, Mathf.Sin(angle * 3.8f) * 29));
            }
            foreach (var fan in fans)
                if ((viewer.position - fan.position).sqrMagnitude < 48 * 48)
                    fan.localRotation = Quaternion.Euler(0, now * 118 % 360, 0);
            foreach (var (plant, rest, phase) in understory)
            {
                if (!plant.gameObject.activeInHierarchy || (viewer.position - plant.position).sqrMagnitude > 72 * 72) continue;
                float sway = Mathf.Sin(now * 1.42f + phase) * 5 + Mathf.Sin(now * .47f + phase * .31f) * 3;
                plant.localRotation = rest * Quaternion.Euler(sway * .38f, 0, sway);
            }
        }
    }
}
