shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_disabled;
uniform float wind;
uniform float drought;
uniform int biome;
varying float sun;
void vertex(){
    vec3 center = MODEL_MATRIX[3].xyz;
    float sway = sin(center.z*.75+wind*1.7+center.x*.36)+.49*sin(wind*3.8+center.z);
    VERTEX.x += .098*sway*UV.y*UV.y;
    sun = .69 + .21*sin(center.x*.87 + center.z*.56) + .12*sway;
    NORMAL = vec3(.0,1.,.0);
}
void fragment() {
    vec3 base = mix(vec3(.039,.122,.027),vec3(.37,.59,.058),UV.y) * (sun+.23);
    base = mix(base,base*vec3(1.55,.82,.75),drought);
    base *= vec3(.86,.79,1.17);
    if (biome == 1) base *= vec3(.43,.84,1.5);
    if (biome == 2 || biome == 4) base = mix(vec3(.132,.073,.024),vec3(.78,.54,.148),UV.y)*(.77+sun*.57);
    if (biome == 3) base = mix(base,vec3(.72,.81,.89),.68);
    if (biome == 5) base *= vec3(.78,.68,1.6);
    ALBEDO = base * COLOR.rgb;
    BACKLIGHT = vec3(.12,.16,.025);
    ROUGHNESS = .9;
}
