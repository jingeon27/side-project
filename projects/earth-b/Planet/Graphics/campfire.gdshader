shader_type spatial;
render_mode unshaded, cull_back, blend_mix, depth_draw_never;

uniform bool airborne = false;
uniform float heat = 1.0;
uniform float clock_s = 0.0;
varying vec4 ash;
varying vec3 p;

void vertex() {
    ash = INSTANCE_CUSTOM;
    p = VERTEX;
    if (!airborne) {
        float phase = UV.x * 6.28318;
        float h = UV.y;
        float curl = clock_s * 7.1 - h * 4.7 + phase;
        float pulse = sin(clock_s * 10.4 + phase) + .58 * cos(6.7 * clock_s + phase * 3.06);
        float twist = sin(10.6 * h - clock_s * 9.1 + phase) * .053;
        VERTEX.x += h * (.085 + .113 * sin(curl) + .077 * sin(clock_s * 3.7) + twist);
        VERTEX.z += h * (.091 * cos(curl * 1.15) - .72 * twist);
        VERTEX.y = .12 + (VERTEX.y - .12) * (.19 + .81 * heat) * (1. + .19 * h * pulse);
    }
}

void fragment() {
    if (airborne) {
        float edge = max(dot(NORMAL, VIEW), 0.);
        if (ash.y > .5) {
            ALBEDO = mix(vec3(3.5, 1.7, .21), vec3(1.8, .27, .015), ash.x);
            ALPHA = ash.z * smoothstep(.0, .34, edge);
        } else {
            float eddy = sin(4. * p.x + clock_s * 1.31 + ash.w * 6.) * cos(4.7 * p.z + 3.2 * p.y);
            ALBEDO = mix(vec3(.17, .139, .105), vec3(.58, .55, .503), ash.x);
            ALPHA = ash.z * (.243 + .069 * eddy) * pow(edge, 2.39);
        }
    } else {
        float h = clamp(UV.y + .11 * sin(13. * UV.x + 11. * clock_s - UV.y * 5.), 0., 1.);
        float edge = max(0., dot(NORMAL, VIEW));
        float vortex = sin(p.x * 16. + p.z * 11. - p.y * 12. + clock_s * 8.1 + UV.x * 5.11);
        float height = clamp(h + .09 * vortex + .15 * (1. - edge), 0., 1.);
        vec3 amber = mix(vec3(3.3, 1.6, .27), vec3(2.34, .289, .018), smoothstep(.07,.66,height));
        ALBEDO = mix(amber, vec3(1.31,.077,.006), smoothstep(.55,.96,height));
        ALPHA = heat * (.18 + .64 * edge) * (1. - smoothstep(.61, 1., height));
    }
}
