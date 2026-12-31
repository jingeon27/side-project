shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx;
uniform sampler2D blade : filter_linear_mipmap,repeat_disable;
uniform float season;
uniform float wet;
uniform float snow;
varying vec3 traits;

void vertex() {
    traits = INSTANCE_CUSTOM.xyw;
    UV = UV*.5 + vec2(INSTANCE_CUSTOM.z*.5,0.);
}
void fragment() {
    vec4 leaf = texture(blade,UV,-.34);
    float hue = clamp(traits.x+.37*(traits.y-.5),0.,1.);
    vec3 base = mix(vec3(.43,.041,.013),vec3(.821,.391,.038),hue);
    float decay = (1.-traits.z)*smoothstep(.238,.551,season+.075*traits.y);
    base = mix(base,vec3(.127,.056,.019),decay);
    ALBEDO = base*(.61+.48*leaf.r+.139*leaf.b)*(1.-.41*wet);
    BACKLIGHT = base * (.27*traits.z);
    ROUGHNESS = .856-.33*wet;
    SPECULAR = .22;
    float buried = smoothstep(.02,.31,snow+.08*traits.y)*(1.-traits.z);
    ALPHA = leaf.a*(1.-buried);
    ALPHA_SCISSOR_THRESHOLD = .42;
}
