shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
#include "res://Graphics/deciduous_motion.gdshaderinc"
uniform sampler2D grain : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D moss : source_color, repeat_enable, filter_linear_mipmap;
varying vec3 local_pos;
varying float up;
void vertex() {
    local_pos = VERTEX;
    up = normalize(MODEL_NORMAL_MATRIX*NORMAL).y;
    VERTEX = flex_limb(VERTEX,MODEL_MATRIX,INSTANCE_CUSTOM);
    VERTEX.y += snow * max(0.,up)*min(.048,UV2.x*.34);
}
void fragment() {
    float birch = UV2.y;
    float young = 1.-smoothstep(.028,.14,UV2.x);
    vec2 scaled = vec2(UV.x*2.,UV.y*.46);
    float rough = texture(grain,scaled).g;
    float lichen = texture(moss,scaled*.47).g;
    // Short interrupted lenticels and patches of flaking white outer bark.
    float fleck = texture(grain,vec2(UV.x,UV.y*1.56)).r;
    float bark = UV.x*22.+.46*sin(UV.y*4.+UV.x*TAU*4.)+1.03*rough;
    float detail = 1.-smoothstep(.24,.67,fwidth(bark));
    float groove = (1.-smoothstep(.03,.183,abs(fract(bark)-.5)))*detail;
    float stripe = local_pos.y*7.62+sin(UV.x*TAU*2.)*.32+.71*rough+.36*sin(local_pos.y*4.82);
    float gap = smoothstep(.48,.76,.32*sin(11.*local_pos.y+6.*UV.x*TAU)+1.8*fleck);
    float peeling = smoothstep(.31,.46,.71*fleck + .69*rough+.17*lichen);
    float scar = (1.-smoothstep(.025,.106,abs(fract(stripe)-.5)))*
        gap*(1.-smoothstep(.27,.6,fwidth(stripe)));
    vec3 maple = vec3(.16,.094,.052)*(.62+1.52*rough)*(1.-.43*groove);
    vec3 paper = mix(vec3(.17,.127,.084),vec3(.64,.641,.556),smoothstep(.21,1.27,local_pos.y));
    paper *= (.64+.56*rough+.39*fleck)*(1.-.83*scar);
    paper = mix(paper,vec3(.131,.079,.052),peeling*.81);
    vec3 bark_color = mix(maple,paper,birch*(1.-young));
    bark_color = mix(bark_color,vec3(.091,.051,.029),young*.63);
    float mossy = (1.-smoothstep(.18,1.59,local_pos.y))*smoothstep(.072,.197,lichen);
    bark_color = mix(bark_color,vec3(.052,.093,.028),mossy*.86)*(1.-wet*.39);
    float cap = smoothstep(.29,.69,up+.19*rough)*smoothstep(.04,.61,snow);
    ALBEDO = mix(bark_color,vec3(.65,.759,.857),cap);
    // Perturb along the actual curved branch surface, including the root flares.
    float relief = mix(rough*.007-groove*.0026, fleck*.003-scar*.0017, birch);
    vec3 dx = dFdx(VERTEX), dy = dFdy(VERTEX);
    vec3 row_x = cross(dy, NORMAL), row_y = cross(NORMAL, dx);
    float det = dot(dx, row_x);
    vec3 slope = row_x*dFdx(relief) + row_y*dFdy(relief);
    NORMAL = normalize(NORMAL - slope*sign(det)/max(abs(det),.000001));
    ROUGHNESS = .87-.29*wet;
    SPECULAR = .27;
}
