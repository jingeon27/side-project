shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
uniform sampler2D grass : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D gravel : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D crag : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rugged : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D soil : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grain : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float dampness;
uniform float snowline = 40.;
uniform float dryness;
uniform int biome;
uniform bool trail;
varying vec3 pos;
varying vec3 nw;
void vertex() {
    pos = VERTEX;
    nw = NORMAL;
}
void fragment() {
    vec2 p = pos.xz;
    float hill = 1.-abs(nw.y);
    vec3 weights = pow(abs(nw),vec3(4.));
    weights /= weights.x+weights.y+weights.z+.0001;
    vec3 rock = texture(crag,pos.zy*.067).rgb * weights.x + texture(crag,p*.068).rgb*weights.y + texture(crag,pos.xy*.064).rgb*weights.z;
    vec2 detail_uv = p*(biome == 2 ? .18 : biome == 3 ? .095 : .31);
    vec3 micro = texture(soil,detail_uv).rgb;
    vec3 detail = texture(grass,p*.125).rgb;
    vec3 moss = texture(grass,p*.019).rgb;
    float mixin = clamp((moss.g*2.2 + detail.g*1.15),.0,1.);
    vec3 grass_tint = mix(vec3(.054,.162,.039),vec3(.37,.565,.065),mixin);
    grass_tint *= .68+.41*COLOR.r;
    grass_tint = mix(grass_tint,vec3(.52,.35,.116)*(.48+1.9*detail.r),dryness);
    vec3 dirt = texture(gravel,p*.21).rgb * vec3(1.55,1.26,.82) + vec3(.106,.064,.026);
    float path = trail ? 1.-smoothstep(.52,1.16,COLOR.g*2.5 + detail.r*.75) : 0.;
    grass_tint *= vec3(.91,.81,1.15);
    if (biome == 1) grass_tint *= vec3(.45,.76,1.6);
    if (biome == 2) {
        float drift = .5+.5*sin(p.y*.31+p.x*.12+moss.g*9.);
        grass_tint = vec3(.58,.29,.098)*(.77+.12*drift+.32*detail.r+.16*moss.r) + .42*micro;
    }
    if (biome == 4) grass_tint = vec3(.48,.285,.092)*(.75+.55*detail.r);
    if (biome == 5) grass_tint *= vec3(.65,.55,1.08);
    if (biome == 0 || biome == 4) grass_tint = mix(grass_tint, micro*vec3(1.28,1.68,1.12),.54);
    if (biome == 1 || biome == 5) grass_tint = mix(grass_tint, micro*vec3(1.17,1.18,1.05),.67);
    if (biome == 0 || biome == 1 || biome == 5) {
        float flecks = texture(grass,p*.071+micro.gb*.028).g;
        grass_tint *= vec3(.61,.68,.66) * (.84 + .22*mixin + .24*flecks);
    }
    vec3 base = mix(grass_tint,dirt*(.72+.69*micro.r),path);
    base = mix(base,dirt*vec3(1.38,1.6,1.8),1.-smoothstep(.45,1.35,pos.y+detail.r*.6));
    float cliffs = smoothstep(.13,.46,hill+rock.r*.21);
    base = mix(base,rock*vec3(.78,.86,1.06)+vec3(.026,.042,.067),cliffs);
    float snow = smoothstep(snowline-6.,snowline+6.,pos.y + rock.g*12. - hill*14.);
    if (biome == 3) snow = (1.-smoothstep(.13,.55,hill+.17*rock.r))*.98;
    vec3 powder = vec3(.67,.787,.91)*(.9+.14*detail.r);
    if (biome == 3) powder = vec3(.34,.415,.54) * (.81+.45*micro.r);
    if (biome == 2) base = mix(base,grass_tint,.83);
    base = mix(base,powder,snow);
    ALBEDO = base*(1.-dampness*.22);
    NORMAL_MAP = mix(texture(grain,detail_uv).rgb,texture(rugged,p*.12).rgb,cliffs);
    NORMAL_MAP_DEPTH = .69 + .12*cliffs;
    ROUGHNESS = .92 - .37*dampness;
}
