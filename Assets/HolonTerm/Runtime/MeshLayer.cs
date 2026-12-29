using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HolonTerm
{
    /// <summary>Collects quads into one mesh.</summary>
    sealed class MeshLayer
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> triangles = new List<int>();
        readonly Mesh mesh = new Mesh { indexFormat = IndexFormat.UInt32 };

        public Renderer Renderer { get; }

        public MeshLayer(Transform parent, string name, Material material, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.sortingOrder = order;
            Renderer = r;
        }

        public void Clear()
        {
            vertices.Clear();
            colors.Clear();
            uvs.Clear();
            triangles.Clear();
        }

        public void Rect(float x0, float y0, float x1, float y1, Color32 color) =>
            Quad(new Vector3(x0, y0), new Vector3(x0, y1), new Vector3(x1, y1), new Vector3(x1, y0),
                 default, default, default, default, color);

        /// <summary>A quad at depth z whose color changes from bottom to top.</summary>
        public void Gradient(float x0, float y0, float x1, float y1, float z, Color32 bottom, Color32 top)
        {
            Quad(new Vector3(x0, y0, z), new Vector3(x0, y1, z), new Vector3(x1, y1, z), new Vector3(x1, y0, z),
                 default, default, default, default, bottom);
            colors[colors.Count - 3] = top;
            colors[colors.Count - 2] = top;
        }

        /// <summary>In the order bottom left, top left, top right, bottom right.</summary>
        public void Quad(Vector3 bl, Vector3 tl, Vector3 tr, Vector3 br,
                         Vector2 uvBl, Vector2 uvTl, Vector2 uvTr, Vector2 uvBr, Color32 color)
        {
            int i = vertices.Count;
            vertices.Add(bl); vertices.Add(tl); vertices.Add(tr); vertices.Add(br);
            uvs.Add(uvBl); uvs.Add(uvTl); uvs.Add(uvTr); uvs.Add(uvBr);
            for (int k = 0; k < 4; k++) colors.Add(color);
            triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
            triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 3);
        }

        public void Apply()
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }
    }
}
