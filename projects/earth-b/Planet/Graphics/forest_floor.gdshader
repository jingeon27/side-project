shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform sampler2D grain : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D mulch : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D lichen : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float clock_s;
uniform float biomass;
uniform float litter;
uniform float wet;
uniform float snow;
uniform vec2 wind_ms;
varying vec3 local_pos;
varying vec4 traits;
varying float facing_up;
varying float mature;

// Matches the UV2 surface types built in ForestFloor.
const int BARK = 0;
const int WOOD = 1;
const int SOIL = 2;
const int BRACKET = 3;
const int STEM = 4;
const int CAP = 5;
const int GILLS = 6;
const int FERN = 7;
const int LEAF = 8;

void vertex() {
    local_pos = VERTEX;
    traits = INSTANCE_CUSTOM;
    facing_up = normalize(MODEL_NORMAL_MATRIX*NORMAL).y;
    int part = int(UV2.x+.5);
    mature = smoothstep(traits.y*.89,traits.y*.89+.244,biomass);
    if (part == BRACKET) {
        VERTEX *= .68+.18*mature+.14*biomass;
    } else if (part >= STEM && part <= GILLS) {
        VERTEX.xz *= mature*(.67+.46*traits.w);
        VERTEX.y += max(0.,VERTEX.y-.7)*(.46-traits.x)*.79;
        VERTEX.y *= mature;
    } else if (part == FERN) {
        float phase = traits.z*TAU+clock_s*1.73;
        float tip = VERTEX.y + length(VERTEX.xz);
        vec2 sway = wind_ms*(.004+.002*sin(phase)+.001*sin(2.31*phase+VERTEX.z*4.));
        VERTEX.xz += vec2(dot(MODEL_MATRIX[0].xz,sway),dot(MODEL_MATRIX[2].xz,sway))*tip;
        VERTEX.y *= (.72+.26*biomass)*(1.-.59*snow);
    } else if (part < SOIL) {
        VERTEX.y += snow*.034*max(0.,facing_up);
    } else if (part == LEAF) {
        VERTEX.y -= .056*(1.-smoothstep(UV2.y-.26,UV2.y+.12,litter+.23));
    }
}

void fragment() {
    int part = int(UV2.x+.5);
    vec3 texture_point = local_pos;
    vec3 albedo = vec3(.075,.036,.021);
    float depth = 0.;
    float gloss = .84;
    float shade = 1.;
    float fine = texture(grain,texture_point.xz*1.6+texture_point.y*.67).g;
    if (part == BARK) {
        vec2 grain_uv = vec2(1.47*UV.x,2.*UV.y);
        float wrinkle = texture(grain,grain_uv*.71).r;
        vec3 speck = texture(lichen,grain_uv*1.37).rgb;
        float region = texture(lichen,grain_uv*.42).g;
        float longitudinal = UV.y*35.+1.47*wrinkle+.34*sin(UV.x*13.+UV.y*TAU*7.);
        float split = (1.-smoothstep(.022,.16,abs(fract(longitudinal)-.5)))*(1.-smoothstep(.3,.8,fwidth(longitudinal)));
        float chipped = smoothstep(.13,.39,wrinkle+.16*fine)*smoothstep(.27,.55,wrinkle+fine);
        albedo = mix(vec3(.093,.047,.026),vec3(.27,.148,.054),chipped);
        albedo *= (.41+1.83*wrinkle)*(1.-.58*split);
        float damp = (wet+biomass)*.068;
        float moss = smoothstep(.277,.495,speck.g+.38*region+wrinkle*.094+facing_up*.213+damp);
        float crust = smoothstep(.373,.556,speck.r+fine*.281+wrinkle*.191);
        vec3 nap = mix(vec3(.055,.087,.017),vec3(.127,.221,.047),biomass)*(.44+3.63*speck.g);
        albedo = mix(albedo,nap,moss);
        albedo = mix(albedo,vec3(.269,.285,.196)*(.69+speck.r),crust*.79);
        depth = wrinkle*.005+chipped*.001+speck.g*.012*moss-split*.002;
        shade = smoothstep(-.77,.37,facing_up)*.42+.58;
    } else if (part == WOOD) {
        float radius = UV.y+.019*sin(UV.x*TAU*5.)+.038*fine;
        float ring = .5+.5*cos(radius*124.);
        float check = 1.-smoothstep(.013,.05,abs(fract(UV.x*8.+fine*.42)-.5));
        albedo = mix(vec3(.066,.022,.012),vec3(.343,.169,.063),smoothstep(.07,.6,radius));
        albedo *= (.41+.39*ring+.57*fine)*(1.-.68*check*smoothstep(.33,.7,radius));
        albedo *= 1.-.69*smoothstep(.867,.96,radius);
        depth = ring*.0007-check*.0017;
    } else if (part == SOIL) {
        vec3 rot = texture(mulch,UV*.74).rgb;
        albedo = mix(rot*vec3(.77,.59,.44),rot*vec3(.83,.92,.69),UV2.y);
        float edge = smoothstep(.52,.94,UV2.y + .44*fine);
        vec3 tuft = texture(lichen,UV*.82).rgb;
        albedo = mix(albedo,tuft*vec3(.89,1.13,.61)+vec3(.04,.067,.018),edge);
        shade = .43+.51*smoothstep(.14,.6,abs(UV.y));
        depth = .0054*rot.g;
    } else if (part == BRACKET) {
        float r = UV.y+.017*sin(UV.x*34.+traits.z)+.011*sin(UV.x*71.)+.04*fine;
        float ridge = .5+.5*sin(r*(25.+17.*traits.x)+traits.z*11.);
        vec3 ivory = vec3(.628,.484,.315);
        vec3 sienna = mix(vec3(.163,.046,.019),vec3(.409,.154,.045),traits.x);
        vec3 bands = mix(sienna,vec3(.084,.048,.032),smoothstep(.41,.62,ridge));
        bands = mix(bands,vec3(.421,.247,.127),smoothstep(.62,.969,ridge)*.82);
        bands = mix(bands,ivory,smoothstep(.88,.946,r));
        albedo = mix(ivory*.72,bands,smoothstep(.06,.79,UV2.y))*(.76+.42*fine);
        shade = .41+.59*smoothstep(.07,.79,r);
        depth = .00048*ridge;
    } else if (part == STEM) {
        float thread = .5+.5*sin(UV.x*TAU*19.);
        albedo = vec3(.65,.51,.322)*(.69+.35*thread);
        shade = .57+.38*sin(UV.y*PI);
    } else if (part == GILLS) {
        float rib = .5+.5*cos(UV.x*TAU*46.);
        albedo = vec3(.72,.583,.386)*(.47+.41*rib);
        depth = .0011*rib;
    } else if (part == CAP) {
        float flecks = texture(grain,local_pos.xz*.62+traits.y).r;
        vec3 umber = mix(vec3(.236,.033,.015),vec3(.511,.217,.052),smoothstep(.14,.56,traits.x));
        umber = mix(umber,vec3(.28,.161,.083),smoothstep(.55,.89,traits.x));
        vec3 margin = mix(vec3(.657,.29,.119),vec3(.717,.54,.342),traits.x);
        albedo = mix(umber,margin,smoothstep(.23,.94,UV.y)*.67);
        albedo = mix(albedo,vec3(.832,.693,.435),smoothstep(.85,.975,UV.y+flecks*.17));
        albedo *= (.57+1.38*flecks)*(.81+.31*traits.z);
        depth = .001*fine;
        gloss = .63-.23*wet;
    } else if (part == FERN) {
        float vein = 1.-smoothstep(0.,.14,abs(UV.x));
        vec3 green = mix(vec3(.024,.058,.013),vec3(.102,.224,.024),UV2.y);
        albedo = green*(.61+.45*UV.y+.45*traits.x+.27*vein);
        albedo = mix(albedo,vec3(.261,.139,.038),.33*(1.-biomass));
        shade = .55+.43*smoothstep(.01,.32,local_pos.y);
    } else if (part == LEAF) {
        float rib = (1.-smoothstep(.014,.06,abs(UV.x)))+.31*sin(46.*(UV.y-.071*abs(UV.x)));
        albedo = mix(vec3(.061,.043,.012),vec3(.281,.116,.029),UV2.y);
        albedo *= (.59+1.29*fine)+.18*rib;
    } else {
        float tuft = texture(lichen,local_pos.xz*5.2+local_pos.y*2.1).g;
        albedo = mix(vec3(.048,.067,.014),vec3(.103,.171,.025),UV2.y)*(.42+2.16*tuft);
        albedo *= (.7+.52*biomass)*(1.-.57*UV.y);
        depth = tuft*.0075;
    }
    if (!FRONT_FACING) NORMAL = -NORMAL;
    vec3 a = dFdx(VERTEX), b = dFdy(VERTEX);
    vec3 x = cross(b,NORMAL), y = cross(NORMAL,a);
    float det = dot(a,x);
    vec3 slope = x*dFdx(depth)+y*dFdy(depth);
    NORMAL = normalize(NORMAL-slope*sign(det)/max(.000001,abs(det)));
    float frost = smoothstep(.04,.41,snow)*smoothstep(.14,.72,facing_up+fine*.31);
    ALBEDO = mix(albedo*shade*(1.-.28*wet),vec3(.679,.771,.84),frost);
    BACKLIGHT = albedo*(part==FERN?.25:.029);
    ROUGHNESS = mix(gloss-.19*wet,.91,frost);
    SPECULAR = .273;
    AO = shade;
}
