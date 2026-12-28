// 接続のケーブル (筒)。uv.x は手前の端からの長さ、uv.y は周方向の 0..1
Shader "Holoterm/Cable"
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

            // 間隔 gap の区画ごとに、長さと明るさの違うデータの塊を 1 つ流す
            float packets(float x, float gap)
            {
                float id = floor(x / gap);
                float at = frac(x / gap);
                float size = 0.15 + 0.55 * hash(id);
                // 塊の先頭 (x が大きい側) ほど明るくする
                return step(at, size) * (0.25 + 0.75 * at / size) * (0.5 + 0.5 * hash(id + 7));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 cyan = float3(0, 0.94, 1), magenta = float3(0.9, 0.3, 1), red = float3(1, 0.2, 0.35);
                // 輪郭を明るくして筒に見せる
                float rim = 1 - abs(dot(normalize(i.normal), normalize(i.view)));
                float3 base = lerp(cyan, red, _Lost) * (0.02 + rim * rim * 0.16);

                // 周囲を 12 列に分け、偶数の列は接続先へ、奇数の列は手元へ流す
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
