shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx;
uniform sampler2D twig : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D mask_tex : filter_linear_mipmap_anisotropic;
uniform float wind;
uniform vec2 wind_ms;
uniform float wet;
uniform float snow;
void vertex(){
    float bend = UV2.y*UV2.y;
    float form = sin(MODEL_MATRIX[3].x*3.75 + MODEL_MATRIX[3].z*.84);
    float shape = sin(UV2.y*12.7+form*7.);
    VERTEX.xz *= 1.+.115*shape;
    VERTEX.y += .117*shape*length(VERTEX.xz);
    float force = smoothstep(.0,17.,length(wind_ms));
    vec2 heading = normalize(wind_ms+vec2(.001,0.));
    vec2 local_wind = vec2(dot(MODEL_MATRIX[0].xz,heading),dot(MODEL_MATRIX[2].xz,heading));
    float phase = dot(MODEL_MATRIX[3].xz,heading)*.33 + VERTEX.y*.45 - wind*(1.25+force);
    float gust = .6+.44*sin(phase)+.15*sin(phase*2.37+VERTEX.z*.74);
    VERTEX.xz += local_wind*(.063+.229*force)*bend*gust;
    VERTEX.y -= (.29*snow+.09*wet)*length(VERTEX.xz)*(.84-.54*UV2.y);
}
void fragment(){
    float a = texture(mask_tex,UV).r;
    vec3 pigment = texture(twig,UV).rgb;
    ALBEDO = (vec3(.018,.127,.078)+pigment*vec3(.68,.86,.42))*COLOR.rgb;
    float cap = smoothstep(.054,.79,snow)*smoothstep(.29,.74,a+.17*UV.y);
    ALBEDO = mix(ALBEDO*(1.-.19*wet),vec3(.69,.81,.9),cap);
    NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(0.,1.,0.,0.)).xyz*.77);
    ROUGHNESS = .91-.39*wet;
    BACKLIGHT = vec3(.024,.087,.036);
    ALPHA = a;
    ALPHA_SCISSOR_THRESHOLD = .21;
}
