// A grid flowing toward the viewer. Lines are drawn in pixel widths, so they do not flicker
Shader "HolonTerm/Grid"
{
    Properties
    {
        _Color ("Color", Color) = (0, 0.8, 1, 1)
        _Cell ("Cell", Float) = 220
        _Speed ("Speed", Float) = 90
        _Fade ("Fade distance", Float) = 9000
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-100" "RenderType" = "Transparent" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            float _Cell, _Speed, _Fade;
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = float2(i.world.x, i.world.z + _Time.y * _Speed) / _Cell;
                float2 w = max(fwidth(p), 1e-5);
                float2 d = abs(frac(p - 0.5) - 0.5) / w;
                // Fade by distance from the grid's center, which moves with the camera
                float fade = saturate(1 - length(i.world.xz - unity_ObjectToWorld._m03_m23) / _Fade);
                // Remove the far lines where they get dense, to avoid moire
                float2 a = saturate(1.5 - d) * saturate(1 - w * 3);
                return fixed4(_Color.rgb, _Color.a * max(a.x, a.y) * fade * fade);
            }
            ENDCG
        }
    }
}
