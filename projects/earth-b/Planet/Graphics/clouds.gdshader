shader_type spatial;
render_mode unshaded, depth_draw_never, fog_disabled;
#include "res://Graphics/atmosphere.gdshaderinc"
varying vec3 sphere;
void vertex() { sphere = normalize(VERTEX); }
void fragment() {
    vec3 n = normalize(sphere);
    float alpha = vapor(n);
    float diff = vapor(normalize(n+sunlight*.0045));
    float side = .5+.5*dot(n,sunlight);
    float light = smoothstep(.39,.72,side);
    vec3 white = mix(vec3(.044,.095,.18),vec3(.89,.966,1.),light);
    ALBEDO = white*(.63+.41*side+.36*(alpha-diff));
    ALPHA = alpha*(.45+.4*light);
}
