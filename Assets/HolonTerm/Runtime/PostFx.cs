using UnityEngine;

namespace HolonTerm
{
    [RequireComponent(typeof(Camera))]
    sealed class PostFx : MonoBehaviour
    {
        const int Levels = 4;
        Material material;
        readonly RenderTexture[] chain = new RenderTexture[Levels];

        void Awake() => material = new Material(Resources.Load<Shader>("HolonTermPostFx"));

        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            int w = source.width / 2, h = source.height / 2;
            for (int i = 0; i < Levels; i++, w /= 2, h /= 2)
            {
                chain[i] = RenderTexture.GetTemporary(Mathf.Max(1, w), Mathf.Max(1, h), 0, source.format);
                Graphics.Blit(i == 0 ? source : chain[i - 1], chain[i], material, i == 0 ? 0 : 1);
            }
            // Scale up from the smallest and add, giving a widely spread glow
            for (int i = Levels - 1; i > 0; i--)
            {
                var sum = RenderTexture.GetTemporary(chain[i - 1].width, chain[i - 1].height, 0, source.format);
                material.SetTexture("_BloomTex", chain[i - 1]);
                Graphics.Blit(chain[i], sum, material, 3);
                RenderTexture.ReleaseTemporary(chain[i - 1]);
                chain[i - 1] = sum;
            }

            material.SetTexture("_BloomTex", chain[0]);
            Graphics.Blit(source, destination, material, 2);
            foreach (var rt in chain) RenderTexture.ReleaseTemporary(rt);
        }
    }
}
