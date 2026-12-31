shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform float wetness = 0.0;

float grain(vec3 p) {
    p = fract(p * vec3(.1031, .11369, .13787));
    p += dot(p, p.yzx + 31.19);
    return fract((p.x + p.y) * p.z);
}

// Coordinates are the skinned mesh's bind positions. A continuous 3D field
// preserves the ridges along folds, across joins and around a turning trunk.
float field(vec3 p) {
    vec3 i = floor(p);
    vec3 u = fract(p);
    u = u*u*(3.0-2.0*u);
    vec3 x = vec3(1.,0.,0.);
    vec3 y = x.zxy;
    vec3 z = x.yzx;
    return mix(
        mix(mix(grain(i),grain(i+x),u.x), mix(grain(i+y),grain(i+x+y),u.x),u.y),
        mix(mix(grain(i+z),grain(i+x+z),u.x), mix(grain(i+y+z),grain(i+x+y+z),u.x),u.y),u.z);
}

void fragment() {
    vec3 p = vec3(UV, UV2.x);
    float kind = floor(UV2.y+.5);
    float dermis = 1. - step(2.5,kind);
    float membrane = 1. - step(.5,abs(kind-2.));
    float ivory = 1. - step(.5,abs(kind-3.));
    float eye = 1. - step(.5,abs(kind-4.));
    float narrow = 1. - step(.5,abs(kind-1.));
    vec3 base = pow(max(COLOR.rgb,vec3(0.)),vec3(2.2));
    float scale = max(length(dFdx(p)),length(dFdy(p)));
    float mid = 1. - smoothstep(.019,.049,scale);
    float fine = 1. - smoothstep(.004,.015,scale);
    float clay = field(p * 3.6);
    float veins = field(p * 11.9);
    vec3 q = p + vec3(.032 * veins, .057 * clay, .047 * veins);
    float fissure = field(q * mix(vec3(22.,13.,21.), vec3(7.,25.,7.),narrow));
    float seam = 1. - smoothstep(.005,.107,abs(fissure - .52));
    float crossing = 1. - smoothstep(.01,.125,abs(field(q*vec3(12.,39.,23.)+13.7)-.49));
    float pebbles = field(q * 89.);
    float creases = mid * (.7 * seam + .28 * crossing);
    float ridges = .5 + .5 * sin(95.*p.y + 4.1*veins + 9.*p.x + 5.*clay);
    float fold = narrow * mid * pow(ridges,5.);
    float tonal = .12 * (clay-.5) + .11 * (veins-.5) + .21 * fine * (pebbles-.5);
    float streak = .5 + .5 * sin(44.*length(p.xy-vec2(0.,2.16)) + 4.*veins + 1.6*clay);
    float warmth = smoothstep(.52,.79,veins) * membrane * (.66 + .34 * streak);
    float dust = smoothstep(.46,.84,clay+.2*veins) * (1.-.77*wetness);
    base = mix(base, base * vec3(1.21,1.01,.85), dust * dermis);
    base *= 1. + dermis * (tonal - .188 * creases - .115 * fold);
    base *= 1. + ivory * (.17 * (veins-.5) + .034 * sin(182.*p.z + clay*12.) * fine);
    base *= 1. - .286 * wetness * dermis;
    base += vec3(.041,.009,.003) * warmth;
    // Cotangent-frame bump mapping needs no tangent attribute or baked normal map.
    float bump = dermis * (.0041 * mid * fissure - .0021 * creases - .0014 * fold + .0011 * fine * pebbles);
    vec3 dx = dFdx(VERTEX);
    vec3 dy = dFdy(VERTEX);
    vec3 u = cross(dy,NORMAL);
    vec3 v = cross(NORMAL,dx);
    float det = dot(dx,u);
    vec3 grad = (u * dFdx(bump) + v * dFdy(bump)) * sign(det) / max(abs(det),.00000002);
    NORMAL = normalize(NORMAL - grad / (1.+length(grad)));
    ALBEDO = base;
    ROUGHNESS = mix(.846 - dermis * (.32 * wetness + .08 * veins) - .38 * ivory, .129, eye);
    SPECULAR = .19 + .14 * ivory + .45 * eye + .095 * wetness * dermis;
    RIM = .12 * membrane;
    RIM_TINT = .74;
}
