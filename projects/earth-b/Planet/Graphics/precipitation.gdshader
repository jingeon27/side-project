shader_type spatial;
render_mode unshaded, cull_disabled, skip_vertex_transform, depth_draw_never, shadows_disabled;
uniform float clock_s;
uniform vec2 drift;
uniform vec2 wind_ms;
uniform float snow;
uniform float dust;
uniform float daylight;
varying float weight;
varying float flake;

void vertex() {
    vec3 seed = INSTANCE_CUSTOM.xyz;
    float r = INSTANCE_CUSTOM.w;
    float t = clock_s;
    float ice = step(r, snow);
    flake = max(ice, dust);
    vec3 box = vec3(34., 28., 34.);
    vec3 point = seed * box;
    float fall = mix(13. + 8.*seed.x, .72 + 1.25*seed.z, ice);
    fall = mix(fall, .08, dust);
    float carry = mix(.34, .83, flake);
    point.xz += drift * carry;
    point.y -= fall * t;
    float phase = 6.283*seed.y + t*(1.16 + .84*seed.z);
    point += flake * vec3(.38*sin(phase), .21*cos(phase*1.7), .32*cos(phase*.84));
    vec3 relative = mod(point - CAMERA_POSITION_WORLD + .5*box, box) - .5*box;
    float distance_m = length(relative);
    float depth_fade = smoothstep(.42, 2., distance_m) * (1.-smoothstep(12., 19., distance_m));
    depth_fade *= 1. - smoothstep(12., 15., abs(relative.y));
    float width = mix(.013, .036 + .067*seed.x, flake);
    float len = mix(fall*(.013+.012*seed.y), width, flake);
    width = max(width, distance_m*.0022);
    vec3 velocity = mat3(VIEW_MATRIX) * vec3(wind_ms.x*carry, -fall, wind_ms.y*carry);
    vec2 along = normalize(velocity.xy + vec2(.0001));
    vec2 side = vec2(-along.y, along.x);
    vec3 v = mat3(VIEW_MATRIX)*relative;
    v.xy += along*VERTEX.y*len + side*VERTEX.x*width;
    VERTEX = v;
    weight = depth_fade * mix(.48, 1., seed.z) * mix(.53, .97, flake);
}

void fragment() {
    vec2 q = UV * 2. - 1.;
    float roundness = dot(q,q);
    float soft = 1. - smoothstep(.045, .98, roundness);
    float streak = (1. - smoothstep(.05,.95,abs(q.x))) * (1. - q.y*q.y);
    ALBEDO = mix(mix(vec3(.53,.72,.89),vec3(.95,.98,1.),flake),vec3(.74,.44,.19),dust)*daylight;
    ALPHA = mix(streak,soft,flake) * weight * (1.-.63*dust);
}
