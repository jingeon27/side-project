shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx;

// Both are driven by the simulation clock, including pause and replay capture.
uniform float wind = 0.0;
uniform float growth : hint_range(0.0, 1.0) = 0.0;
varying vec3 local_point;
varying float variety;

void vertex() {
    vec3 center = MODEL_MATRIX[3].xyz;
    float start = INSTANCE_CUSTOM.x;
    float size = mix(1.0, smoothstep(start, start + .26, growth), INSTANCE_CUSTOM.y);
    float phase = center.x * .42 + center.z * .25 + INSTANCE_CUSTOM.w * 6.28;
    float breeze = sin(phase + wind * 1.42) + .37 * sin(phase * 2.13 + wind * 3.63 + VERTEX.y);
    float flexibility = UV2.y;
    local_point = VERTEX;
    variety = .51 + INSTANCE_CUSTOM.z * .61;
    VERTEX.xz += vec2(.088, .031) * breeze * flexibility;
    VERTEX.y += .039 * flexibility * cos(wind * 2.72 + VERTEX.x * 2.34 + phase);
    VERTEX *= size;
}

float vein(float x, float half_width) {
    float smoothing = max(fwidth(x), .0015);
    return 1.0 - smoothstep(half_width, half_width + smoothing, abs(x));
}

void fragment() {
    vec3 color = COLOR.rgb * variety;
    float kind = UV2.x;
    if (kind < .8) {
        // Raised lenticels on palm trunks, long narrow furrows on branching trees.
        float grooves = UV.x * 87.965 + 1.25 * sin(UV.y * 2.2 + UV.x * 11.0);
        float ridges = UV.y * 5.23 + .059 * sin(UV.x * 18.85) + .026 * cos(UV.x * 43.98);
        float crisp = 1.0 - smoothstep(.13, .52, fwidth(ridges));
        float bands = 1.0 - smoothstep(.026, .128, abs(fract(ridges) - .5));
        float bark = .12 * sin(grooves) + .065 * sin(grooves * 2.7 + UV.y * 2.1);
        color *= .97 + bark * (1.0 - smoothstep(.71, 3.14, fwidth(grooves)));
        if (kind > .25) {
            color *= 1.0 + crisp * (.14 * sin(ridges * 6.283) - .4 * bands);
        }
        ROUGHNESS = .95;
    } else {
        if (kind < 3.5) {
            float midrib = vein(UV.x, .022);
            float edge = smoothstep(.79, 1.0, abs(UV.x));
            float fine = 1.0 - smoothstep(.08, .45, fwidth(UV.x));
            if (kind < 1.5) {
                float channels = UV.y * 27.0 - abs(UV.x) * 2.74 + .3 * sin(UV.x * 4.0);
                float detail = 1.0 - smoothstep(.14, .5, fwidth(channels));
                color *= 1.0 + .092 * sin(channels * 6.283) * detail;
                color += vec3(.16, .19, .026) * midrib * fine;
            } else if (kind < 2.5) {
                // A cool waxy surface with a dry, sunlit edge on desert rosettes.
                color *= .88 + abs(UV.x) * .2;
                color = mix(color, vec3(.69, .56, .22), (edge * .74 + .34 * midrib) * fine);
            } else {
                color *= 1.0 + .21 * midrib * fine - .075 * edge;
            }
        } else if (kind > 4.5) {
            // Split the tips of the raised leaf sprays. Fade their fine gaps into closed
            // silhouettes in the distance to keep the tree line stable while walking.
            float u = abs(UV.x);
            float axis = u / max(.06, 1.0 - abs(2.0 * UV.y - 1.0));
            float buds = 6.0 * UV.y - 1.55 * u;
            float visible = 1.0 - smoothstep(.18, .59, fwidth(buds));
            float shade = .5 + .5 * cos(buds * 6.283);
            float edge = .31 + .68 * smoothstep(.056, .72, shade);
            if (axis > mix(.86, edge, visible)) { discard; }
            color *= .92 + .22 * UV.y + .12 * shade * visible;
        } else {
            vec3 p = local_point * vec3(6.3, 8.9, 7.7);
            float mottle = sin(p.x + sin(p.y)) * cos(p.z + .79 * p.x);
            float spots = sin(p.y * 3.34 + p.z * 2.72) * cos(p.x * 4.7 - p.z * 3.1);
            float sharp = 1.0 - smoothstep(.25, 1.42, fwidth(p.x));
            color *= 1.0 + mottle * .24 + spots * .31 * sharp;
            color += vec3(.071, .12, .014) * smoothstep(.47, .97, spots) * sharp;
        }
        vec3 sky = (VIEW_MATRIX * vec4(0., 1., 0., 0.)).xyz;
        NORMAL = normalize(NORMAL + sky * (kind > 3.5 ? .39 : .22));
        BACKLIGHT = color * vec3(.35, .47, .21);
        ROUGHNESS = kind < 1.5 ? .57 : .83;
    }
    ALBEDO = color;
}
