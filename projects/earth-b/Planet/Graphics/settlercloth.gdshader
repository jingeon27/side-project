shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled;

uniform float wet = 0.0;

// UVs are fixed to the garment in its rest pose. Suppress threads finer than a pixel.
float fiber_line(float x) {
    return sin(x * 6.283185) * (1.0 - smoothstep(.16, .58, fwidth(x)));
}

void fragment() {
    vec3 pigment = pow(max(COLOR.rgb, vec3(.0)), vec3(2.2));
    float fiber = COLOR.a;
    float warp = fiber_line(106.0 * UV.x + .14 * sin(41.0 * UV.y));
    float weft = fiber_line(83.0 * UV.y + .07 * sin(32.0 * UV.x));
    float fleck = sin(32.0 * UV.x + sin(46.0 * UV.y)) * sin(27.0 * UV.y - UV.x * 9.);
    float grain = 1.0 + fiber * (.077 * warp + .058 * weft + .044 * fleck);
    ALBEDO = pigment * grain * (1.0 - wet * mix(.06, .23, fiber));
    ROUGHNESS = mix(.67, .92, fiber) - wet * .15;
    SPECULAR = mix(.31, .15, fiber);
    BACKLIGHT = pigment * (.045 + .052 * fiber);
}
