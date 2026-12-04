using System;
using System.Collections.Generic;
using UnityEngine;

namespace AeroTrain
{
    public sealed class TrainingAircraftView
    {
        readonly Transform root;
        readonly Vector3 origin;
        readonly Quaternion orientation;
        readonly List<(Transform transform, float direction)> rotors = new();
        float rotorAngle;

        public TrainingAircraftView(Transform root)
        {
            this.root = root;
            origin = root.position;
            orientation = root.rotation;
            var layoutAsset = Resources.Load<TextAsset>("FlightMeshes/RotorLayout");
            var frame = Resources.Load<GameObject>("FlightMeshes/Airframe");
            if (layoutAsset == null || frame == null) return;
            var layout = JsonUtility.FromJson<Layout>(layoutAsset.text);
            if (layout?.rotors == null || layout.rotors.Length != 4) return;
            var rotorAssets = new GameObject[layout.rotors.Length];
            for (int i = 0; i < rotorAssets.Length; i++)
            {
                rotorAssets[i] = Resources.Load<GameObject>("FlightMeshes/" + layout.rotors[i].name);
                if (rotorAssets[i] == null) return;
            }

            var sharedPalette = new Dictionary<string, Material>(StringComparer.Ordinal);
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                foreach (var material in renderer.sharedMaterials)
                    if (material != null && material.name.StartsWith("Drone_", StringComparison.Ordinal))
                        sharedPalette[material.name.Substring(6)] = material;
                renderer.enabled = false;
            }

            AddGeometry(frame, "Airframe", Vector3.zero, sharedPalette);
            for (int i = 0; i < rotorAssets.Length; i++)
            {
                var rotor = layout.rotors[i];
                var visual = AddGeometry(rotorAssets[i], rotor.name, new Vector3(rotor.x, rotor.y, rotor.z), sharedPalette);
                rotors.Add((visual, rotor.direction));
            }
        }

        Transform AddGeometry(GameObject asset, string name, Vector3 position, Dictionary<string, Material> palette)
        {
            var geometry = UnityEngine.Object.Instantiate(asset, root, false);
            geometry.name = name;
            geometry.transform.localPosition = position;
            foreach (var renderer in geometry.GetComponentsInChildren<MeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] != null && palette.TryGetValue(materials[i].name, out var material)) materials[i] = material;
                renderer.sharedMaterials = materials;
            }
            return geometry.transform;
        }

        public void Display(TrainingSession session, float delta)
        {
            var from = session.PreviousFlight;
            var to = session.Flight;
            float alpha = session.RenderFraction;
            root.position = origin + Vector3.Lerp(Position(from), Position(to), alpha);
            root.rotation = orientation * Quaternion.Euler(
                Mathf.Lerp((float)from.pitch, (float)to.pitch, alpha),
                Mathf.LerpAngle((float)from.yaw, (float)to.yaw, alpha),
                Mathf.Lerp((float)from.roll, (float)to.roll, alpha));
            if (session.Phase == SessionPhase.Running)
                rotorAngle = Mathf.Repeat(rotorAngle + delta * (to.Airborne ? 1250 : 210), 360);
            else if (session.Phase is SessionPhase.Preparation or SessionPhase.Briefing)
                rotorAngle = 0;
            foreach (var rotor in rotors)
                rotor.transform.localRotation = Quaternion.AngleAxis(rotorAngle * rotor.direction, Vector3.up);
        }

        public void DisplayPhysical(DroneFlightController flight, float delta)
        {
            rotorAngle = Mathf.Repeat(rotorAngle + (flight.Motors ? 1280 * delta : 0), 360);
            for (int i = 0; i < rotors.Count; i++)
            {
                var rotor = rotors[i];
                int index = i switch { 0 => 3, 1 => 2, 2 => 0, _ => 1 };
                float health = flight.Damage[index + 1];
                rotor.transform.gameObject.SetActive(health > .10f);
                rotor.transform.localRotation = Quaternion.Euler((1 - health) * 13, rotorAngle * rotor.direction, 0);
            }
        }

        static Vector3 Position(FlightState s) => new((float)s.x, (float)s.y, (float)s.z);

        [Serializable] sealed class Layout { public Rotor[] rotors; }
        [Serializable] struct Rotor { public string name; public float x, y, z, direction; }
    }
}
