// PROTOTYPE - NOT FOR PRODUCTION
// Bloom, vignette and filmic tone mapping for the coin pusher camera (built-in render pipeline).
Shader "Hidden/CoinPusher/Post"
{
    Properties { _MainTex ("", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        sampler2D _BloomTex;
        float4 _Params;   // x threshold, y bloom intensity, z vignette, w saturation
        float4 _Dir;
        float _Exposure;

        struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };

        v2f vert(appdata_img v)
        {
            v2f o;
            o.pos = UnityObjectToClipPos(v.vertex);
            o.uv = v.texcoord;
            o.uv2 = v.texcoord;
            #if UNITY_UV_STARTS_AT_TOP
            if (_MainTex_TexelSize.y < 0) o.uv2.y = 1 - o.uv2.y;
            #endif
            return o;
        }

        half3 Bright(float2 uv)
        {
            half3 c = tex2D(_MainTex, uv).rgb;
            c = min(c, 5); // keeps one mirror-bright coin from flooding the whole blur
            half br = max(c.r, max(c.g, c.b));
            return c * (max(0, br - _Params.x) / max(br, 1e-4));
        }

        half4 fragPre(v2f i) : SV_Target
        {
            float2 d = _MainTex_TexelSize.xy;
            half3 c = Bright(i.uv + d * float2(-1, -1)) + Bright(i.uv + d * float2(1, -1))
                    + Bright(i.uv + d * float2(-1, 1)) + Bright(i.uv + d * float2(1, 1));
            return half4(c * 0.25, 1);
        }

        half4 fragBlur(v2f i) : SV_Target
        {
            float2 d = _Dir.xy * _MainTex_TexelSize.xy;
            half3 c = tex2D(_MainTex, i.uv).rgb * 0.227027;
            c += (tex2D(_MainTex, i.uv + d * 1.384615).rgb + tex2D(_MainTex, i.uv - d * 1.384615).rgb) * 0.316216;
            c += (tex2D(_MainTex, i.uv + d * 3.230769).rgb + tex2D(_MainTex, i.uv - d * 3.230769).rgb) * 0.070270;
            return half4(c, 1);
        }

        half3 Aces(half3 x)
        {
            return saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14));
        }

        half4 fragFinal(v2f i) : SV_Target
        {
            half3 c = tex2D(_MainTex, i.uv).rgb;
            c += min(tex2D(_BloomTex, i.uv2).rgb, 2.5) * _Params.y; // a heap of bright coins adds glow, never a white sheet
            c *= _Exposure;
            float2 q = i.uv - 0.5;
            c *= saturate(1 - dot(q, q) * _Params.z);
            c = Aces(c);
            half l = dot(c, half3(0.2126, 0.7152, 0.0722));
            c = lerp(l.xxx, c, _Params.w);
            return half4(c, 1);
        }
        ENDCG

        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragPre
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBlur
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragFinal
            ENDCG }
    }
    Fallback Off
}
