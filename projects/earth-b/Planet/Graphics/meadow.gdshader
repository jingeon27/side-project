shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx;
uniform float wind;
uniform vec2 wind_ms;
uniform float snow;
uniform float wet;
uniform float drought;
uniform int biome;
uniform float pasture = 1.;
uniform vec4 patch_x;
uniform vec4 patch_z;
uniform vec4 cropped;
uniform float radius_sq = 1.;
varying float crop;
varying float sun;
void vertex(){
    vec3 center = MODEL_MATRIX[3].xyz;
    float force = smoothstep(.0,17.,length(wind_ms));
    float wave = dot(center.xz,wind_ms)*.074 - wind*(1.63+force*1.46);
    float sway = sin(wave) + .41*sin(wind*3.8 + center.z);
    // Project world-space wind onto the local axes of each randomly rotated tuft.
    vec2 heading = normalize(wind_ms+vec2(.001,0.));
    vec2 direction = vec2(dot(MODEL_MATRIX[0].xz,heading),dot(MODEL_MATRIX[2].xz,heading));
    vec4 dx = vec4(center.x) - patch_x;
    vec4 dz = vec4(center.z) - patch_z;
    vec4 bites = (vec4(1.) - smoothstep(.065*radius_sq,radius_sq,dx*dx+dz*dz)) * cropped;
    float bite = max(max(bites.x,bites.y),max(bites.z,bites.w));
    // The shore reeds and cushion plants use this material too.
    crop = mix(pasture * (1. - .79*bite), 1., UV2.x);
    float lean = crop * (.015+.112*force)*(.61+.51*sway)*UV.y*UV.y;
    VERTEX.xz += direction * lean * mix(1., UV2.y, UV2.x);
    VERTEX.y *= crop * (1.-.42*snow-.071*wet-force*UV.y*(.091+.047*sway));
    sun = .69 + .21*sin(center.x*.87 + center.z*.56) + .097*sway;
}
void fragment() {
    if (!FRONT_FACING) NORMAL = -NORMAL;
    float spine = 1. - smoothstep(.0,.095,abs(UV.x-.5));
    vec3 base = mix(vec3(.024,.072,.015),vec3(.29,.49,.069),UV.y) * (sun+.245+.125*spine);
    base = mix(base,base*vec3(1.55,.82,.75),drought);
    base *= vec3(.86,.79,1.17);
    if (biome == 1) base *= vec3(.43,.84,1.5);
    if (biome == 2 || biome == 4) base = mix(vec3(.132,.073,.024),vec3(.78,.54,.148),UV.y)*(.77+sun*.57);
    if (biome == 3) base = mix(vec3(.042,.064,.035),vec3(.263,.314,.111),UV.y)*(.67+sun*.51);
    if (biome == 5) base *= vec3(.78,.68,1.6);
    base *= mix(vec3(1.12,.72,.52),vec3(1.),crop);
    float frost = smoothstep(.02,.72,snow)*smoothstep(.06,.7,UV.y+snow*.32);
    if (UV2.x>.5) base = vec3(.71+sun*.31+.035*spine);
    ALBEDO = mix(base * COLOR.rgb*(1.-.23*wet),vec3(.57,.734,.831),frost);
    BACKLIGHT = vec3(.115,.176,.027) * (.25+.75*UV.y);
    ROUGHNESS = .88-.43*wet;
}
