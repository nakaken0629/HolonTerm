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

        /// <summary>カメラがいちばん近い球体からどれだけ外にいるか。中にいれば 0 以下。</summary>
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
            var between = to.Center - from.Center;
            var direction = between.normalized;
            var start = from.Center + direction * from.Radius;
            float full = Mathf.Max(0, between.magnitude - from.Radius - to.Radius);
            float length = full * to.CableAmount;

            // すべての球の外へ出るほど濃くする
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
