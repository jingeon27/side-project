shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx;
uniform int species = 0;

void vertex() {
    if (UV2.x > .5) {
        float side = sign(VERTEX.x);
        float beat = UV2.x < 1.5 ? INSTANCE_CUSTOM.x : INSTANCE_CUSTOM.y;
        float angle = side * ((beat - .5) * 3.14159265 - .086 * UV.y * UV.y);
        float c = cos(angle);
        float s = sin(angle);
        mat2 fold = mat2(vec2(c,s), vec2(-s,c));
        vec2 hinge = vec2(side * .0015, UV2.x < 1.5 ? .0015 : -.0001);
        VERTEX.xy = hinge + fold * (VERTEX.xy - hinge);
        NORMAL.xy = fold * NORMAL.xy;
    }
}

void fragment() {
    vec3 pigment = COLOR.rgb;
    ROUGHNESS = .8;
    if (UV2.x > .5) {
        float radius = UV.y;
        float sector = UV.x;
        float canals = (UV2.x < 1.5 ? 9.0 : 10.0) * sector + radius * .24;
        float fine = 1.0 - smoothstep(.16, .72, fwidth(canals));
        float veins = 1.0 - smoothstep(.028, .092, abs(fract(canals) - .5));
        if (species == 2) {
            // An open lattice with a dark pterostigma near the outer wing tip.
            float dark = smoothstep(.74, .93, radius) * (1.0 - smoothstep(.04,.135,abs(sector-.37)));
            float cell = abs(fract(radius * 17.0 + sector * 4.0) - .5);
            if (dark < .25 && radius < .955 && veins < .55 && cell > .11) { discard; }
            pigment = mix(vec3(.19, .68, .73), vec3(.011, .045, .078), dark);
            ROUGHNESS = .21;
        } else {
            vec3 ink = vec3(.014, .007, .005);
            float apex = 1.0 - smoothstep(.055, .21, abs(sector - .365));
            float border = smoothstep(.81 - .14 * apex, .85 - .14 * apex, radius);
            float flank = 1.0 - smoothstep(.025, .109, min(sector, 1.0 - sector));
            vec3 monarch = mix(vec3(.85, .089, .005), vec3(1., .42, .014), radius);
            vec3 morpho = mix(vec3(.012, .046, .47), vec3(.01, .61, .97), abs(dot(NORMAL, VIEW)));
            pigment = species == 1 ? morpho : monarch;
            float network = veins * fine * (species == 1 ? .32 : .91);
            pigment = mix(pigment, ink, max(max(border, flank), network));
            float dots = length(vec2(fract(sector * 14.0) - .5, (radius - .913) * 4.2));
            float spots = (1.0 - smoothstep(.145, .236, dots)) * (species == 1 ? .45 : 1.0);
            pigment = mix(pigment, vec3(1., .955, .82), spots);
            BACKLIGHT = pigment * .42;
            EMISSION = pigment * .21;
            ROUGHNESS = species == 1 ? .38 : .72;
        }
    }
    ALBEDO = pigment;
}
