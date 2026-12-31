uniform float clock_s;
uniform vec2 wind_ms;
uniform float snow;
uniform float wet;
uniform float growth;

// The same deformation is evaluated on each fork and its attached leaves.
vec3 flex_limb(vec3 point, mat4 transform, vec4 traits) {
    float height = max(0.,point.y);
    float response = height * height * .021;
    vec2 heading = wind_ms / max(1.,length(wind_ms));
    vec2 bend = vec2(dot(transform[0].xz,heading),dot(transform[2].xz,heading));
    float pulse = dot(transform[3].xz, heading)*.31 - clock_s*1.88;
    float push = .73+.35*sin(pulse)+.19*sin(pulse*2.1+height*.27);
    point.xz += bend * min(1.,length(wind_ms)*.066)*response*push*.32;
    point.y -= (.017*wet+.049*snow)*length(point.xz)*smoothstep(.71,2.8,height);
    float scale = traits.w < .001 ? 1. : smoothstep(traits.w,traits.w+.25,growth);
    return point*scale;
}
