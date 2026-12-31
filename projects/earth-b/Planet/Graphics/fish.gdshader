shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
uniform int biome;
varying vec3 body;
varying float tint;

void vertex() {
    body = VERTEX;
    tint = INSTANCE_CUSTOM.b;
    float tail = smoothstep(-.125,.33,VERTEX.z);
    float phase = INSTANCE_CUSTOM.r*6.283185 - VERTEX.z*11.;
    float stroke = .045 + .042*INSTANCE_CUSTOM.a;
    float turn = INSTANCE_CUSTOM.g - .5;
    VERTEX.x += tail*(sin(phase)*stroke + .17*turn);
    VERTEX.z -= .018*tail*abs(sin(phase));
    NORMAL.z += NORMAL.x * tail * cos(phase) * stroke * 11.;
    if (UV.x>.5 && UV.x<1.5) {
        VERTEX.y += sin(phase+.4)*.18*abs(body.x);
    }
    NORMAL = normalize(NORMAL);
}

void fragment() {
    vec3 pigment = COLOR.rgb;
    if (UV.x < .5) {
        vec3 back = mix(vec3(.015,.043,.042),vec3(.057,.12,.072),tint);
        vec3 flank = mix(vec3(.29,.41,.37),vec3(.57,.49,.263),tint);
        if (biome == 1) flank = mix(flank,vec3(.06,.38,.47),.52);
        if (biome == 2) flank = mix(flank,vec3(.56,.233,.044),.57);
        vec3 scales = mix(flank,back,smoothstep(-.013,.046,body.y));
        pigment = mix(scales,vec3(.73,.76,.67),1.-smoothstep(-.048,-.013,body.y));
        float stripe = 1.-smoothstep(.003,.017,abs(body.y-.002));
        float bars = smoothstep(.52,.96,sin(119.*body.z+2.*tint));
        pigment = mix(pigment,vec3(.57,.177,.137),stripe*.47*smoothstep(-.154,-.085,body.z));
        pigment *= 1. - bars * .37 * smoothstep(-.018,.008,body.y);
        float gill = abs(body.z+.166 + 8.*body.y*body.y);
        pigment *= .54+.46*smoothstep(.0009,.004,gill);
        vec2 p = body.zy*vec2(144.,174.);
        p.x += .5*floor(p.y);
        float grain = cos(6.283185*p.x)*sin(6.283185*p.y);
        float closeup = 1.-smoothstep(.12,1.2,length(fwidth(p)));
        pigment *= 1.+.19*grain*closeup;
    }
    ALBEDO = pigment;
    ROUGHNESS = UV.x > 1.5 ? .16 : .31;
    SPECULAR = .68;
    METALLIC = UV.x < .5 ? .24 : .0;
}
