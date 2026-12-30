shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
uniform sampler2D grass : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D gravel : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D crag : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rugged : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float dampness;
uniform float snowline = 40.;
uniform float dryness;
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
    vec3 detail = texture(grass,p*.125).rgb;
    vec3 moss = texture(grass,p*.019).rgb;
    float mixin = clamp((moss.g*2.2 + detail.g*1.15),.0,1.);
    vec3 grass_tint = mix(vec3(.054,.162,.039),vec3(.37,.565,.065),mixin);
    grass_tint *= .68+.41*COLOR.r;
    grass_tint = mix(grass_tint,vec3(.52,.35,.116)*(.48+1.9*detail.r),dryness);
    vec3 dirt = texture(gravel,p*.21).rgb * vec3(1.55,1.26,.82) + vec3(.106,.064,.026);
    float path = 1.-smoothstep(.52,1.16,COLOR.g*2.5 + detail.r*.75);
    vec3 base = mix(grass_tint,dirt,path);
    base = mix(base,dirt*vec3(1.38,1.6,1.8),1.-smoothstep(.45,1.35,pos.y+detail.r*.6));
    float cliffs = smoothstep(.13,.46,hill+rock.r*.21);
    base = mix(base,rock*vec3(.78,.86,1.06)+vec3(.026,.042,.067),cliffs);
    float snow = smoothstep(snowline-6.,snowline+6.,pos.y + rock.g*12. - hill*14.);
    base = mix(base,vec3(.86,.921,1.),snow);
    ALBEDO = base*(1.-dampness*.22);
    NORMAL_MAP = texture(rugged,p*.12).rgb;
    NORMAL_MAP_DEPTH = .12 + .46*cliffs;
    ROUGHNESS = .92 - .37*dampness;
}
