Shader "EarthB/Ocean"
{
    Properties { _MainTex ("Seabed", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Standard fullforwardshadows vertex:wave
        #include "EarthNoise.cginc"
        sampler2D _MainTex;
        float _EarthTime;
        struct Input { float3 worldPos; float2 uv_MainTex; };

        void wave(inout appdata_full v)
        {
            float3 p = v.vertex.xyz;
            float swell = sin(p.x * 6. + p.z * 5. + _EarthTime * 1.3) * cos(p.y * 13. - _EarthTime * 1.1);
            v.vertex.xyz += v.normal * (.0022 * swell);
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 p = IN.worldPos;
            float3 n = normalize(p);
            float3 eye = normalize(_WorldSpaceCameraPos - p);
            float3 light = normalize(_WorldSpaceLightPos0.xyz);
            float3 slides = float3(1, .32, .62) * _EarthTime;
            float ripple = ebFractal(p * 11. + slides * .93);
            float detail = ebNoise(p * 62. - slides * 1.3);
            float depth = saturate(-IN.uv_MainTex.x);
            float shore = 1. - smoothstep(.001, .022, depth);
            float3 water = lerp(float3(.035, .65, .68), float3(.014, .27, .48), smoothstep(.002, .142, depth));
            water = lerp(water, float3(.013, .085, .24), smoothstep(.07, .91, depth));
            float surfLine = shore * smoothstep(.36, .69, ripple * .85 + detail * .3);
            float crest = pow(saturate(dot(reflect(-light, n), eye) + .11 * (ripple - .57)), 94.);
            float edge = pow(1. - saturate(dot(n, eye)), 3.);
            o.Albedo = lerp(water * (.84 + .25 * ripple), float3(.78, .98, .98), surfLine * .9);
            o.Emission = water * .22 + edge * float3(.05, .27, .44) + float3(.87, .82, .49) * crest * detail;
            o.Smoothness = .68 + detail * .22;
            o.Metallic = .14;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
