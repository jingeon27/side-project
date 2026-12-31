shader_type spatial;
render_mode blend_add, unshaded, depth_draw_never;
varying float pulse;
void vertex() {
    pulse = INSTANCE_CUSTOM.x;
}
void fragment() {
    float facing = max(0., dot(NORMAL, VIEW));
    float core = pow(facing, 22.);
    ALBEDO = mix(vec3(.42, .79, .045), vec3(1.52, 1.82, .56), core);
    ALPHA = pulse * (.145 * facing * facing + .8 * core);
}
