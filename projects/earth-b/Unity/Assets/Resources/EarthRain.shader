Shader "EarthB/Rain"
{
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" }
        ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _EarthTime;
            struct Data { float4 pos : SV_POSITION; float4 color : COLOR; };
            Data vert(appdata_full v)
            {
                Data o;
                o.color = v.color;
                if (v.color.b < .1)
                {
                    float phase = frac(v.color.r - _EarthTime * 1.47);
                    v.vertex.xyz += normalize(v.vertex.xyz) * phase * .43;
                    o.color = float4(.47,.81,1., (.19 + .61 * v.color.g) * (1. - phase * .62));
                }
                o.pos = UnityObjectToClipPos(v.vertex);
                return o;
            }
            fixed4 frag(Data i) : SV_Target { return i.color; }
            ENDCG
        }
    }
}
