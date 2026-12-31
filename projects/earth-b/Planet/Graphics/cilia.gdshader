shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;
uniform float time_s;
void vertex(){
    float t = time_s*1.4 + INSTANCE_CUSTOM.g*49.;
    float x = VERTEX.x;
    VERTEX.yz *= (.87-.18*x+.065*sin(x*8.-t*2.3));
    VERTEX.y += .18*sin(x*3.+t*2.);
    VERTEX.x += .032*UV.y*sin(t*11.+28.*UV.x);
    VERTEX.y += .05*UV.y*cos(t*11.+28.*UV.x);
}
void fragment(){
    ALBEDO = vec3(.38,1.12,1.16);
    ALPHA = .51*pow(1.-UV.y,.75);
}
