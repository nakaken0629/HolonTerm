using UnityEngine;

namespace Holoterm
{
    /// <summary>
    /// 開かせたウィンドウと接続先のウィンドウの球体を、最短距離で結ぶ太いケーブル。中をデータが流れ続ける。
    /// カメラがどちらかの球体の中にいる間は見せない。
    /// </summary>
    sealed class Cable : MonoBehaviour
    {
        const int Sides = 24;
        const float Thickness = 65; // 半径

        TerminalWindow from, to;
        Camera cam;
        Material material;
        Mesh mesh;
        MeshRenderer view;
        readonly Vector3[] vertices = new Vector3[(Sides + 1) * 2];
        readonly Vector3[] normals = new Vector3[(Sides + 1) * 2];
        readonly Vector2[] uv = new Vector2[(Sides + 1) * 2];

        public static void Connect(TerminalWindow from, TerminalWindow to, Camera cam)
        {
            var cable = new GameObject("Cable").AddComponent<Cable>();
            cable.from = from;
            cable.to = to;
            cable.cam = cam;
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
            for (int i = 0; i <= Sides; i++)
            {
                float angle = 2 * Mathf.PI * i / Sides;
                var normal = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                normals[i * 2] = normals[i * 2 + 1] = normal;
            }
            mesh = new Mesh { vertices = vertices, normals = normals, uv = uv, triangles = triangles };
            material = new Material(Resources.Load<Shader>("HolotermCable"));
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            view = gameObject.AddComponent<MeshRenderer>();
            view.sharedMaterial = material;
        }

        // ウィンドウとカメラが動いた後に形を作る
        void LateUpdate()
        {
            if (from == null || to == null) { Destroy(gameObject); return; }

            // 中心どうしを結ぶ直線の、球の表面から表面まで。接続先が開くにつれて伸びる
            float start = from.Center.z + from.Radius;
            float full = Mathf.Max(0, to.Center.z - to.Radius - start);
            float length = full * to.CableAmount;

            // 球の外へ出るほど濃くする
            var eye = cam.transform.position;
            float outside = Mathf.Min(Vector3.Distance(eye, from.Center) - from.Radius,
                                      Vector3.Distance(eye, to.Center) - to.Radius);
            float alpha = Mathf.Max(to.CableReveal, Mathf.SmoothStep(0, 1, outside / (from.Radius * 0.15f)));
            view.enabled = alpha > 0 && length > 0;
            if (!view.enabled) return;

            for (int i = 0; i <= Sides; i++)
            {
                var around = normals[i * 2] * Thickness;
                float v = (float)i / Sides;
                vertices[i * 2] = around + new Vector3(0, 0, start);
                vertices[i * 2 + 1] = around + new Vector3(0, 0, start + length);
                uv[i * 2] = new Vector2(0, v);
                uv[i * 2 + 1] = new Vector2(length, v);
            }
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.RecalculateBounds();

            // 手前のウィンドウより下、奥のウィンドウより上に描く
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
