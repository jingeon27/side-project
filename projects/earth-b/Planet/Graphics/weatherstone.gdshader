shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
uniform sampler2D cliff : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D lichen : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float snow;
uniform float wet;
uniform float dryness;
varying vec3 rock_point;
varying vec3 rock_normal;
void vertex() {
    vec3 v = VERTEX;
    float phase = MODEL_MATRIX[3].x * 3.25;
    float facet = .08*sin(v.x*6.+v.y*4.+phase)+.055*sin(v.z*7.-v.x*4.);
    VERTEX *= 1.+facet;
    VERTEX.y = min(VERTEX.y,.53+.13*VERTEX.x);
    VERTEX.x += .21*VERTEX.y;
    rock_point = (MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    rock_normal = normalize(MODEL_NORMAL_MATRIX*NORMAL);
}
void fragment() {
    vec3 n = normalize(rock_normal);
    vec3 w = pow(abs(n),vec3(4.));
    w /= max(.01,w.x+w.y+w.z);
    vec3 p = rock_point*.45;
    vec3 stone = texture(cliff,p.zy).rgb*w.x+texture(cliff,p.xz).rgb*w.y+texture(cliff,p.xy).rgb*w.z;
    vec3 moss = texture(lichen,p.xz*.87+p.y*.26).rgb;
    float top = smoothstep(.18,.84,n.y + .39*moss.g);
    float growth = top*(1.-dryness)*smoothstep(.079,.242,moss.g + .11*stone.r);
    float damp = max(wet,1.-smoothstep(.05,.68,rock_point.y));
    vec3 mineral = mix(vec3(.82,.86,.918),vec3(1.43,.91,.57),dryness*dryness);
    vec3 color = mix(stone*mineral+.018,moss*vec3(.47,.69,.36),growth*.73);
    ALBEDO = mix(color*(1.-.4*damp),vec3(.73,.81,.91),smoothstep(.03,.79,snow)*top);
    ROUGHNESS = mix(.89,.38,damp);
}
