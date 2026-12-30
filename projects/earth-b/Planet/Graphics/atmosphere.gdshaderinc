vec2 coordinates(vec3 n) {
    return vec2(atan(n.x, n.z) / TAU + .5, .5 - asin(clamp(n.y, -1., 1.)) / PI);
}
uniform sampler2D weather : repeat_enable, filter_linear_mipmap;
uniform sampler2D old_front : repeat_enable, filter_linear;
uniform sampler2D new_front : repeat_enable, filter_linear;
uniform float forecast_mix = 1.;
uniform float time_s;
uniform vec3 sunlight;
uniform bool cloudy = true;

// Both surfaces sample the same interpolated cloud cover, precipitation, temperature and snow.
vec4 climate(vec2 uv) {
    uv.y = clamp(uv.y, .5/64., 1.-.5/64.);
    return mix(texture(old_front,uv),texture(new_front,uv),forecast_mix);
}

// Low pressure belts travel with the simulation. Curl and shear finer wisps along
// the latitude bands, with a seamless join on the international date line.
float vapor(vec3 n) {
    vec2 uv = coordinates(n);
    vec2 front = climate(uv).rg;
    float wind = mix(.00054,-.00067,smoothstep(.27,.52,abs(n.y)));
    vec2 q = vec2(uv.x*2.+time_s*wind,uv.y);
    float jet = sin(q.y*25.+.82*sin(q.x*TAU*2.+time_s*.006));
    q += vec2(.044*jet,.012*sin(q.x*TAU*4.+jet));
    vec2 flow = vec2(texture(weather,q).r,texture(weather,q+.37).r) - .5;
    q += vec2(-flow.y,flow.x)*.068;
    float tufts = texture(weather,q*4.+vec2(.0,time_s*.0011)).r-.5;
    float filament = texture(weather,q*16.-vec2(time_s*.002,0.)).r-.5;
    float field = flow.x*.56+tufts*.31+filament*.19;
    float cloud = smoothstep(.008,.255,field + (front.x-.51)*.39 + front.y*.048);
    float cirrus = smoothstep(.03,.21,tufts+.31*filament) * smoothstep(.24,.86,front.x);
    return min(1.,cloud+.21*cirrus)*(1.-smoothstep(.982,1.,abs(n.y)));
}
