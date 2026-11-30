// PROTOTYPE - NOT FOR PRODUCTION
// Screen pass for the party-trio prototype: soft glow around bright (neon) surfaces, a vignette
// and a small contrast lift. Built-in render pipeline, used by PartyTrio.Core.PostFx.
Shader "Hidden/PartyTrio/Post"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _Bloom ("Bloom", 2D) = "black" {}
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _Bloom;
    float _Threshold;
    float _Intensity;
    float _Vignette;
    float4 _Dir;

    struct v2f
    {
        float4 pos : SV_POSITION;
        float2 uv : TEXCOORD0;
        float2 uv2 : TEXCOORD1;
    };

    v2f vert(appdata_img v)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord.xy;
        o.uv2 = v.texcoord.xy;
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0.0) o.uv2.y = 1.0 - o.uv2.y;
        #endif
        return o;
    }

    fixed4 fragBright(v2f i) : SV_Target
    {
        fixed4 c = tex2D(_MainTex, i.uv);
        float peak = max(c.r, max(c.g, c.b));
        float k = saturate((peak - _Threshold) / max(0.0001, 1.0 - _Threshold));
        return fixed4(c.rgb * k * k, 1.0);
    }

    fixed4 fragBlur(v2f i) : SV_Target
    {
        float2 d = _Dir.xy * _MainTex_TexelSize.xy;
        fixed4 c = tex2D(_MainTex, i.uv) * 0.2270270;
        c += (tex2D(_MainTex, i.uv + d * 1.3846154) + tex2D(_MainTex, i.uv - d * 1.3846154)) * 0.3162162;
        c += (tex2D(_MainTex, i.uv + d * 3.2307692) + tex2D(_MainTex, i.uv - d * 3.2307692)) * 0.0702703;
        return c;
    }

    fixed4 fragFinal(v2f i) : SV_Target
    {
        fixed4 c = tex2D(_MainTex, i.uv);
        fixed3 glow = tex2D(_Bloom, i.uv2).rgb;
        float3 rgb = c.rgb + glow * _Intensity;
        rgb = saturate((rgb - 0.5) * 1.06 + 0.5);
        float2 q = i.uv - 0.5;
        rgb *= 1.0 - _Vignette * dot(q, q) * 2.0;
        return fixed4(rgb, c.a);
    }
    ENDCG

    SubShader
    {
        ZTest Always Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBright
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBlur
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragFinal
            ENDCG
        }
    }
    Fallback Off
}
