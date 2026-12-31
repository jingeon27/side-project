shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never;
#include "res://Graphics/underwater.gdshaderinc"
varying vec4 fleck;

void vertex() {
    vec4 seed = INSTANCE_CUSTOM;
    vec3 p = MODEL_MATRIX[3].xyz;
    float t = time_s * (.68+seed.y*.42);
    float weight = seed.w;
    bool bubble = seed.r<.035;
    if (bubble) {
        float height = mod(t*.48 + seed.y*15.,6.2);
        p = vec3(-.68+.31*(seed.b-.5)+.26*current*height,.115+height,1.28+.21*(seed.w-.5));
        p.xz += .067*vec2(sin(t*2.6+seed.r*140.),cos(t*1.83));
        weight = decay.w*decay.y*1.67;
    } else {
        p.x = mod(p.x+8.+t*current*.39,16.)-8.;
        p.z += .27*sin(.58*t+p.x*.4);
        p.y = .07+mod(p.y-.071*t*seed.b,5.)+.068*cos(t+p.z);
        if (seed.r<.27) {
            p.y *= .073;
            p.y += .029+.21*current*max(0.,sin(t+seed.g*17.));
            weight *= decay.x*2.4;
        }
    }
    float size = bubble ? mix(.009,.027,seed.y) : .006+.021*pow(seed.g,3.);
    vec3 view = (VIEW_MATRIX*vec4(p,1.)).xyz;
    VERTEX = view + vec3(VERTEX.xy*size,0.);
    MODELVIEW_MATRIX = mat4(1.);
    float fade = smoothstep(.25,1.1,-view.z)*(1.-smoothstep(5.,11.,-view.z));
    fleck = vec4(seed.r,seed.b,weight*fade,.49+.35*sin(t*1.56+seed.r*8.));
}
void fragment() {
    vec2 q = (UV-.5)*2.;
    float r = length(q);
    bool bubble = fleck.r<.035;
    float opacity = bubble ? smoothstep(.63,.96,r) : 1.-smoothstep(.13,1.,r);
    opacity *= 1.-smoothstep(.87,1.,r);
    vec3 tone = mix(vec3(.69,.87,.8),vec3(.79,.61,.28),fleck.y*decay.x);
    ALBEDO = bubble ? vec3(.84,.97,1.) : tone;
    ALPHA = clamp(opacity*fleck.z*fleck.w,0.,.71);
}
