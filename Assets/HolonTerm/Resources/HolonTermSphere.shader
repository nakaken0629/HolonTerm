// Sphere around a window. 80% transparent; only the rim and grid lines are denser, to show the roundness
Shader "HolonTerm/Sphere"
{
    Properties
    {
        _Color ("Color", Color) = (0.05, 0.45, 0.65, 0.2)
        _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull [_Cull]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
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
            fixed4 frag(v2f i) : SV_Target
            {
                float rim = pow(1 - abs(dot(normalize(i.normal), normalize(i.view))), 3);
                // 24 meridians and 12 parallels
                float2 p = i.uv * float2(24, 12);
                float2 d = abs(frac(p - 0.5) - 0.5) / max(fwidth(p), 1e-5);
                float grid = saturate(1.5 - min(d.x, d.y));
                float3 color = _Color.rgb * (1 + rim * 2 + grid * 0.8);
                return fixed4(color, _Color.a + rim * 0.25 + grid * 0.08);
            }
            ENDCG
        }
    }
}
