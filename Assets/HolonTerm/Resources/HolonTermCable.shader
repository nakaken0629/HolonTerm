// Connection cable (tube). uv.x is the length from the near end, uv.y goes 0..1 around it
Shader "HolonTerm/Cable"
{
    Properties
    {
        _Lost ("Disconnected", Float) = 0
        _Alpha ("Alpha", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Lost, _Alpha;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; float3 view : TEXCOORD2; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(v.vertex);
                return o;
            }

            float hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

            // Sends one block of data, of varying length and brightness, per section of length gap
            float packets(float x, float gap)
            {
                float id = floor(x / gap);
                float at = frac(x / gap);
                float size = 0.15 + 0.55 * hash(id);
                // Brighter toward the head of the block (larger x)
                return step(at, size) * (0.25 + 0.75 * at / size) * (0.5 + 0.5 * hash(id + 7));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 cyan = float3(0, 0.94, 1), magenta = float3(0.9, 0.3, 1), red = float3(1, 0.2, 0.35);
                // Brighten the outline so it reads as a tube
                float rim = 1 - abs(dot(normalize(i.normal), normalize(i.view)));
                float3 base = lerp(cyan, red, _Lost) * (0.02 + rim * rim * 0.16);

                // Split the circumference into 12 lanes: even lanes flow to the remote end, odd lanes come back
                float lane = floor(i.uv.y * 12);
                float inside = step(abs(frac(i.uv.y * 12) - 0.5), 0.22);
                float odd = fmod(lane, 2);
                float offset = hash(lane) * 1000;
                float down = packets(i.uv.x - _Time.y * 900 + offset, 320) * (1 - odd);
                float up = packets(-i.uv.x - _Time.y * 650 + offset, 420) * odd;
                float3 flow = (cyan * down + magenta * up) * inside * (1 - _Lost) * 0.7;

                return fixed4(base + flow, _Alpha);
            }
            ENDCG
        }
    }
}
