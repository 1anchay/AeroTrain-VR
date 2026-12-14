using System.Collections.Generic;
using UnityEngine;

namespace AeroTrain
{
    public static class FlightWorldGeometry
    {
        public static Mesh Annulus(float inner, float outer, float depth, int segments = 40)
        {
            var points = new List<Vector3>(segments * 16);
            var uvs = new List<Vector2>(segments * 16);
            var indices = new List<int>(segments * 24);
            float h = depth * .5f;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments;
                float b = (i + 1) * Mathf.PI * 2 / segments;
                Vector3 A(float r, float z) => new(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
                Vector3 B(float r, float z) => new(Mathf.Cos(b) * r, Mathf.Sin(b) * r, z);
                Quad(A(outer, -h), B(outer, -h), B(inner, -h), A(inner, -h), true);
                Quad(A(outer, h), B(outer, h), B(inner, h), A(inner, h), false);
                Quad(A(outer, -h), B(outer, -h), B(outer, h), A(outer, h), false);
                Quad(A(inner, -h), B(inner, -h), B(inner, h), A(inner, h), true);
            }
            var mesh = new Mesh { name = "Учебный кольцевой профиль" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            return mesh;

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool flip)
            {
                int n = points.Count;
                points.Add(a); points.Add(b); points.Add(c); points.Add(d);
                uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.one); uvs.Add(Vector2.up);
                indices.Add(n); indices.Add(n + (flip ? 2 : 1)); indices.Add(n + (flip ? 1 : 2));
                indices.Add(n); indices.Add(n + (flip ? 3 : 2)); indices.Add(n + (flip ? 2 : 3));
            }
        }
    }

    public sealed class FlightWaterContact : MonoBehaviour
    {
        void OnTriggerEnter(Collider contact)
        {
            if (contact.attachedRigidbody != null && contact.attachedRigidbody.TryGetComponent(out DroneFlightController flight))
                flight.EnterWater();
        }
    }

    public sealed class FlightWorldShuttle : MonoBehaviour
    {
        Rigidbody body;
        Vector3 home, stroke;
        float period, time;

        public void Begin(Rigidbody target, Vector3 motion, float duration)
        {
            body = target; home = body.position; stroke = motion; period = duration;
        }

        void FixedUpdate()
        {
            if (body == null) return;
            time += Time.fixedDeltaTime;
            body.MovePosition(home + stroke * (1 - Mathf.Cos(time * Mathf.PI * 2 / period)) * .5f);
        }
    }
}
