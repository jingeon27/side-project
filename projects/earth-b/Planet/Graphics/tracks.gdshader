shader_type spatial;
render_mode unshaded, depth_draw_never, cull_disabled, shadows_disabled;
uniform int kind;
uniform float age;
uniform float pack;
varying float opacity;
varying float frost;

void vertex() {
    vec4 mark = INSTANCE_CUSTOM;
    frost = mark.w;
    float weathering = age-mark.x;
    opacity = (1.-smoothstep(3.,32.,weathering)) * mark.z;
    opacity *= 1.-smoothstep(.06,.34,abs(pack-mark.y));
    VERTEX.y += .075*(pack-mark.y);
}
float oval(vec2 point, vec2 radius) {
    vec2 p = point/radius;
    return 1.-smoothstep(.53,1.,dot(p,p));
}
float imprint(vec2 p) {
    p.x = abs(p.x);
    if (kind == 0) {
        // Paired, tapered halves of a cloven hoof.
        p.x -= .265+.078*p.y;
        return oval(p,vec2(.227,.685));
    }
    if (kind == 1) {
        float pad = oval(p-vec2(.0,.20),vec2(.51,.395));
        float toes = max(oval(p-vec2(.193,-.43),vec2(.17,.243)),
                         oval(p-vec2(.537,-.22),vec2(.144,.216)));
        return max(pad,toes);
    }
    if (kind == 3) {
        float foot = oval(p,vec2(.89,.84));
        float nail = max(oval(p-vec2(.0,-.72),vec2(.172,.155)),
                         oval(p-vec2(.38,-.62),vec2(.163,.147)));
        return max(foot,nail);
    }
    return max(oval(p-vec2(.0,-.328),vec2(.69,.495)),
               oval(p-vec2(.0,.37),vec2(.523,.44)));
}
void fragment() {
    vec2 p = UV*2.-1.;
    float depth = imprint(p);
    float lip = max(0.,imprint(p-vec2(.053,.064))-depth);
    ALBEDO = mix(vec3(.041,.024,.009),vec3(.092,.145,.207),frost) + lip*vec3(.48,.54,.55)*frost;
    ALPHA = opacity * (.67*depth+.48*lip);
}
