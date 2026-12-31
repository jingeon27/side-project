shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
#include "res://Graphics/underwater.gdshaderinc"
varying vec3 body;
varying vec3 point;
varying float hue;
varying float alive;

void vertex() {
    body = VERTEX;
    hue = INSTANCE_CUSTOM.b;
    alive = INSTANCE_CUSTOM.a;
    if (alive>.5) {
        if (water_type>1.5) {
            float depth = hue<.67 ? 1.68 : 1.31;
            VERTEX.y *= depth;
            VERTEX.z *= .86;
            NORMAL.y /= depth;
        }
        float tail = smoothstep(-.118,.325,body.z);
        float stroke = INSTANCE_CUSTOM.r*6.283185 - body.z*11.;
        VERTEX.x += tail * (.068*sin(stroke) + .14*(INSTANCE_CUSTOM.g-.5));
        VERTEX.z -= .017 * tail * abs(sin(stroke));
        NORMAL.z += NORMAL.x * tail * cos(stroke)*.69;
        if (UV.x>.5 && UV.x<1.5) VERTEX.y += sin(stroke+.4)*.24*abs(body.x);
    }
    NORMAL = normalize(NORMAL);
    point = (MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
}

void fragment() {
    vec3 pigment = COLOR.rgb;
    float y = body.y;
    float z = body.z;
    float stripe = 1.-smoothstep(.001,.016,abs(y));
    vec2 q = body.zy * vec2(166.,207.);
    q.x += .5*floor(q.y);
    float detail = 1. - smoothstep(.21,1.4,length(fwidth(q)));
    float grain = cos(6.28318*q.x)*sin(6.28318*q.y)*detail;
    if (UV.x<.5) {
        vec3 back = vec3(.015,.057,.061);
        vec3 flank = mix(vec3(.25,.47,.44),vec3(.51,.45,.31),hue);
        pigment = mix(flank,back,smoothstep(.003,.05,y));
        pigment = mix(pigment,vec3(.78,.79,.71),1.-smoothstep(-.048,-.012,y));
        if (water_type<.5) {
            pigment = mix(pigment,vec3(.59,.10,.083),.89*stripe*smoothstep(-.188,-.095,z));
            float spot = texture(turbulence,body.zy*6.27+hue).r;
            pigment *= 1. - .87*smoothstep(.619,.719,spot) * smoothstep(-.026,.018,y);
        } else if (water_type<1.5) {
            float bars = smoothstep(.33,.78,sin(z*121.+.91*sin(y*180.)));
            pigment *= 1. - .64*bars*smoothstep(.004,.043,y);
            pigment += vec3(.08,.18,.27)*stripe;
        } else {
            vec3 gold = mix(vec3(.93,.44,.026),vec3(.72,.23,.017),hue);
            float edge = smoothstep(-.042,.051,y);
            if (hue<.33) {
                pigment = mix(vec3(.74,.62,.35),gold,edge);
                float band = abs(sin(29.*z - 2.*y+12.*y*y + hue*.71));
                pigment = mix(pigment,vec3(.012,.023,.028),1.-smoothstep(.26,.45,band));
                pigment = mix(pigment,gold,smoothstep(.11,.18,z));
            } else if (hue<.67) {
                pigment = mix(vec3(.094,.82,.96),vec3(.022,.076,.47),edge);
                float spine = z + .16 + 1.9*y*y;
                float line = 1.-smoothstep(.003,.013,abs(y-.02+spine*.055));
                pigment *= 1. - .83*line*smoothstep(.013,.066,spine);
                pigment = mix(pigment,gold,smoothstep(.131,.192,z));
            } else {
                pigment = mix(vec3(.49,.76,.84),vec3(.021,.31,.36),edge);
                pigment += stripe * vec3(.42,.44,.15);
            }
        }
        float gill = abs(z+.164 + 7.*y*y);
        float mouth = abs(y+.011+1.4*(z+.248)*(z+.248));
        pigment *= 1. - .85*(1.-smoothstep(.0011,.0035,mouth))*(1.-smoothstep(-.23,-.204,z));
        pigment *= (.48+.52*smoothstep(.0007,.0043,gill)) * (1.+grain*.26);
        pigment *= 1. - .27*smoothstep(.036,.069,y);
    } else if (water_type>1.5 && UV.x<1.5) {
        pigment = hue<.67 ? vec3(.82,.36,.025) : vec3(.11,.38,.41);
    }
    if (UV.x>.5 && UV.x<1.5) {
        float ribs = cos(38.*atan(y,max(.001,z-.205)));
        pigment *= .81+.16*ribs;
    }
    if (alive<.5) {
        float film = texture(turbulence,body.zy*2.68).r;
        if (decay.w<.255 || (z>-.168 && z<.178 && film < decay.y*.76)) discard;
        vec3 scale = vec3(.36,.31,.209) * (.52+film);
        pigment = mix(scale,vec3(.121,.09,.049),decay.y);
        if (UV.x>1.5) pigment = vec3(.36,.39,.32);
    }
    if (dot(NORMAL,VIEW)<0.) NORMAL = -NORMAL;
    float rim = pow(1.-max(0.,dot(NORMAL,VIEW)),2.1);
    float flicker = focus_light(point);
    float travel = transmission(point);
    ALBEDO = pigment * absorption(point) * (1.02+flicker*.81)*travel;
    EMISSION = vec3(.08,.19,.21)*rim*alive*travel + column_light(normalize(point-eye))*(1.-travel);
    ROUGHNESS = alive>.5 ? .295 : .73;
    SPECULAR = .54*travel;
    METALLIC = alive>.5 && UV.x<.5 ? .16 : 0.;
}
