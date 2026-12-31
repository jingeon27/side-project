shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;
uniform sampler2D vapor : repeat_enable, filter_linear_mipmap;
uniform sampler2D opaque_depth : hint_depth_texture, repeat_disable, filter_nearest;
uniform vec2 drift;
uniform float time_s;
uniform float amount;
uniform float dust;
uniform float dusk;
varying vec2 offset_uv;
varying float strength;

void vertex() {
    // The base of each bank follows the height of the valley at this position.
    // Only rotate about its vertical axis, allowing overhead views to fade to haze.
    vec3 centre = MODEL_MATRIX[3].xyz;
    vec3 to_eye = CAMERA_POSITION_WORLD - centre;
    vec2 side = normalize(vec2(to_eye.z,-to_eye.x) + vec2(.001));
    vec3 offset = vec3(side.x*VERTEX.x,VERTEX.y,side.y*VERTEX.x);
    float size = .71+INSTANCE_CUSTOM.z*.69;
    offset *= vec3(22.,4.4+dust*3.,22.)*size;
    offset.y += 1.34+.22*sin(time_s*.77+INSTANCE_CUSTOM.a*TAU);
    VERTEX = offset;
    offset_uv = INSTANCE_CUSTOM.xy - vec2(dot(drift,side)*.013,time_s*.008);
    float range_m = length(to_eye);
    float facing = length(to_eye.xz) / max(.001,range_m);
    strength = amount * smoothstep(3.,13.,range_m) * smoothstep(.28,.85,facing);
}
void fragment() {
    float z = textureLod(opaque_depth,SCREEN_UV,0.).r;
    vec4 behind = INV_PROJECTION_MATRIX*vec4(SCREEN_UV*2.-1.,z,1.);
    float fade = smoothstep(.0,2.4,VERTEX.z - behind.z/behind.w);
    vec2 uv = UV * vec2(.57,.26) + offset_uv;
    float billow = .67*texture(vapor,uv).r+.33*texture(vapor,uv*2.6+time_s*.006).r;
    vec2 q = 2.*UV-1.;
    float soft = 1.-smoothstep(.035,1.,dot(q,q));
    ALBEDO = mix(vec3(.63,.742,.86),vec3(.73,.417,.151),dust) * (1.-dusk*.51);
    ALPHA = .285*strength*fade*soft*smoothstep(.215,.757,billow);
}
