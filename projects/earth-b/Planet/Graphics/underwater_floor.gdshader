shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
#include "res://Graphics/underwater.gdshaderinc"
uniform sampler2D contact : filter_linear_mipmap, repeat_disable;
uniform sampler2D sand : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D gravel : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
varying vec3 point;
varying vec3 slope;

void vertex() {
    if (UV.x>1.5 && UV.x<2.5) {
        float local = 1.31*time_s + .81*VERTEX.x + .76*VERTEX.z;
        VERTEX.x += (current*.31 + .084*sin(local) + .028*sin(local*1.93))*UV.y;
        VERTEX.z += .068*cos(local*.81)*UV.y;
        NORMAL.x -= .23*UV.y*cos(local);
    }
    point = VERTEX;
    slope = normalize(NORMAL);
}

void fragment() {
    float part = UV.x;
    vec2 p = point.xz;
    float stain = texture(turbulence,p*.24+vec2(.23,.41)).r;
    float grain = texture(turbulence,p*2.1 + point.y*1.56).r;
    vec3 pigment = COLOR.rgb;
    float rough = .77;
    if (part<.5) {
        vec3 sand_tex = texture(sand,p*.45).rgb;
        vec3 stones = texture(gravel,p*.37).rgb;
        float bank = smoothstep(.21,.83,stain+.16*point.y);
        float cover = water_type<.5 ? .49+.42*bank : .64*bank;
        pigment = mix(sand_tex*1.08,stones,cover);
        if (water_type>1.5) pigment = mix(pigment,sand_tex*vec3(1.64,1.09,.82),.41);
        float ripple = .97+.056*sin(point.z*51.+3.*sin(3.6*point.x)+stain*6.);
        pigment *= ripple;
        float silt = smoothstep(.31,.74,stain*.68+grain*.32)*(.11+decay.x*.83);
        pigment = mix(pigment,vec3(.085,.059,.032),silt);
        float mulch = 1. - smoothstep(.055,.46,length((p-vec2(-.68,1.28))*vec2(.64,1.2)));
        pigment = mix(pigment,vec3(.039,.031,.021),mulch*decay.w*(.62+stain*.3));
    } else if (part<1.5) {
        vec3 w = pow(abs(slope),vec3(3.));
        w /= max(.001,w.x+w.y+w.z);
        vec3 stone = texture(rock,point.zy*.59).rgb*w.x + texture(rock,p*.6).rgb*w.y
            + texture(rock,point.xy*.62).rgb*w.z;
        pigment *= .44 + 2.7*stone;
        rough = .83;
        float bump = texture(turbulence,p*1.75+point.y*.48).r;
        NORMAL = normalize(NORMAL+vec3(.56*(grain-.5),.48*(bump-.5),0.));
    } else if (part<2.5) {
        pigment *= .65 + .88*grain;
        BACKLIGHT = pigment*.34;
    } else if (part<4.5) {
        float pores = texture(turbulence,(point.xy+point.z*.83)*7.3).r;
        pigment *= .51 + pores*1.16;
        float bleaching = smoothstep(.53,.99,1.-life.w+.37*life.y);
        pigment = mix(pigment,vec3(.61,.58,.42),bleaching);
        rough = .62;
    } else if (part<5.5) {
        if (UV.y>decay.x) discard;
        float side = abs(part-5.)/.36;
        float branch = abs(fract(COLOR.a*7.-side*.87)-.5);
        float vein = max(1.-smoothstep(.031,.096,side),1.-smoothstep(.036,.078,branch));
        float erosion = decay.y*.85 + UV.y*.38;
        if (grain+.13*stain < erosion && vein<.45) discard;
        pigment *= (1.39 - decay.y*.96)*(.59+grain);
        pigment = mix(pigment,vec3(.56,.36,.13),vein*.76);
    } else if (part<6.5) {
        if (decay.w<.255) discard;
    } else if (part>7.5) {
        if (UV.y>decay.x || grain<.49*decay.y) discard;
        pigment *= 1.26-.68*decay.y;
    } else {
        pigment *= .45+1.14*grain;
    }
    if (part<1.5 || part>6.5) {
        float film = smoothstep(.41,.83,stain*.54 + grain*.46 + .18*decay.z);
        pigment = mix(pigment,vec3(.063,.133,.029),film * (.16+.67*life.x)*(water_type>1.5?.64:1.));
    }
    if (dot(NORMAL,VIEW)<0.) NORMAL = -NORMAL;
    float glow = focus_light(point)*(.29 + .71*abs(slope.y));
    float travel = transmission(point);
    float occlusion = texture(contact,p/32.+.5).r;
    if (part<.5) pigment *= mix(.22,1.,occlusion);
    ALBEDO = pigment * absorption(point) * (.97 + vec3(.98,1.44,1.63)*glow) * travel;
    EMISSION = column_light(normalize(point-eye))*(1.-travel);
    ROUGHNESS = rough;
    SPECULAR = .24*travel;
}
