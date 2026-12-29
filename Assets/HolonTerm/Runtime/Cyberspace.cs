using UnityEngine;

namespace HolonTerm
{
    /// <summary>The cyberspace background: floor and ceiling grids, horizon glow and rising data fragments.</summary>
    sealed class Cyberspace : MonoBehaviour
    {
        const int Particles = 320;
        const float Floor = -720, Ceiling = 1500, Far = 7000;

        struct Particle
        {
            public Vector3 Position;
            public float Speed, Width, Height, Phase;
            public Color32 Color;
        }

        readonly Particle[] particles = new Particle[Particles];
        MeshLayer data;
        float travel, speed; // how far and how fast the camera has moved into the depth

        void Awake()
        {
            var grid = Resources.Load<Shader>("HolonTermGrid");
            Plane("Floor", grid, Floor, new Color(0f, 0.75f, 1f, 0.55f));
            Plane("Ceiling", grid, Ceiling, new Color(0.75f, 0.2f, 1f, 0.22f));

            var glow = new Material(Resources.Load<Shader>("HolonTermGlow"));
            var horizon = new MeshLayer(transform, "Horizon", glow, -20);
            Band(horizon, -900, -250, new Color32(150, 20, 200, 0), new Color32(150, 20, 200, 60));
            Band(horizon, -250, 500, new Color32(150, 20, 200, 60), new Color32(0, 90, 170, 0));
            horizon.Apply();

            data = new MeshLayer(transform, "Data", glow, -10);
            var random = new System.Random(2049);
            float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (int i = 0; i < Particles; i++)
            {
                bool magenta = random.NextDouble() < 0.25;
                particles[i] = new Particle
                {
                    // Depth repeats
                    Position = new Vector3(Range(-3800, 3800), Range(Floor, Ceiling), Range(-1500, 4500)),
                    Speed = Range(30, 190),
                    Width = Range(3, 9),
                    Height = random.NextDouble() < 0.15 ? Range(80, 260) : Range(4, 14),
                    Phase = Range(0, 10),
                    Color = magenta ? new Color32(230, 70, 255, 150) : new Color32(30, 220, 255, 150)
                };
            }
        }

        void Plane(string name, Shader shader, float y, Color color)
        {
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-9000, y, -2000), new Vector3(-9000, y, 9000),
                                   new Vector3(9000, y, 9000), new Vector3(9000, y, -2000) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var material = new Material(shader) { color = color };
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = -15;
        }

        static void Band(MeshLayer layer, float y0, float y1, Color32 bottom, Color32 top) =>
            layer.Gradient(-12000, y0, 12000, y1, Far, bottom, top);

        /// <summary>Advances the background with the camera. The grid and fragments appear fixed in space.</summary>
        public void Travel(float z)
        {
            speed = Mathf.Abs(z - travel) / Mathf.Max(Time.deltaTime, 1e-4f);
            travel = z;
            transform.position = new Vector3(0, 0, z);
        }

        void Update()
        {
            data.Clear();
            for (int i = 0; i < Particles; i++)
            {
                ref var p = ref particles[i];
                p.Position.y += p.Speed * Time.deltaTime;
                if (p.Position.y > Ceiling) p.Position.y = Floor;

                var color = p.Color;
                color.a = (byte)(color.a * (0.55f + 0.45f * Mathf.Sin(Time.time * 2 + p.Phase)));
                var tail = color;
                tail.a = 0;
                // Re-emit what has passed from the far end. The near side shows only while moving, keeping the text area calm
                float z = Mathf.Repeat(p.Position.z - travel + 1500, 6000) - 1500;
                if (z < 250)
                {
                    float moving = Mathf.Clamp01(speed / 1500);
                    color.a = (byte)(color.a * moving);
                    tail.a = 0;
                }
                data.Gradient(p.Position.x, p.Position.y, p.Position.x + p.Width, p.Position.y + p.Height,
                              z, p.Height > 40 ? tail : color, color);
            }
            data.Apply();
        }
    }
}
