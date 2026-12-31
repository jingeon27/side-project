Shader "EarthB/Village"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma multi_compile_instancing
        struct Input { float4 color : COLOR; };
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            o.Albedo = IN.color.rgb;
            o.Metallic = 0;
            o.Smoothness = .15;
            float light = smoothstep(.94, .985, IN.color.r) * (1. - smoothstep(.32, .52, IN.color.b));
            o.Emission = IN.color.rgb * light * .65;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
