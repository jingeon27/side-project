Shader "EarthB/Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "EarthNoise.cginc"
            float4 _EarthLight;
            float _EarthClose, _EarthTime, _EarthClouds;
            struct Interpolated { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            Interpolated vert(appdata_base v)
            {
                Interpolated o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }
            float4 frag(Interpolated i) : SV_Target
            {
                float3 ray = normalize(i.dir);
                float3 up = normalize(_WorldSpaceCameraPos);
                float altitude = dot(ray, up);
                float sun = saturate(dot(ray, _EarthLight.xyz));
                float3 p = ray * 212.;
                float grain = ebHash(floor(p));
                float stars = step(.987, grain) * (1. - smoothstep(.03, .245, length(frac(p) - .5)));
                float nebula = pow(ebFractal(ray * 3.7), 3.);
                float3 space = float3(.007, .021, .06) + nebula * float3(.076, .16, .255)
                             + stars * float3(.74, .9, 1.);
                float tangent = length(cross(_WorldSpaceCameraPos, ray));
                float glow = exp(-max(0., tangent - 10.07) * 3.4) * step(altitude, 0.);
                space += glow * float3(.07, .45, .66) * (.36 + .64 * sun);
                float light = pow(1. - saturate(altitude + .08), 3.);
                float3 sky = lerp(float3(.09, .47, .84), float3(.74, .9, .94), light);
                float cloud = smoothstep(.56, .71, ebFractal(ray * float3(6,12,6) + _EarthTime * .011));
                sky = lerp(sky, float3(.99, .96, .91), cloud * .84 * _EarthClouds);
                float3 result = lerp(space, sky, _EarthClose);
                result += (pow(sun, 48.) * .18 + pow(sun, 640.)) * float3(1., .85, .46);
                return float4(result, 1);
            }
            ENDCG
        }
    }
}
