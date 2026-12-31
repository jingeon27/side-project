shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
uniform sampler2D bark_tex : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D grain : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform vec2 wind_ms;
uniform float wind;
uniform float snow;
uniform float wet;
varying vec2 sample_uv;
varying float level;
varying float shelter;

void vertex() {
    level = clamp((VERTEX.y+3.35)/6.7,0.,1.);
    float strength = smoothstep(.0,17.,length(wind_ms));
    vec2 heading = normalize(wind_ms+vec2(.001,0.));
    vec2 local_wind = vec2(dot(MODEL_MATRIX[0].xz,heading),dot(MODEL_MATRIX[2].xz,heading));
    float phase = dot(MODEL_MATRIX[3].xz,heading)*.33+(VERTEX.y+3.35)*.45-wind*(1.25+strength);
    float bend = max(0.,(level-.15)/.85);
    float gust = .6+.44*sin(phase)+.15*sin(phase*2.37);
    // The canopy uses the same flex profile as the supporting upper trunk.
    VERTEX.xz *= 1.+.68*(1.-smoothstep(.0,.087,level))*(.77+.23*sin(UV.x*TAU*5.));
    VERTEX.xz += local_wind*(.063+.229*strength)*bend*bend*gust;
    sample_uv = vec2(UV.x*2.,level*1.8)+fract(MODEL_MATRIX[3].xz*.23);
    shelter = dot((MODEL_NORMAL_MATRIX*NORMAL).xz,heading);
}
void fragment() {
    vec3 grain_color = texture(bark_tex,sample_uv).rgb;
    float u = sample_uv.x*78.54 + 1.81*sin(sample_uv.y*22.4+sample_uv.x*6.283) + grain_color.g*4.;
    float groove = .5+.5*sin(u);
    float alias_fade = 1.-smoothstep(.62,3.,fwidth(u));
    float fissure = (1.-smoothstep(.03,.24,groove))*alias_fade;
    vec3 color = vec3(.11,.055,.023)*(.47+grain_color.r*2.1)*(1.-fissure*.52);
    float root = 1.-smoothstep(.06,.35,level);
    float moss = root*smoothstep(.025,.24,grain_color.g+.064*shelter);
    color = mix(color,vec3(.083,.14,.032),moss*.71);
    float hoar = smoothstep(.22,.89,snow)*smoothstep(.39,1.,root+grain_color.g-.51*shelter);
    ALBEDO = mix(color*(1.-wet*.35),vec3(.55,.68,.76),hoar*.85);
    NORMAL_MAP = texture(grain,sample_uv).rgb;
    NORMAL_MAP_DEPTH = .63;
    ROUGHNESS = .92-wet*.29;
}
