shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled;
uniform vec4 tint : source_color = vec4(1.);
uniform float length_m = .02;
uniform float layer;
uniform bool agouti = false;
uniform bool rest_coordinates = false;
varying vec3 local;
varying vec3 axis;

float hash(vec3 p) {
    p = fract(p * vec3(.1031,.11369,.13787));
    p += dot(p, p.yzx + 19.19);
    return fract((p.x+p.y)*p.z);
}
void vertex() {
    local = rest_coordinates ? vec3(UV, UV2.x) : VERTEX;
    axis = NORMAL;
    VERTEX += length_m*layer*COLOR.a*(NORMAL*vec3(.8,.54,.8)+vec3(.0,-.34,-.32));
}

void fragment() {
    // Keep strands locked to the animal as it turns. Their length follows the nap, not screen space.
    vec3 p = local*vec3(335.,232.,146.);
    p.y -= .54*p.z;
    float tuft = hash(floor(p*.40));
    float strand = hash(floor(p));
    float clarity = 1.-smoothstep(1.8,6.8,length(VERTEX));
    float glancing = 1.-abs(dot(normalize(NORMAL),VIEW));
    if (layer > .0 && (.74*strand+.26*tuft < .37+.43*layer || glancing < .7*(1.-clarity))) discard;
    vec3 base = tint.rgb * pow(max(COLOR.rgb,vec3(.0)),vec3(2.2));
    float hair = mix(1.,mix(.9,1.11,tuft)*mix(.84,1.16,strand), .16+.84*clarity);
    if (agouti) {
        // Banded guard hairs over a lighter undercoat, combed towards the hips.
        vec3 lay = p * vec3(.52,.32,.17);
        lay.y += .63*lay.z + .69*sin(lay.x*.47);
        float fringe = hash(floor(lay));
        float band = smoothstep(.13,.56,layer) * (1.-smoothstep(.63,.94,layer));
        float tips = smoothstep(.48,.94,layer);
        hair *= 1.+(.21+.48*clarity)*(fringe-.5)+.24*band-.38*tips;
        base *= mix(vec3(.92,.96,1.04),vec3(1.09,1.03,.94),fringe);
    }
    float sheen = pow(1.-clamp(dot(normalize(NORMAL), VIEW),0.,1.),3.);
    ALBEDO = base * hair * (.83+.17*axis.y+.13*layer);
    ROUGHNESS = .81;
    SPECULAR = .16;
    BACKLIGHT = base * (.05 + .25*sheen);
    RIM = .16*sheen;
    RIM_TINT = .9;
}
