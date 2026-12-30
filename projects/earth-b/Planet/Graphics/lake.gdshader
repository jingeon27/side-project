shader_type spatial;
render_mode cull_disabled, unshaded, depth_draw_always;
uniform sampler2D scene_depth : hint_depth_texture, repeat_disable, filter_nearest;
uniform sampler2D ripples : repeat_enable, filter_linear_mipmap;
uniform float time_s;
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
    color += vec3(.25,.35,.35)*smoothstep(.79,.89,x*y*1.7);
    color += vec3(1.45,1.49,1.45)*smoothstep(.69,.754,(x+y)*.5)*angle;
    ALBEDO = mix(color,vec3(.76,.93,.92),foam*.81);
    ALPHA = clamp(.44+depth*.24+foam*.2+angle,.0,.98);
}
