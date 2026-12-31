Shader "EarthB/Ground"
{
    Properties
    {
        _MainTex ("Geography", 2D) = "white" {}
        _Life ("Moisture and cover", 2D) = "black" {}
        _Grass ("Grass detail", 2D) = "white" {}
        _Rock ("Cliff detail", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Standard fullforwardshadows addshadow
        #include "EarthNoise.cginc"
        sampler2D _MainTex, _Life, _Grass, _Rock;
        float _EarthClose;
        float3 detailColor(sampler2D map, float3 p, float3 weights)
        {
            return tex2D(map, p.yz).rgb * weights.x + tex2D(map, p.zx).rgb * weights.y + tex2D(map, p.xy).rgb * weights.z;
        }
        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
            float2 uv_MainTex;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 radial = normalize(IN.worldPos);
            float2 globe = float2(atan2(radial.x, -radial.z) * .159154943 + .5,
                                  asin(clamp(radial.y, -1., 1.)) * .318309886 + .5);
            float3 atlas = tex2D(_MainTex, globe).rgb;
            float3 life = tex2D(_Life, float2(globe.x, 1.0 - globe.y)).rgb;
            float altitude = IN.uv_MainTex.x;
            float latitude = abs(IN.uv_MainTex.y);
            float noise = ebFractal(IN.worldPos * 10.2);
            float grit = ebNoise(IN.worldPos * 166.);
            float gradient = 1. - saturate(dot(normalize(IN.worldNormal), radial));
            float3 dry = float3(.79, .65, .36);
            float3 rich = lerp(float3(.42, .71, .28), float3(.12, .43, .23), life.g);
            float3 pasture = lerp(dry, rich, smoothstep(.12, .56, life.r + .20 * (noise - .5)));
            float3 ground = lerp(pasture, atlas, .45);
            float3 stone = lerp(float3(.30, .34, .36), float3(.62, .57, .47), noise);
            if (_EarthClose > .01)
            {
                float3 weights = pow(abs(normalize(IN.worldNormal)), 5.);
                weights /= max(.0001, weights.x + weights.y + weights.z);
                float3 meadow = detailColor(_Grass, IN.worldPos * 4., weights);
                float3 cliff = detailColor(_Rock, IN.worldPos * 3., weights);
                ground *= lerp(1., .54 + meadow * 1.6, _EarthClose * .82);
                stone *= lerp(1., .48 + cliff * 1.52, _EarthClose);
            }
            ground = lerp(ground, stone, smoothstep(.16, .52, gradient + altitude * .28));
            ground = lerp(ground, float3(.88, .79, .54), 1. - smoothstep(0., .009, altitude));
            float ice = smoothstep(.68, .88, altitude + pow(latitude, 4.) * 1.17 + noise * .16);
            ground = lerp(ground, float3(.86, .94, .985), ice);
            ground *= .82 + .27 * noise + .09 * grit;
            o.Albedo = ground * (1. - .16 * life.b);
            float3 eye = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float edge = pow(1. - saturate(dot(eye, radial)), 4.);
            o.Emission = float3(.06, .27, .41) * edge;
            o.Smoothness = .09 + .18 * life.b;
            o.Metallic = 0;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
