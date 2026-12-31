Shader "EarthB/Air"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off
        Cull Back
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "EarthNoise.cginc"
            float _EarthTime, _EarthClouds, _EarthClose;
            float4 _EarthLight;
            struct Interpolated { float4 pos : SV_POSITION; float3 p : TEXCOORD0; };
            Interpolated vert(appdata_base v)
            {
                Interpolated o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.p = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            float4 frag(Interpolated i) : SV_Target
            {
                float3 n = normalize(i.p);
                float3 eye = normalize(_WorldSpaceCameraPos - i.p);
                float edge = pow(1. - saturate(dot(n, eye)), 4.);
                float sun = saturate(dot(n, _EarthLight.xyz) * .75 + .48);
                float3 q = float3(n.x * 7., n.y * 13., n.z * 7.) + _EarthTime * float3(.018, .003, .019);
                float field = ebFractal(q + ebNoise(q * 1.7) * .76);
                float wisp = smoothstep(.54, .73, field) * _EarthClouds * (1. - _EarthClose);
                float3 haze = lerp(float3(.13, .37, .74), float3(.47, .88, 1.), sun);
                float3 cloud = lerp(float3(.49, .61, .76), float3(1., .98, .91), sun);
                float alpha = saturate(wisp * .83 + edge * .55 + .023) * (1. - _EarthClose);
                return float4(lerp(haze, cloud, wisp), alpha);
            }
            ENDCG
        }
    }
}
