shader_type spatial;
render_mode unshaded, fog_disabled;
#include "res://Graphics/atmosphere.gdshaderinc"
uniform sampler2D albedo_atlas : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D topography : repeat_enable, filter_linear_mipmap;
uniform sampler2D activity : repeat_enable, filter_linear;
uniform vec3 target;
uniform vec3 blessing;
uniform vec3 blessing_color : source_color;
uniform float pulse=5.;
uniform float focus = 0.0;
uniform float reach = 0.;
uniform vec3 marker : source_color = vec3(.53,1.,.89);
varying vec3 sphere;

void vertex() {
    sphere = normalize(VERTEX);
    float meters = textureLod(topography,coordinates(sphere),0.).r;
    VERTEX += sphere * clamp(meters,0.,9000.)*.000018;
}
void fragment() {
    vec3 n = normalize(sphere);
    vec3 eye = normalize(CAMERA_POSITION_WORLD - n*10.);
    vec2 uv = coordinates(n);
    float h = texture(topography,uv).r;
    float coast = smoothstep(-23.,24.,h);
    vec2 dd = vec2(.00038,0.);
    float dx = texture(topography,uv + dd).r - texture(topography,uv - dd).r;
    float dy = texture(topography,uv + dd.yx).r - texture(topography,uv - dd.yx).r;
    vec3 east = normalize(vec3(n.z,0,-n.x));
    vec3 north = cross(n,east);
    vec3 mountain = normalize(n + (-dx * east + dy * north)*.00064);
    vec3 chart = texture(albedo_atlas,uv).rgb;
    vec4 life = texture(activity,uv);
    float vegetation = clamp((chart.g-chart.r*.73)*13.,0.,1.);
    vec3 land = chart * vec3(1.32,1.45,1.13);
    land = mix(land,land * vec3(.84,1.18,.96)+vec3(.019,.12,.028),vegetation*.74);
    land = mix(land,vec3(.026,.218,.085),life.r*.38);
    land = mix(land,vec3(.55,.44,.12),life.a*.28);
    land = mix(land,vec3(.70,.78,.84),smoothstep(3500.,6300.,h)*.68);
    float shallow = exp(min(0.,h)*.0044);
    vec3 sea = mix(vec3(.003,.046,.156),vec3(.011,.158,.32),clamp((h+7000.)/6800.,0.,1.));
    sea = mix(sea,vec3(.021,.47,.47),shallow*.68);
    float wave = texture(weather,uv*44. + vec2(time_s*.003,0.)).r;
    float sparkle = pow(max(0.,dot(reflect(-sunlight,n),eye)),75.) * (.62+wave*.76);
    sea += sparkle * vec3(.46,.69,.76);
    float base_light = dot(n,sunlight);
    float relief = max(.0,dot(mountain,sunlight));
    land *= mix(.58,1.36,relief);
    float ice = max(smoothstep(.946,.997,abs(n.y))*.92, step(.53,chart.b)*step(.5,chart.r));
    vec3 color = mix(mix(sea,land,coast), max(chart,vec3(.58,.72,.83)),ice);
    float cloud_shadow = cloudy ? vapor(normalize(n+.012*sunlight)) : 0.;
    color *= 1.-.39*cloud_shadow;
    float daylight = smoothstep(-.22,.32,base_light);
    vec3 diffuse = color * (.018+daylight*(.25+max(0.,base_light)*1.1));
    diffuse += color*vec3(.10,.17,.28)*(1.-daylight);
    float blocks=texture(weather,uv*62.).r;
    diffuse += vec3(1.,.59,.155)*life.g*(1.-daylight)*coast*(.14+3.2*smoothstep(.56,.73,blocks));
    diffuse = mix(diffuse,vec3(.07,.39,.79),life.b*.39);
    float facing = clamp(dot(n,eye),0.,1.);
    float rim = pow(1.-facing,3.5);
    diffuse = mix(diffuse,vec3(.065,.285,.66),.115*daylight*pow(1.-facing,1.6));
    diffuse += vec3(.075,.36,.94)*rim*(.15+1.25*daylight);
    diffuse += vec3(.28,.69,1.)*pow(1.-facing,13.)*(.42+daylight);
    vec2 offset = (fract(uv*vec2(128.,64.))-.5)*vec2(length(n.xz),1.);
    diffuse += vec3(.94,.56,.22)*life.g*.85*exp(-dot(offset,offset)*100.)*coast;
    float d = length(n-target);
    float ring = (1.-smoothstep(.0005,.003,abs(d-.025)))*.9+.85*exp(-d*d*25000.);
    diffuse += marker*ring*focus;
    if (reach > 0. && focus > 0.) {
        vec2 delta = abs(uv - coordinates(target));
        float range = length(vec2(min(delta.x, 1.-delta.x)*128., delta.y*64.));
        float rim_width = max(.06, fwidth(range));
        float edge = 1. - smoothstep(.0, rim_width, abs(range-reach));
        diffuse += marker * (.36*edge + .087*coast*(1.-smoothstep(reach-.6,reach,range)));
    }
    if (pulse<2.5) {
        float wavefront=abs(length(n-blessing)-.085*mod(pulse,1.25));
        diffuse += blessing_color*(1.-smoothstep(.0,.006,wavefront))*(1.-pulse/2.5);
    }
    ALBEDO = diffuse;
}
