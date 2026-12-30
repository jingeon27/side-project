shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_disabled;
uniform sampler2D twig : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D mask_tex : filter_linear_mipmap_anisotropic;
uniform float wind;
uniform float snow;
void vertex(){
    float bend = UV2.y*UV2.y;
    VERTEX.x += .13*bend*sin(wind*1.5 + MODEL_MATRIX[3].x + VERTEX.y*.45);
}
void fragment(){
    float a = texture(mask_tex,UV).r;
    vec3 pigment = texture(twig,UV).rgb;
    ALBEDO = (vec3(.018,.127,.078)+pigment*vec3(.68,.86,.42))*COLOR.rgb;
    ALBEDO = mix(ALBEDO,vec3(.69,.81,.9),snow*smoothstep(.31,.75,a+.17*UV.y));
    NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(0.,1.,0.,0.)).xyz*.77);
    ROUGHNESS = .91;
    BACKLIGHT = vec3(.024,.087,.036);
    ALPHA = a;
    ALPHA_SCISSOR_THRESHOLD = .21;
}
