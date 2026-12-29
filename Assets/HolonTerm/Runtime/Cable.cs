using UnityEngine;

namespace HolonTerm
{
    /// <summary>
    /// Thick cable joining the spheres of a window and its connection by the shortest path. Data keeps flowing inside.
    /// Not shown while the camera is inside a sphere.
    /// </summary>
    sealed class Cable : MonoBehaviour
    {
        const int Sides = 24;
        const float Thickness = 65; // radius

        /// <summary>How far the camera is outside the nearest sphere. 0 or less when inside.</summary>
        public static float CameraOutside;

        TerminalWindow from, to;
        Material material;
        Mesh mesh;
        MeshRenderer view;
        readonly Vector3[] vertices = new Vector3[(Sides + 1) * 2];
        readonly Vector3[] normals = new Vector3[(Sides + 1) * 2];
        readonly Vector2[] uv = new Vector2[(Sides + 1) * 2];

        public static void Connect(TerminalWindow from, TerminalWindow to)
        {
            var cable = new GameObject("Cable").AddComponent<Cable>();
            cable.from = from;
            cable.to = to;
            cable.Build();
        }

        void Build()
        {
            var triangles = new int[Sides * 6];
            for (int i = 0, t = 0; i < Sides; i++)
            {
                int a = i * 2;
                triangles[t++] = a; triangles[t++] = a + 1; triangles[t++] = a + 2;
                triangles[t++] = a + 2; triangles[t++] = a + 1; triangles[t++] = a + 3;
            }
            mesh = new Mesh { vertices = vertices, normals = normals, uv = uv, triangles = triangles };
            material = new Material(Resources.Load<Shader>("HolonTermCable"));
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            view = gameObject.AddComponent<MeshRenderer>();
            view.sharedMaterial = material;
        }

        // Build the shape after the windows and the camera have moved
        void LateUpdate()
        {
            if (from == null || to == null) { Destroy(gameObject); return; }

            // The straight line between the centers, from surface to surface. Grows as the connection opens
            var between = to.Center - from.Center;
            var direction = between.normalized;
            var start = from.Center + direction * from.Radius;
            float full = Mathf.Max(0, between.magnitude - from.Radius - to.Radius);
            float length = full * to.CableAmount;

            // Gets denser the farther the camera is outside all spheres
            float alpha = Mathf.Max(to.CableReveal, Mathf.SmoothStep(0, 1, CameraOutside / (from.Radius * 0.15f)));
            view.enabled = alpha > 0 && length > 0;
            if (!view.enabled) return;

            var right = Vector3.Cross(Vector3.up, direction).normalized;
            var up = Vector3.Cross(direction, right);
            for (int i = 0; i <= Sides; i++)
            {
                float v = (float)i / Sides, angle = 2 * Mathf.PI * v;
                var normal = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                normals[i * 2] = normals[i * 2 + 1] = normal;
                vertices[i * 2] = start + normal * Thickness;
                vertices[i * 2 + 1] = vertices[i * 2] + direction * length;
                uv[i * 2] = new Vector2(0, v);
                uv[i * 2 + 1] = new Vector2(length, v);
            }
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.RecalculateBounds();

            // Draw below the nearer window and above the farther one
            view.sortingOrder = 1000 - from.Level * 10 - 5;
            material.SetFloat("_Lost", to.Disconnected ? 1 : 0);
            material.SetFloat("_Alpha", alpha);
        }

        void OnDestroy()
        {
            Destroy(mesh);
            Destroy(material);
        }
    }
}
