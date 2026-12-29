using UnityEngine;
using UnityEngine.Rendering;

namespace HolonTerm
{
    /// <summary>Sphere that encloses a window. The far side is drawn before the window, the near side after.</summary>
    sealed class HoloSphere
    {
        const int Around = 64, Down = 32;
        static readonly Color Normal = new Color(0.05f, 0.45f, 0.65f, 0.2f);
        static readonly Color Lost = new Color(0.65f, 0.08f, 0.2f, 0.2f);
        static Mesh mesh;

        readonly GameObject root = new GameObject("Sphere");
        readonly Renderer far, near;
        // On application exit the sphere is destroyed first, so keep the materials separately
        readonly Material farMaterial, nearMaterial;

        public HoloSphere()
        {
            if (mesh == null) mesh = Build();
            far = Side("Far", CullMode.Front);
            near = Side("Near", CullMode.Back);
            farMaterial = far.sharedMaterial;
            nearMaterial = near.sharedMaterial;
        }

        Renderer Side(string name, CullMode cull)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var material = new Material(Resources.Load<Shader>("HolonTermSphere"));
            material.SetFloat("_Cull", (float)cull);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        public void Set(Vector3 center, float radius, int order, bool lost)
        {
            root.transform.position = center;
            root.transform.localScale = Vector3.one * radius;
            far.sortingOrder = order - 1;
            near.sortingOrder = order + 3;
            farMaterial.color = nearMaterial.color = lost ? Lost : Normal;
        }

        public void Destroy()
        {
            Object.Destroy(farMaterial);
            Object.Destroy(nearMaterial);
            if (root != null) Object.Destroy(root);
        }

        // Sphere of radius 1. Faces are front when clockwise seen from outside
        static Mesh Build()
        {
            var vertices = new Vector3[(Around + 1) * (Down + 1)];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[Around * Down * 6];
            for (int y = 0, i = 0; y <= Down; y++)
                for (int x = 0; x <= Around; x++, i++)
                {
                    float longitude = 2 * Mathf.PI * x / Around, latitude = Mathf.PI * y / Down;
                    float ring = Mathf.Sin(latitude);
                    vertices[i] = new Vector3(ring * Mathf.Cos(longitude), -Mathf.Cos(latitude), ring * Mathf.Sin(longitude));
                    uv[i] = new Vector2((float)x / Around, (float)y / Down);
                }
            for (int y = 0, t = 0; y < Down; y++)
                for (int x = 0; x < Around; x++)
                {
                    int a = y * (Around + 1) + x, b = a + Around + 1;
                    triangles[t++] = a; triangles[t++] = b; triangles[t++] = a + 1;
                    triangles[t++] = a + 1; triangles[t++] = b; triangles[t++] = b + 1;
                }
            return new Mesh { vertices = vertices, normals = vertices, uv = uv, triangles = triangles };
        }
    }
}
