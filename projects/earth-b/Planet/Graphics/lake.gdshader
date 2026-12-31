shader_type spatial;
render_mode cull_disabled, unshaded, depth_draw_always;
uniform sampler2D scenery : hint_screen_texture, repeat_disable, filter_linear;
uniform sampler2D scene_depth : hint_depth_texture, repeat_disable, filter_nearest;
uniform sampler2D ripples : repeat_enable, filter_linear_mipmap;
uniform sampler2D lake_bed : repeat_disable, filter_linear;
#include "res://Graphics/weather_surface.gdshaderinc"
uniform vec3 solar;
uniform float dusk;
uniform float night;
uniform int biome;
uniform bool cloudy;
uniform float freeze;
uniform float water_level;
uniform float sediment;
uniform float bloom;
uniform float oxygen = 1.;
uniform vec4 takeoff;
uniform vec4 touchdown;
varying vec2 point;
varying float level;

void vertex() {
    point = VERTEX.xz;
    vec2 wave = point - drift*.17;
    float amplitude = (.55+.057*min(16.,length(wind_ms)))*(1.-.88*freeze);
    if (biome == 4) amplitude *= .35;
    VERTEX.y += water_level + amplitude*(.032*sin(1.38*wave.x+.71*wave.y-time_s*.81)
        + .023*cos(1.26*wave.y+time_s*.67));
    level = VERTEX.y;
}

// Each crossing has its own age. The short second crest travels behind the first.
vec3 breach(vec2 at, vec4 event_data) {
    vec2 d = at - event_data.xy;
    float r = length(d);
    float age = event_data.z;
    float ahead = r - .06 - 1.46*age;
    float fade = event_data.w*(1.-smoothstep(.16,2.3,age))/(1.+r*.76);
    float width = .046+.036*age;
    float a = ahead/width;
    float b = (ahead+.19)/width;
    float front = exp(-a*a);
    float wake = exp(-b*b);
    float froth = (1.-smoothstep(.075,.29,r))*(1.-smoothstep(.03,.42,age));
    return vec3(d/max(r,.001)*(front-.61*wake),front+.39*wake+froth)*fade;
}

void fragment() {
    float z = textureLod(scene_depth,SCREEN_UV,0.).r;
    vec4 behind = INV_PROJECTION_MATRIX * vec4(SCREEN_UV*2.-1.,z,1.);
    float gap = max(.0,VERTEX.z-behind.z/behind.w);
    float depth = min(24.,gap/max(VIEW.z,.12));
    float distance_m = length(VERTEX);
    float near_view = 1.-smoothstep(20.,53.,distance_m);
    vec2 advected = point-drift*.29;
    float x = texture(ripples,advected*.041+time_s*vec2(.006,.002)).r;
    float y = texture(ripples,point.yx*.064-drift.yx*.009-vec2(time_s*.003,0.)).r;
    float detail = texture(ripples,point*.136-drift*.021).r;
    vec3 rings = impacts(point,rain,distance_m);
    if (takeoff.w>0.) rings += breach(point,takeoff)*2.1;
    if (touchdown.w>0.) rings += breach(point,touchdown)*2.5;
    vec2 ripple = vec2(x-.5,y-.5)*(.063+.004*length(wind_ms))
        + .021*vec2(detail-.5,.5-detail) + .061*rings.xy;
    ripple *= 1.-.82*freeze;
    vec3 normal = normalize(mat3(VIEW_MATRIX) * vec3(ripple.x,1.,ripple.y));
    vec3 ray = reflect(-VIEW,normal);
    vec3 sky_ray = mat3(INV_VIEW_MATRIX)*ray;
    float cosine = clamp(dot(VIEW,normal),0.,1.);
    float angle = pow(1.-cosine,4.);

    // Only the stationary lake floor controls the shore. A passing fish or reed
    // changes the optical distance without generating false foam or ice.
    float bottom = texture(lake_bed,point/128.+.5).r;
    float far_edge = smoothstep(60.,63.,max(abs(point.x),abs(point.y)));
    float column = max(.0,mix(level-bottom,depth*max(.11,cosine),far_edge));
    float foam = (1.-smoothstep(.015,.16,column+.06*(detail-.5))) *
        smoothstep(.38,.70,x*.56+detail*.44) * (.39+.031*length(wind_ms));

    // Distort the visible bed without pulling shore objects in front of the water.
    vec2 screen_slope = (mat3(VIEW_MATRIX)*vec3(ripple.x,0.,ripple.y)).xy;
    vec2 refracted = SCREEN_UV - screen_slope*min(1.6,depth)*.041;
    float bath_z = textureLod(scene_depth,refracted,0.).r;
    if (bath_z > FRAGCOORD.z) refracted = SCREEN_UV;
    vec3 floor_color = textureLod(scenery,refracted,0.).rgb;
    vec3 in_water = (INV_VIEW_MATRIX * vec4(behind.xyz/behind.w,1.)).xyz;
    float light = (1.-cloud_cover*.88)*(1.-dusk*.91)*(1.-night);
    if (depth<4. && near_view>.01 && light>.03) {
        vec2 bed_uv = in_water.xz*.19;
        float f = texture(ripples,bed_uv+time_s*vec2(.016,.012)).r;
        float g = texture(ripples,bed_uv.yx*.86-time_s*vec2(.009,.021)).r;
        float network = 1.-smoothstep(.0,.066,abs(f-g));
        floor_color *= 1.+.47*network*network*light*near_view*(1.-smoothstep(.6,4.,depth));
    }

    // Mineral runoff, algae and oxygen alter absorption and suspended colour.
    float growth = smoothstep(.25,.94,bloom);
    float stagnant = 1.-smoothstep(.14,.56,oxygen);
    vec3 scatter = vec3(.018,.248,.237);
    if (biome == 1) scatter = vec3(.034,.165,.108);
    if (biome == 2) scatter = vec3(.039,.286,.228);
    if (biome == 3) scatter = vec3(.038,.284,.403);
    if (biome == 4) scatter = vec3(.187,.108,.035);
    if (biome == 5) scatter = vec3(.021,.176,.191);
    scatter = mix(scatter,vec3(.104,.24,.045),.82*growth);
    scatter = mix(scatter,vec3(.142,.105,.032),.6*sediment+.32*stagnant);
    scatter *= (1.-.48*cloud_cover)*(1.-.58*dusk)*(1.-.72*night);
    float haze = .14*sediment+.27*growth+.19*stagnant;
    vec3 attenuation = exp(-depth*(vec3(.62,.29,.235)+vec3(haze)));
    vec3 color = mix(scatter,floor_color,attenuation);

    vec2 sky_uv = sky_ray.xz/(max(0.,sky_ray.y)+.048)*.092 - drift*.00046;
    float reflected_cloud = smoothstep(.64-.37*cloud_cover,.76-.37*cloud_cover,texture(ripples,sky_uv).r);
    vec3 reflection = mix(vec3(.17,.458,.77),vec3(.87,.92,.98),cloudy ? reflected_cloud : 0.);
    reflection *= 1.-.54*cloud_cover;
    reflection = mix(reflection,vec3(.23,.14,.22)+vec3(.67,.28,.08)*angle,dusk*.85);
    reflection = mix(reflection,vec3(.02,.046,.103),night);
    // Short reflection trace. Fade to the sky outside the view or where the ray misses the bank.
    float length_s = .6;
    for (int i = 0; i < 12; i++) {
        vec3 q = VERTEX + ray*length_s;
        vec4 clip = PROJECTION_MATRIX * vec4(q,1.);
        if (clip.w < .001) break;
        vec2 tc = clip.xy / clip.w * .5 + .5;
        if (min(tc.x,tc.y)<0. || max(tc.x,tc.y)>1.) break;
        float test_z = textureLod(scene_depth,tc,0.).r;
        vec4 pos = INV_PROJECTION_MATRIX * vec4(tc*2.-1.,test_z,1.);
        float separation = pos.z/pos.w - q.z;
        if (separation >= -.11 && separation < length_s*.32+.18) {
            float fade = smoothstep(.0,.08,min(min(tc.x,tc.y),min(1.-tc.x,1.-tc.y)));
            reflection = mix(reflection,textureLod(scenery,tc,0.).rgb*vec3(.82,.93,.96),fade*.88);
            break;
        }
        length_s = length_s*1.37+.29;
    }
    color = mix(color,reflection,.105+.85*angle);
    float glint = texture(ripples,vec2(point.x*.017,point.y*.17)+vec2(time_s*.009,0.)).r;
    color += vec3(.22,.24,.26)*smoothstep(.71,.79,(x+y+glint)*.333)*angle*light;
    float spec = pow(clamp(dot(sky_ray,solar),0.,1.),420.);
    color += mix(mix(vec3(1.8,1.61,1.33),vec3(1.43,.53,.14),dusk),vec3(.49,.71,1.),night)*spec*(1.-cloud_cover);
    float slick = smoothstep(.69,.94,bloom)*smoothstep(.42,.72,detail*.51+y*.49);
    color = mix(color,vec3(.185,.28,.063)*(.39+.61*light),slick*.72);
    vec3 pale = vec3(.76,.93,.92)*(1.-.42*cloud_cover-.24*dusk-.28*night);
    color = mix(color,pale,clamp(foam + .28*rings.z,0.,.87));
    if (freeze > .01) {
        float shelf = texture(ripples,point*.088).r;
        float frost = texture(ripples,point*.48+vec2(shelf*.03)).r;
        float rim = 1.65*freeze+.71*(shelf-.62)+.15*frost;
        float ice = (1.-smoothstep(rim-.12,rim+.09,column))*smoothstep(.02,.31,freeze);
        float lace = 1.-smoothstep(.0,.036,abs(frost-.57));
        vec3 frozen = mix(vec3(.12,.249,.351),vec3(.756,.894,.964),clamp(.21+.57*shelf+.21*lace,0.,1.));
        color = mix(color,frozen*(1.-.46*dusk-.19*cloud_cover-.28*night),ice);
    }
    ALBEDO = color;
    ALPHA = .985;
}
