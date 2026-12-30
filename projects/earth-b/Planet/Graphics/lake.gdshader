shader_type spatial;
render_mode cull_disabled, unshaded, depth_draw_always;
uniform sampler2D scenery : hint_screen_texture, repeat_disable, filter_linear;
uniform sampler2D scene_depth : hint_depth_texture, repeat_disable, filter_nearest;
uniform sampler2D ripples : repeat_enable, filter_linear_mipmap;
#include "res://Graphics/weather_surface.gdshaderinc"
uniform vec3 solar;
uniform float dusk;
uniform float night;
uniform int biome;
uniform bool cloudy;
uniform float freeze;
varying vec2 point;
void vertex() {
    point = VERTEX.xz;
    vec2 wave = point - drift*.17;
    float amplitude = (.55+.057*min(16.,length(wind_ms)))*(1.-.88*freeze);
    VERTEX.y += amplitude*(.032*sin(1.38*wave.x+.71*wave.y-time_s*.81)+.023*cos(1.26*wave.y+time_s*.67));
}
void fragment() {
    float z = textureLod(scene_depth,SCREEN_UV,0.).r;
    vec4 behind = INV_PROJECTION_MATRIX * vec4(SCREEN_UV*2.-1.,z,1.);
    float depth = max(.0,VERTEX.z-behind.z/behind.w);
    vec2 advected = point-drift*.29;
    float x = texture(ripples,advected*.041+time_s*vec2(.006,.002)).r;
    float y = texture(ripples,point.yx*.064-drift.yx*.009-vec2(time_s*.003,0.)).r;
    vec3 rings = impacts(point,rain,length(VERTEX));
    vec2 ripple = vec2(x-.5,y-.5)*(.081+.006*length(wind_ms))+.071*rings.xy;
    vec3 normal = normalize(mat3(VIEW_MATRIX) * vec3(ripple.x,1.,ripple.y));
    vec3 ray = reflect(-VIEW,normal);
    vec3 sky_ray = mat3(INV_VIEW_MATRIX)*ray;
    float foam = 1.-smoothstep(.14,.38,depth-(x*y)*.72);
    float angle = pow(1.-clamp(dot(VIEW,normal),0.,1.),3.);
    vec3 color = mix(vec3(.063,.638,.526),vec3(.008,.27,.356),smoothstep(.1,5.,depth));
    vec2 sky_uv = sky_ray.xz/(max(0.,sky_ray.y)+.048)*.092 - drift*.00046;
    float reflected_cloud = smoothstep(.64-.37*cloud_cover,.76-.37*cloud_cover,texture(ripples,sky_uv).r);
    vec3 sky_color = mix(vec3(.17,.458,.77),vec3(.87,.92,.98),cloudy ? reflected_cloud : 0.);
    sky_color *= 1.-.54*cloud_cover;
    color *= 1.-.39*cloud_cover;
    color = mix(color,sky_color,.86*angle+.09);
    if (biome == 1) color *= vec3(.5,.71,.63);
    if (biome == 2) color *= vec3(.9,1.16,.79);
    if (biome == 3) color = mix(color,vec3(.46,.73,.92),.39);
    color *= .84;
    color = mix(color,vec3(.092,.062,.155)+vec3(1.,.42,.12)*pow(angle,2.)*(.37+.23*x),dusk*.9);
    color = mix(color,vec3(.009,.027,.063)+.057*sky_color,night);
    color += vec3(.29,.35,.44)*rings.z*(1.-.54*dusk);
    // Short reflection trace. Fade to the sky outside the view or where the ray misses the bank.
    float length_s = .6;
    for (int i = 0; i < 14; i++) {
        vec3 q = VERTEX + ray*length_s;
        vec4 clip = PROJECTION_MATRIX * vec4(q,1.);
        if (clip.w < .001) break;
        vec2 tc = clip.xy / clip.w * .5 + .5;
        if (min(tc.x,tc.y)<0. || max(tc.x,tc.y)>1.) break;
        float test_z = textureLod(scene_depth,tc,0.).r;
        vec4 pos = INV_PROJECTION_MATRIX * vec4(tc*2.-1.,test_z,1.);
        float gap = pos.z/pos.w - q.z;
        if (gap >= -.11 && gap < length_s*.32+.18) {
            float fade = smoothstep(.0,.08,min(min(tc.x,tc.y),min(1.-tc.x,1.-tc.y)));
            color = mix(color,textureLod(scenery, tc,0.).rgb*vec3(.72,.89,.93),fade*(.19+.58*angle));
            break;
        }
        length_s = length_s*1.34+.27;
    }
    float glint = texture(ripples,vec2(point.x*.017,point.y*.17)+vec2(time_s*.009,0.)).r;
    color += vec3(.18,.21,.23)*smoothstep(.68,.77,glint)*angle;
    color += vec3(.58,.66,.68)*smoothstep(.71,.79,(x+y+glint)*.333)*angle;
    float spec = pow(clamp(dot(sky_ray,solar),0.,1.),420.);
    color += mix(mix(vec3(1.8,1.61,1.33),vec3(1.43,.53,.14),dusk),vec3(.49,.71,1.),night)*spec*(1.-cloud_cover);
    vec3 pale = vec3(.76,.93,.92)*(1.-.42*cloud_cover-.24*dusk);
    color = mix(color,pale,foam*(.45+.31*x));
    float ice = 0.;
    if (freeze > .01) {
        // Ice first forms on shallow banks. The frost pattern stays anchored
        // while the wind continues to move the water in the deeper channel.
        float shelf = texture(ripples,point*.088).r;
        float frost = texture(ripples,point*.48+vec2(shelf*.03)).r;
        float water_column = depth * clamp(dot(VIEW,normal),.11,1.);
        float rim = 1.65*freeze+.71*(shelf-.62)+.15*frost;
        ice = (1.-smoothstep(rim-.12,rim+.09,water_column))*smoothstep(.02,.31,freeze);
        float lace = 1.-smoothstep(.0,.036,abs(frost-.57));
        vec3 frozen = mix(vec3(.12,.249,.351),vec3(.756,.894,.964),clamp(.21+.57*shelf+.21*lace,0.,1.));
        color = mix(color,frozen*(1.-.46*dusk-.19*cloud_cover),ice);
    }
    ALBEDO = color*(1.-night*.36);
    ALPHA = clamp(.44+depth*.24+foam*.2+angle+.54*ice,.0,.98);
}
