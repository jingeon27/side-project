shader_type spatial;
render_mode cull_disabled, unshaded, depth_draw_always;
uniform sampler2D scenery : hint_screen_texture, repeat_disable, filter_linear;
uniform sampler2D scene_depth : hint_depth_texture, repeat_disable, filter_nearest;
uniform sampler2D ripples : repeat_enable, filter_linear_mipmap;
uniform float time_s;
uniform float dusk;
uniform float rain;
uniform int biome;
varying vec2 point;
void vertex() {
    point = VERTEX.xz;
    VERTEX.y += .039*sin(1.8*point.x+time_s*1.2)+.025*cos(1.4*point.y+time_s);
}
void fragment() {
    float z = textureLod(scene_depth,SCREEN_UV,0.).r;
    vec4 behind = INV_PROJECTION_MATRIX * vec4(SCREEN_UV*2.-1.,z,1.);
    float depth = max(.0,VERTEX.z-behind.z/behind.w);
    float x = texture(ripples,point*.041+time_s*vec2(.006,.002)).r;
    float y = texture(ripples,point.yx*.064-vec2(time_s*.003,0.)).r;
    float foam = 1.-smoothstep(.14,.38,depth-(x*y)*.72);
    float angle = pow(1.-clamp(dot(VIEW,NORMAL),0.,1.),3.);
    vec3 color = mix(vec3(.063,.638,.526),vec3(.008,.27,.356),smoothstep(.1,5.,depth));
    color = mix(color,vec3(.45,.78,.94),.92*angle + .07*sin(x*8.));
    if (biome == 1) color *= vec3(.5,.71,.63);
    if (biome == 2) color *= vec3(.9,1.16,.79);
    if (biome == 3) color = mix(color,vec3(.46,.73,.92),.39);
    color *= .84;
    color = mix(color,vec3(.092,.062,.155)+vec3(1.,.42,.12)*pow(angle,2.)*(.37+.23*x),dusk*.9);
    color += rain*.18*smoothstep(.71,.83,texture(ripples,point*.72+vec2(0.,.14*time_s)).r);
    // Short reflection trace. Fade to the sky outside the view or where the ray misses the bank.
    vec2 ripple = vec2(x-.5,y-.5);
    vec3 normal = normalize(NORMAL + vec3(ripple.x*.055,ripple.y*.071,0.));
    vec3 ray = reflect(-VIEW,normal);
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
    ALBEDO = mix(color,vec3(.76,.93,.92),foam*.81);
    ALPHA = clamp(.44+depth*.24+foam*.2+angle,.0,.98);
}
