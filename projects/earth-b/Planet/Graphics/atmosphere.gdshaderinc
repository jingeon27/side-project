vec2 coordinates(vec3 n) {
    return vec2(atan(n.x, n.z) / TAU + .5, .5 - asin(clamp(n.y, -1., 1.)) / PI);
}
uniform sampler2D weather : repeat_enable, filter_linear_mipmap;
uniform float time_s;
uniform vec3 sunlight;
uniform bool cloudy = true;

// Advect two octaves of the weather field in opposite directions and curl the fronts.
float vapor(vec3 n) {
    vec2 uv = coordinates(n);
    vec2 q = vec2(uv.x * 2.0 + time_s*.00058,uv.y);
    q.x += .032*sin(q.y*21.+.45*sin(q.x*12.566));
    vec2 vortex = vec2(fract(q.x+.41)-.50,q.y-.35);
    float a = 2.95 * exp(-length(vortex)*8.);
    q += (mat2(vec2(cos(a),sin(a)),vec2(-sin(a),cos(a))) * vortex - vortex) * (1.-smoothstep(.21,.42,length(vortex)));
    float field = texture(weather,q).r;
    float detail = texture(weather,q*5.+vec2(0.,time_s*.0014)).r;
    float wisps = texture(weather,q*15.-vec2(time_s*.002,0.)).r;
    float clouds = .63*field+.25*detail+.12*wisps;
    return smoothstep(.49,.68,clouds)*smoothstep(1.,.93,abs(n.y));
}
