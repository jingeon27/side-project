shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, fog_disabled;

uniform vec3 sun;
uniform vec3 sun_world;
uniform float time_s;
uniform float distance_to_center = 30.0;
uniform float radius = 10.0;
varying vec2 ndc;

void vertex() {
    ndc = VERTEX.xy;
    POSITION = vec4(ndc, 0.0, 1.0);
}
float hash(vec2 p) {
    vec3 a = fract(p.xyx * vec3(.1031,.1030,.0973));
    a += dot(a, a.yzx + 33.33);
    return fract((a.x + a.y) * a.z);
}
float noise(vec2 p) {
    vec2 q = floor(p), r = fract(p); r *= r*(3.0-2.0*r);
    return mix(mix(hash(q),hash(q+vec2(1,0)),r.x),
        mix(hash(q+vec2(0,1)),hash(q+1.0),r.x),r.y);
}
vec3 stars(vec2 p, float grid, float bright) {
    vec2 square = p*grid, id = floor(square);
    float value = hash(id-5.);
    if (value < .957) return vec3(0);
    vec2 d = fract(square) - .16 - .68*vec2(hash(id),hash(id+9.));
    float r = length(d)*600.0/grid;
    float size = .6 + .45 * hash(id+5.);
    float a = exp(-r*r*5./size) + .08 * exp(-r*1.2);
    if (value > .995) a += .7 * exp(-4.*r);
    return mix(vec3(.26,.55,1.),vec3(.99,.83,.68),hash(id+2.))*bright*a;
}
void fragment() {
    vec3 ray = normalize((INV_PROJECTION_MATRIX * vec4(ndc, 0., 1.)).xyz);
    vec2 p = ray.xy / -ray.z * 2.5;
    vec3 dir = mat3(INV_VIEW_MATRIX) * ray;
    vec2 uv = vec2(atan(dir.x,dir.z),asin(dir.y)) * 1.42;
    float milky = noise(uv*3.)*.45 + noise(uv*9.)*.28 + noise(uv*23.)*.16 + noise(uv*48.)*.08 + noise(uv*120.)*.03;
    float band = exp(-abs(dir.y - .38*dir.x - .14 + .13*milky)*5.);
    vec3 sky = vec3(.0014,.003,.009) + vec3(.007,.02,.043)*(.68+.32*p.y);
    sky += vec3(.016,.029,.052)*milky*milky;
    sky += mix(vec3(.023,.06,.102),vec3(.086,.036,.13),milky)*band*pow(milky,2.5)*2.5;
    sky *= .23;
    sky += stars(uv,22.,1.45) + stars(uv+1.978,67.,.61) + stars(uv,143.,.25)*(band+.36);
    // A single distant moon in world space. The same sunlight shades both spheres.
    float phase = .695 + time_s*.00054;
    vec3 moon = normalize(vec3(sin(phase),.11*cos(phase),cos(phase)));
    vec3 away = (dir - moon) * 161.;
    float md = length(away);
    if (md < 1.2) {
        vec3 lunar = normalize(away - moon*sqrt(max(0.,1.-md*md)));
        vec2 uv_m = vec2(atan(lunar.x,lunar.z),asin(lunar.y));
        float rock = noise(uv_m*4.)*.26+noise(uv_m*22.)*.18;
        vec3 dust = vec3(.91,.885,.816)*(.97-rock);
        sky = mix(sky,dust*(.028+max(0.,dot(lunar,sun_world))*1.46),1.-smoothstep(.913,1.05,md));
    }
    float solar_distance = length(dir-sun_world);
    sky += vec3(1.,.84,.59)*(3.7*exp(-solar_distance*97.)+.093*exp(-solar_distance*9.));
    sky += vec3(1.,.96,.87)*(1.-smoothstep(.0041,.0053,solar_distance))*4.;
    float edge = max(0.,length(ray.xy)*distance_to_center - radius);
    float solar = smoothstep(-.35,.65,dot(normalize(vec3(ray.xy,.04)),sun));
    vec3 scatter = mix(vec3(.025,.08,.24), vec3(.08,.38,1.2), solar);
    sky += (.19*exp(-edge*.85)+.63*exp(-edge*5.)+1.5*exp(-edge*20.))*scatter;
    float horizon = exp(-abs(dot(dir,sun_world)-.945)*32.);
    sky += vec3(.77,.26,.069)*exp(-edge*4.8)*horizon;
    sky += vec3(.022,.06,.12)*exp(-edge*.26);
    ALBEDO = sky;
}
