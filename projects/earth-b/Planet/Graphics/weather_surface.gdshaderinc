uniform float time_s;
uniform vec2 drift;
uniform vec2 wind_ms;
uniform float cloud_cover;
uniform float rain;

// A drop expands into two fading concentric wave fronts. Centres stay far enough
// inside each jittered cell that waves vanish before meeting a grid boundary.
vec3 wavelet(vec2 p, float t) {
    vec2 cell = floor(p);
    vec3 random = fract(cell.xyx * vec3(.1031,.1030,.0973));
    random += dot(random, random.yzx + 33.33);
    random = fract((random.xxy+random.yzz)*random.zyx);
    float phase = t*(1.2+.67*random.y)+random.z;
    float age = fract(phase);
    vec2 offset = fract(p)-.5-.31*(fract(random.xy+floor(phase)*vec2(.618,.382))-.5);
    float radius = length(offset);
    float dx = radius-.298*age;
    float envelope = smoothstep(.0,.09,age)*(1.-smoothstep(.45,1.,age));
    float crest = exp(-1450.*dx*dx);
    float second = exp(-1800.*(dx+.068)*(dx+.068));
    return vec3(offset/max(.001,radius)*(crest-.56*second),crest+.4*second) * envelope;
}
vec3 impacts(vec2 p, float strength, float distance_m) {
    vec3 impact = vec3(0.);
    if (strength>.01 && distance_m<40.) {
        impact = wavelet(p*1.66,time_s) + .74*wavelet(p*2.11+vec2(5.17,13.69),time_s+.166);
        impact *= strength * (1.-smoothstep(11.,40.,distance_m));
    }
    return impact;
}
