shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx;

uniform float wind = 0.0;
uniform float wet = 0.0;
uniform float warmth = 1.0;
varying vec3 point;

void vertex() {
    point = VERTEX;
    if (UV2.x > 6.5 && UV2.x < 7.5) {
        // One continuous wind field keeps the awns, leaves and stem connected.
        float gust = wind * 1.7 + VERTEX.x * 1.85 + VERTEX.z * 1.06 + VERTEX.y * 1.07;
        VERTEX.xz += vec2(.034, .012) * (sin(gust) + .4 * sin(2.04 * gust));
    }
}

float hash_point(vec2 p) {
    vec3 h = fract(vec3(p.xyx) * vec3(.1031,.103,.0973));
    h += dot(h, h.yzx + 33.33);
    return fract((h.x + h.y) * h.z);
}

float mottling(vec2 p) {
    vec2 i = floor(p);
    vec2 t = fract(p);
    t = t * t * (3.0 - 2.0 * t);
    return mix(mix(hash_point(i), hash_point(i + vec2(1.,0.)), t.x),
               mix(hash_point(i + vec2(0.,1.)), hash_point(i + vec2(1.)), t.x), t.y);
}

float fiber(float s) {
    float detail = 1. - smoothstep(.13, .65, fwidth(s));
    return detail * (sin(s * 6.28318) * .11 - .16 * smoothstep(.34, .5, abs(fract(s) - .5)));
}

void fragment() {
    float kind = UV2.x;
    vec2 q = point.xz + vec2(.347, .783) * point.y;
    float patchiness = mottling(q * 4.7);
    float speckle = mottling(q * 37.0);
    float grain = 1.0 + .22 * (patchiness - .5) + .17 * (speckle - .5);
    float surface = .93;
    if (kind < .5) {
        grain += fiber(UV.x * 11.0 + .39 * sin(3.6 * UV.y + 4. * UV.x));
        grain += .66 * fiber(UV.x * 26.0 - UV.y + .37 * patchiness);
    } else if (kind < 1.5) {
        grain += fiber(UV.x * 28. + UV.y * 6.);
    } else if (kind < 2.5) {
        grain += .17 * (mottling(q * 15.) - .5);
        surface = .83;
    } else if (kind < 3.5) {
        float hide = mottling(q * 1.74) + .31 * patchiness;
        grain += .32 * (hide - .63) + .11 * (mottling(q * 18.) - .5);
        grain -= .18 * (1. - smoothstep(.26, .51, hide));
        surface = .84;
    } else if (kind < 4.5) {
        float strand = UV.x * 40. + .089 * sin(UV.y * 4.26 + 2.7 * point.z);
        grain += fiber(strand) + .81 * fiber(strand * 2.36);
        grain *= 1.08 - .4 * smoothstep(.59, .99, UV.y);
    } else if (kind < 5.5) {
        grain += .18 * (mottling(9.7 * q) - .5);
    } else if (kind < 6.5) {
        grain += .63 * fiber(8.2 * length(UV - vec2(.5)) + .11 * patchiness);
    } else if (kind < 7.5) {
        BACKLIGHT = COLOR.rgb * .37;
    } else if (kind < 8.5) {
        EMISSION = vec3(1.44, .173, .009) * warmth * smoothstep(.18, .72, speckle);
    } else if (kind < 9.5) {
        // Rough daub over wattle, dark under the eave and weathered near the ground.
        float courses = UV.y + (patchiness - .5) * .059;
        float base = 1. - smoothstep(.21, .44, courses);
        float rim = smoothstep(.79, .99, courses);
        float handprints = mottling(vec2(q.x, point.y) * vec2(5.3, 15.));
        grain += .22 * (handprints - .5) + .13 * (mottling(17.6 * q) - .5);
        grain *= 1. - .39 * base - .45 * rim;
        grain *= 1. - .32 * (1. - smoothstep(.013, .027, abs(courses - .764)));
    } else {
        // A full revolution spans one U unit, including across all five courses.
        float s = UV.x * 64. + .13 * sin(UV.y * 11. + 13. * UV.x) + .096 * patchiness;
        float bands = mottling(vec2(s * 1.42, UV.y * 3.8));
        float bundles = 1. - smoothstep(.42, 1.27, fwidth(s));
        grain += (.46 * (bands - .5) + .64 * fiber(s * .91)) * bundles;
        grain += .81 * fiber(3. * s + .27 * speckle) + .62 * fiber(7. * s);
        grain *= 1.04 - .21 * smoothstep(.55, .88, UV2.y + .29 * (bands - .5));
    }
    ALBEDO = COLOR.rgb * grain * (1. - wet * .26);
    ROUGHNESS = surface - wet * .31;
}
