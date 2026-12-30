shader_type spatial;
render_mode unshaded, fog_disabled;
#include "res://Graphics/atmosphere.gdshaderinc"
uniform sampler2D albedo_atlas : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D topography : repeat_enable, filter_linear_mipmap;
uniform sampler2D hydrography : repeat_enable, filter_linear_mipmap_anisotropic;
uniform float season;
uniform sampler2D activity : repeat_enable, filter_linear;
uniform vec3 target;
uniform vec3 camp_site;
uniform vec3 visitors[7];
uniform int visitor_count;
uniform vec3 blessing;
uniform vec3 blessing_color : source_color;
uniform float pulse=5.;
uniform float focus = 0.0;
uniform vec3 origin;
uniform vec3 destination;
uniform float route_age = 8.;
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
    vec2 dd = vec2(.000232,0.);
    float dx = texture(topography,uv + dd).r - texture(topography,uv - dd).r;
    float dy = texture(topography,uv + dd.yx*2.).r - texture(topography,uv - dd.yx*2.).r;
    vec3 east = normalize(vec3(n.z,0,-n.x));
    vec3 north = cross(n,east);
    vec3 mountain = normalize(n + (-dx * east + dy * north)*.00064);
    vec3 chart = texture(albedo_atlas,uv).rgb;
    vec4 life = texture(activity,uv);
    vec2 inland = texture(hydrography,uv).rg;
    vec4 sky = climate(uv);
    float temp = sky.b * 127.5 - 64.;
    float noise = texture(weather, uv*17.).r;
    float blocks = texture(weather, uv*57.).r;
    float wave = texture(weather,uv*44. + vec2(time_s*.003,0.)).r;
    float grain = noise*.60 + blocks*.4 - .5;
    float winter = smoothstep(.21,.71,abs(n.y)) * (.5 - .5*season*sign(n.y));
    float vegetation = clamp((chart.g-chart.r*.73)*13.,0.,1.);
    vec3 land = chart * vec3(1.32,1.45,1.13);
    land = mix(land,land * vec3(.84,1.18,.96)+vec3(.019,.12,.028),vegetation*.74);
    land = mix(land,vec3(.026,.218,.085),life.r*.38);
    land = mix(land,vec3(.55,.44,.12),life.a*.28);
    // Riparian growth, canopy senescence and drainage use the same georeferenced basins.
    land = mix(land,land*vec3(1.34,.82,.62)+vec3(.059,.014,.003),winter*vegetation*.73);
    land *= 1.-.135*sky.g;
    float stream = smoothstep(.018,.64,inland.r);
    vec3 lake = mix(vec3(.028,.23,.215),vec3(.012,.103,.202),inland.r);
    float glint = max(0.,dot(reflect(-sunlight,n),eye));
    lake += vec3(.38,.52,.62)*pow(glint,32.)*(.39+wave);
    float frost = 1.-smoothstep(-14.,-2.,temp+12.*grain);
    land = mix(land,mix(lake,vec3(.46,.66,.74),frost),stream);
    float height_ice = smoothstep(3660.,5960.,h+grain*1500.) * (1.-.39*stream);
    float sheet = smoothstep(.06,.67,sky.a+.34*grain) * smoothstep(.01,.11,sky.a);
    float caps = max(height_ice,max(inland.g,sheet));
    vec3 snow = mix(vec3(.49,.669,.823),vec3(.965,.982,1.),clamp(.55+grain*1.54,0.,1.));
    land = mix(land,snow,caps);
    // Small shelves have a blue-green suspended sediment fringe. Deeper basins stay dark.
    float shallow = exp(min(0.,h)*.0044);
    vec3 sea = mix(vec3(.0018,.022,.088),vec3(.008,.111,.276),clamp((h+7400.)/7180.,0.,1.));
    vec3 shelf = mix(vec3(.018,.233,.351),vec3(.074,.493,.473),clamp(.72-.7*abs(n.y)+grain,0.,1.));
    sea = mix(sea,shelf,shallow*.83);
    float sparkle = pow(glint,92.) * (.49+wave*wave*1.45) + .103*pow(glint,15.);
    sea += sparkle * vec3(.68,.8,.86);
    float polar = smoothstep(.86,.965,abs(n.y));
    float floes = smoothstep(.0,.20,polar*(frost+.35*grain+.25)-.34);
    sea = mix(sea,mix(vec3(.32,.59,.68),snow,.72),floes);
    float base_light = dot(n,sunlight);
    float relief = max(.0,dot(mountain,sunlight));
    land *= clamp(1.+.81*(relief-max(0.,base_light)),.52,1.54);
    vec3 color = mix(sea,land,coast);
    float cloud_shadow = cloudy ? vapor(normalize(n+sunlight*.013/max(.38,base_light))) : 0.;
    color *= 1.-.39*cloud_shadow;
    float daylight = smoothstep(-.22,.32,base_light);
    vec3 diffuse = color * (.018+daylight*(.25+max(0.,base_light)*1.1));
    diffuse += color*vec3(.10,.17,.28)*(1.-daylight);
    // Project lights around each settlement centre. A nearest sample prevents interpolation from
    // painting square city blocks across empty cells. The atlas still blends forest cover and fields.
    vec2 grid = uv * vec2(128., 64.);
    vec2 district = fract(grid) - .5;
    float town = textureLod(activity, (floor(grid)+.5)/vec2(128.,64.), 0.).g;
    vec2 offset = district * vec2(length(n.xz), 1.);
    float extent = .29 + .71*town;
    vec2 local = offset / extent;
    vec2 warped = local + .19*(vec2(noise,blocks)-.5);
    float fringe = 1.-smoothstep(.27,.49,max(abs(district.x),abs(district.y)));
    float core = exp(-dot(local,local)*102.);
    float suburban = exp(-dot(warped,warped)*18.);
    float lamps = smoothstep(.47, .70, blocks)*smoothstep(.31,.62,noise);
    float road = exp(-3600.*pow(abs(local.y+.32*local.x+.032*sin(18.*local.x)),2.));
    float network = 1.3*core + suburban*(.105 + 2.65*lamps + .64*road);
    vec3 light = mix(vec3(1., .39, .095), vec3(1., .84, .53), blocks);
    diffuse += light * town * fringe * coast * (1.-daylight) * network;
    // Curtains of light track a tilted magnetic axis, only visible on the night side.
    float magnetic = abs(dot(n,normalize(vec3(-.153,.98,.054))));
    float curtain = texture(weather,uv*vec2(6.,2.)+vec2(time_s*.009,0.)).r;
    float arc = magnetic-.926-.045*(curtain-.48)-.017*sin(uv.x*TAU*5.+time_s*.18);
    float glow = exp(-abs(arc)*110.)*(1.-smoothstep(-.58,-.07,base_light));
    diffuse += mix(vec3(.33,.047,.63),vec3(.031,.85,.54),smoothstep(-.009,.004,arc))*glow*curtain*.78;
    float facing = clamp(dot(n,eye),0.,1.);
    float rim = pow(1.-facing,3.5);
    diffuse = mix(diffuse,vec3(.065,.285,.66),.115*daylight*pow(1.-facing,1.6));
    float twilight = exp(-abs(base_light+.029)*14.);
    diffuse += vec3(.94,.308,.064)*twilight*(.046+.87*rim);
    diffuse += vec3(.075,.36,.94)*rim*(.15+1.25*daylight);
    diffuse += vec3(.28,.69,1.)*pow(1.-facing,13.)*(.42+daylight);
    diffuse += vec3(.94,.56,.22)*town*.85*core*coast;
    float camp = length(n - camp_site);
    float breath = .5 + .5 * sin(time_s * 3.4);
    diffuse += vec3(1.,.72,.26) * (1.35 + breath) * exp(-camp * camp * 16800.);
    diffuse += vec3(1.,.83,.48) * .49 * (1.-breath) * (1.-smoothstep(.001,.003,abs(camp - .01 - .031*breath)));
    for (int i=0;i<visitor_count;i++) {
        float separation = length(n-visitors[i]);
        float line = 1.-smoothstep(.0004,max(.003, fwidth(separation)*1.3),abs(separation-.018));
        diffuse += vec3(.075,.88,.93) * (.85*line + (1.+.4*breath)*exp(-separation*separation*31000.));
    }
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
    if (route_age < 7.5) {
        // Project the short spherical arc onto the globe and keep a constant pixel width as the camera moves.
        vec3 axis = normalize(cross(origin, destination));
        vec3 eastward = cross(axis, origin);
        float angle = atan(dot(destination, eastward), dot(destination, origin));
        float t = clamp(atan(dot(n, eastward), dot(n, origin)) / max(angle, .0001), 0., 1.);
        float progress = smoothstep(.9, 2.9, route_age);
        float along = min(t, progress) * angle;
        vec3 track = origin * cos(along) + eastward * sin(along);
        float width = max(.00056, length(fwidth(n)) * .54);
        float path = 1. - smoothstep(width * .5, width * 2.1, length(n - track));
        float dotlight = exp(-dot(n-origin, n-origin) * 17500.);
        float beacon = exp(-dot(n-track, n-track) * 9000.) * (1. - smoothstep(.0, .12, abs(t-progress)));
        float opacity = smoothstep(.48, 1., route_age) * (1. - smoothstep(5.5, 7.5, route_age));
        diffuse += vec3(1., .61, .19) * opacity * (path*.87 + dotlight*1.4 + beacon*1.65);
    }
    ALBEDO = diffuse;
}
