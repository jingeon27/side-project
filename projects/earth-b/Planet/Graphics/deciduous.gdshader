shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx;
#include "res://Graphics/deciduous_motion.gdshaderinc"
uniform sampler2D blade : filter_linear_mipmap_anisotropic,repeat_disable;
uniform float season;
varying vec3 traits;
varying float face_up;
varying float height;

void vertex() {
    traits = INSTANCE_CUSTOM.xyz;
    height = VERTEX.y;
    face_up = normalize(MODEL_NORMAL_MATRIX*NORMAL).y;
    vec3 point = flex_limb(VERTEX,MODEL_MATRIX,INSTANCE_CUSTOM);
    float flex = clamp(UV.y*2.-step(.5,UV.y),0.,1.);
    float flutter = dot(MODEL_MATRIX[3].xz, vec2(.34,.17))+UV2.x*TAU + clock_s*3.6;
    point += NORMAL * (.009+.0017*length(wind_ms))*sin(flutter)*flex*step(.05,length(point));
    VERTEX = point;
}

void fragment() {
    vec4 stamp = texture(blade,UV,-.36);
    vec3 relief = stamp.rgb/max(.062,stamp.a);
    float exposure = clamp(UV2.y*.62 + .21*face_up + .24*smoothstep(1.6,6.3,height),.24,1.);
    // Stagger neighbouring trees, then vary individual leaves within each shoot.
    float phase = fract(season+(traits.y-.5)*.039);
    float timing = UV2.x*.59 + relief.g*.41;
    float drop = .257+.117*timing;
    float bud = .647+.103*timing;
    float open = 1.-smoothstep(drop-.011,drop+.006,phase)+smoothstep(bud-.014,bud+.011,phase);
    float spring = smoothstep(.56,.648,phase)*(1.-smoothstep(.731,.883,phase));
    float change = phase+.047*(.5-timing)+.039*(exposure-.68);
    float fall = smoothstep(.128,.241,change)*(1.-smoothstep(.416,.51,phase));
    float hue = clamp(traits.x+.31*(timing-.5)+.081*relief.b+.17*(relief.g-.5),0.,1.);
    vec3 amber = mix(vec3(.46,.032,.008),vec3(.845,.197,.024),smoothstep(.05,.56,hue));
    amber = mix(amber,vec3(.889,.549,.053),smoothstep(.44,.973,hue));
    vec3 mature = mix(vec3(.018,.081,.024),vec3(.204,.367,.046),.21*traits.z+.13*timing+.31*relief.g+.35*exposure);
    vec3 pigment = mix(mature,vec3(.341,.565,.109),spring*.68);
    pigment = mix(pigment,amber,fall);
    float flutter_shade = .46+.81*relief.r+.199*relief.b;
    pigment *= flutter_shade*(.46+.75*exposure)*(1.-.17*wet);
    pigment = mix(pigment,vec3(.69,.79,.884),smoothstep(.1,.87,snow)*smoothstep(.2,.88,face_up));
    ALBEDO = pigment;
    BACKLIGHT = pigment * (.31+.22*spring);
    AO = .58+.42*exposure;
    ROUGHNESS = .77-.25*wet;
    SPECULAR = .26;
    vec3 vertical = mat3(VIEW_MATRIX)*vec3(0.,1.,0.);
    NORMAL = normalize(NORMAL + vertical*.29);
    ALPHA = stamp.a * open;
    ALPHA_SCISSOR_THRESHOLD = .389;
}
