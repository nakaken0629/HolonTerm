// Bloom, chromatic aberration, scanlines and vignetting
Shader "Hidden/HolonTerm/PostFx"
{
    Properties { _MainTex ("", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _BloomTex;
    float4 _MainTex_TexelSize;

    fixed4 bright(v2f_img i) : SV_Target
    {
        fixed3 c = tex2D(_MainTex, i.uv).rgb;
        float level = max(c.r, max(c.g, c.b));
        return fixed4(c * saturate((level - 0.3) * 1.6), 1);
    }

    fixed4 blur(v2f_img i) : SV_Target
    {
        float2 t = _MainTex_TexelSize.xy;
        fixed3 c = tex2D(_MainTex, i.uv + t * float2(-1, -1)).rgb
                 + tex2D(_MainTex, i.uv + t * float2( 1, -1)).rgb
                 + tex2D(_MainTex, i.uv + t * float2(-1,  1)).rgb
                 + tex2D(_MainTex, i.uv + t * float2( 1,  1)).rgb;
        return fixed4(c * 0.25, 1);
    }

    fixed4 add(v2f_img i) : SV_Target
    {
        // _MainTex: spread light / _BloomTex: the next larger level
        return fixed4((tex2D(_MainTex, i.uv).rgb + tex2D(_BloomTex, i.uv).rgb) * 0.6, 1);
    }

    fixed4 composite(v2f_img i) : SV_Target
    {
        float2 fromCenter = i.uv - 0.5;
        float r2 = dot(fromCenter, fromCenter);
        // Keep text readable: the chromatic aberration is only just over 1px, in the corners
        float2 shift = fromCenter * r2 * 3 * _MainTex_TexelSize.xy;
        fixed3 c;
        c.r = tex2D(_MainTex, i.uv + shift).r;
        c.g = tex2D(_MainTex, i.uv).g;
        c.b = tex2D(_MainTex, i.uv - shift).b;
        c += tex2D(_BloomTex, i.uv).rgb * 0.9;
        float line3 = step(2, fmod(i.uv.y * _ScreenParams.y, 3));
        c *= 1 - 0.12 * line3;
        c *= 1 - r2 * 0.55;
        return fixed4(c, 1);
    }
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment bright
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment blur
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment composite
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment add
            ENDCG }
    }
}
