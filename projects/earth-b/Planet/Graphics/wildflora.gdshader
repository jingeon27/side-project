shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx;

// Both are driven by the simulation clock, including pause and replay capture.
uniform sampler2D canopy_detail : source_color, filter_linear_mipmap, repeat_enable;
uniform float wind = 0.0;
uniform vec2 wind_ms;
uniform float wet;
uniform float snow;
uniform float growth : hint_range(0.0, 1.0) = 0.0;
varying vec3 local_point;
varying float variety;
varying float variation;

void vertex() {
    vec3 center = MODEL_MATRIX[3].xyz;
    float start = INSTANCE_CUSTOM.x;
    float size = mix(1.0, smoothstep(start, start + .26, growth), INSTANCE_CUSTOM.y);
    float phase = center.x * .42 + center.z * .25 + INSTANCE_CUSTOM.w * 6.28;
    float breeze = sin(phase + wind * 1.42) + .37 * sin(phase * 2.13 + wind * 3.63 + VERTEX.y);
    float flexibility = UV2.y;
    variation = INSTANCE_CUSTOM.w;
    // Preserve each tree's base while varying lean and crown spread independently.
    float height = max(0.,VERTEX.y);
    vec2 lean = vec2(cos(variation*6.28),sin(variation*6.28));
    VERTEX.xz += lean*min(.63,height*height*.012);
    VERTEX.xz *= 1.+(variation-.5)*.27*smoothstep(1.,4.,height);
    local_point = VERTEX;
    variety = .41 + INSTANCE_CUSTOM.z * .695;
    float force = smoothstep(.0,17.,length(wind_ms));
    vec2 heading = normalize(wind_ms+vec2(.001,0.));
    vec2 local_wind = vec2(dot(MODEL_MATRIX[0].xz,heading),dot(MODEL_MATRIX[2].xz,heading));
    VERTEX.xz += local_wind * (.058 + .157*force) * (.54+.46*breeze) * flexibility;
    VERTEX.y += .039 * flexibility * cos(wind * 2.72 + VERTEX.x * 2.34 + phase);
    VERTEX *= size;
}

float vein(float x, float half_width) {
    float smoothing = max(fwidth(x), .0015);
    return 1.0 - smoothstep(half_width, half_width + smoothing, abs(x));
}

void fragment() {
    vec3 color = COLOR.rgb * variety;
    float kind = UV2.x;
    if (kind < .8) {
        // Raised lenticels on palm trunks, long narrow furrows on branching trees.
        float grooves = UV.x * 87.965 + 1.25 * sin(UV.y * 2.2 + UV.x * 11.0);
        float ridges = UV.y * 5.23 + .059 * sin(UV.x * 18.85) + .026 * cos(UV.x * 43.98);
        float crisp = 1.0 - smoothstep(.13, .52, fwidth(ridges));
        float bands = 1.0 - smoothstep(.026, .128, abs(fract(ridges) - .5));
        float bark = .12 * sin(grooves) + .065 * sin(grooves * 2.7 + UV.y * 2.1);
        color *= .97 + bark * (1.0 - smoothstep(.71, 3.14, fwidth(grooves)));
        if (kind > .25) {
            color *= 1.0 + crisp * (.14 * sin(ridges * 6.283) - .4 * bands);
        }
        ROUGHNESS = .95;
    } else {
        if (kind < 3.5) {
            float midrib = vein(UV.x, .022);
            float edge = smoothstep(.79, 1.0, abs(UV.x));
            float fine = 1.0 - smoothstep(.08, .45, fwidth(UV.x));
            if (kind < 1.5) {
                float side = abs(UV.x);
                float arc = UV.y - .127*side*(1.-.71*UV.y) + .024*UV.x*UV.x;
                float channels = arc*32.+.22*sin(27.*arc+variation*9.);
                float detail = 1.0-smoothstep(.13,.59,fwidth(channels));
                float lateral = 1.-smoothstep(.026,.123,abs(fract(channels)-.5));
                float rib = vein(UV.x,.009+.025*(1.-UV.y));
                // Wind splits the lamina along individual veins. Different sides
                // use independent bands and the blade always holds at the rib.
                float band = arc*14.+variation*4.+step(.0,UV.x)*2.37;
                float split = fract(sin(floor(band)*27.13+variation*11.)*2423.87);
                float notch = abs(fract(band)-.5);
                float torn = smoothstep(.34,.98,split)*smoothstep(.14,.69,side);
                if (detail>.28 && side>.18 && notch<(.104*torn*torn+.013*edge)) discard;
                float stripe = .5+.5*sin(channels*TAU);
                color *= .87+.17*stripe*detail+.065*lateral*detail;
                color *= .94+.1*smoothstep(.15,.68,UV.y);
                color += vec3(.087,.121,.027)*(rib+.21*lateral*detail)*fine;
                color = mix(color,vec3(.18,.122,.034),.43*edge*torn);
                NORMAL = normalize(NORMAL + vec3(.046*detail*(stripe-.5),.018*lateral,0.));
            } else if (kind < 2.5) {
                // A cool waxy surface with a dry, sunlit edge on desert rosettes.
                color *= .88 + abs(UV.x) * .2;
                color = mix(color,vec3(.49,.381,.173),(edge*.66+.14*midrib)*fine);
                float teeth = fract(UV.y*12.);
                if (fine>.5 && abs(UV.x) > .958 + .047*smoothstep(.57,.86,teeth)) discard;
                color *= .95+.073*cos(UV.x*26.+UV.y*.21);
                color = mix(color,vec3(.153,.084,.042),smoothstep(.924,1.,UV.y));
            } else {
                float split = smoothstep(.78,1.,UV.y);
                color *= 1.0 + .21*midrib*fine - .075*edge;
                color *= 1.-.17*split;
            }
        } else if (kind > 4.5) {
            // Split the tips of the raised leaf sprays. Fade their fine gaps into closed
            // silhouettes in the distance to keep the tree line stable while walking.
            float u = abs(UV.x);
            float axis = u / max(.06, 1.0 - abs(2.0 * UV.y - 1.0));
            float buds = (5.2 + variation*2.) * UV.y - 1.27 * u + .23*sin(UV.y*19.+variation*7.);
            float visible = 1.0 - smoothstep(.18, .59, fwidth(buds));
            float shade = .5 + .5 * cos(buds * 6.283);
            float edge = .31 + .68 * smoothstep(.056, .72, shade);
            if (axis > mix(.86, edge, visible)) { discard; }
            color *= .92 + .22 * UV.y + .12 * shade * visible;
        } else {
            // Projecting at two unrelated scales avoids the regular dot pattern
            // of analytic sinusoids when looking up through a broad crown.
            vec3 p = local_point + vec3(variation,0.,-variation);
            vec2 uv = p.xz + vec2(.39,-.73)*p.y;
            vec3 small = texture(canopy_detail,uv*.198).rgb;
            vec3 clump = texture(canopy_detail,p.xy*.073 + p.z*.039).rgb;
            float shade = smoothstep(.051,.251,small.g*.72+clump.g*.58);
            float light = smoothstep(.12,.29,small.r);
            color *= .58 + .66*shade;
            color += vec3(.024,.049,.007)*light;
            NORMAL = normalize(NORMAL + vec3(small.r-.1,clump.g-.12,.0)*.59);
        }
        vec3 sky = (VIEW_MATRIX * vec4(0., 1., 0., 0.)).xyz;
        NORMAL = normalize(NORMAL + sky * (kind > 3.5 ? .39 : .22));
        BACKLIGHT = color * vec3(.35, .47, .21);
        ROUGHNESS = kind < 1.5 ? .57 : .83;
    }
    float frost = smoothstep(.03,.86,snow)*smoothstep(.8,1.1,kind)*smoothstep(.27,.74,UV.y);
    ALBEDO = mix(color*(1.-wet*.235),vec3(.65,.77,.84),frost);
    ROUGHNESS = max(.21,ROUGHNESS-.29*wet);
}
