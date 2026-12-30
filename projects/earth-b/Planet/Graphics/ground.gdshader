shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
uniform sampler2D grass : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D gravel : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D crag : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rugged : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D soil : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grain : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
#include "res://Graphics/weather_surface.gdshaderinc"
uniform sampler2D snow_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D snow_grain : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float dusk;
uniform float snow_pack;
uniform float air_c;
uniform bool cloudy;
uniform sampler2D vapor : repeat_enable, filter_linear_mipmap;
uniform float dampness;
uniform float snowline = 40.;
uniform float dryness;
uniform int biome;
uniform bool trail;
varying vec3 pos;
varying vec3 nw;
void vertex() {
    // A shallow layer follows the actual pack, thinning on steeper slopes.
    VERTEX.y += snow_pack * smoothstep(.54,.95,NORMAL.y) * (.025+.083*COLOR.r);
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
        float dune = .5+.5*sin(p.y*.31+p.x*.12+moss.g*9.);
        grass_tint = vec3(.58,.29,.098)*(.77+.12*dune+.32*detail.r+.16*moss.r) + .42*micro;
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
    // Accumulation is simulated per geographic cell. Crags high above the player
    // can hold snow after it has disappeared from the valley.
    float melt_line = snowline < 0. ? snowline : max(13.,snowline) + clamp(air_c*.79, -7.,26.);
    float cap = smoothstep(melt_line-4.,melt_line+7.,pos.y + rock.g*7. - hill*15.);
    float lee = dot(normalize(wind_ms+.001), nw.xz);
    float drift_depth = .19*(COLOR.r-.63)+.14*lee + .31*(moss.g-.12) + .21*(detail.r-.12);
    float cover = smoothstep(.015,.51,snow_pack+drift_depth)*smoothstep(0.,.12,snow_pack);
    float snow = max(cap,cover)*(1.-smoothstep(.13,.52,hill+rock.g*.12));
    vec2 powder_uv = p*.166 + moss.rb*.044;
    vec3 crystals = texture(snow_tex,powder_uv).rgb;
    vec3 powder = vec3(.57,.691,.827)*(.70+.45*crystals.r+.08*detail.r);
    if (biome == 2) base = mix(base,grass_tint,.83);
    float wet = max(dampness,1.-smoothstep(.02,.71,pos.y));
    // Shallow depressions fill first. Trail ruts and level banks keep pools longest.
    float basin = .65*COLOR.r + .69*detail.r + .58*moss.r + .37*micro.r - .12*path;
    float low = 1.-smoothstep(.39,.51,basin + .35*(1.-wet));
    float puddle = low*smoothstep(.44,.94,wet)*(1.-smoothstep(.001,.038,hill))*(1.-snow);
    puddle *= 1.-dryness*.72;
    vec3 rings = impacts(p,rain*puddle,length(VERTEX));
    float view_angle = pow(1.-clamp(dot(VIEW,NORMAL),0.,1.),3.);
    vec3 sky_tint = mix(vec3(.38,.635,.87),vec3(.34,.405,.48),cloud_cover)*(1.-.52*dusk);
    vec3 flooded = mix(base*.35,sky_tint,.16+.75*view_angle)+rings.z*.22;
    base = mix(base*(1.-wet*.385),flooded,puddle);
    float cloud_shade = texture(vapor, p*.0065 - drift*.00046).r;
    float shadow = smoothstep(.68-.44*cloud_cover,.78-.44*cloud_cover,cloud_shade);
    float shade = cloudy ? 1.-.17*shadow*(1.-cloud_cover) : 1.;
    ALBEDO = mix(base,powder,snow)*shade;
    vec3 stone_n = texture(rugged,p*.12).rgb;
    vec3 terrain_n = mix(texture(grain,detail_uv).rgb,stone_n,cliffs);
    vec3 pool_n = vec3(vec2(.5)+rings.xy*.23,1.);
    NORMAL_MAP = mix(mix(terrain_n,pool_n,puddle),texture(snow_grain,powder_uv).rgb,snow);
    NORMAL_MAP_DEPTH = .71 + .14*cliffs;
    ROUGHNESS = mix(mix(.935-.39*wet,.125,puddle),.824,snow);
    SPECULAR = mix(.31,.71,puddle);
}
