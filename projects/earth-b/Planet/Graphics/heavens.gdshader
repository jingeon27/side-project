shader_type sky;
uniform sampler2D noise_field : repeat_enable, filter_linear_mipmap;
uniform vec3 solar = vec3(-0.45,0.68,-.56);
uniform float wind;
uniform float rain;
uniform bool cloudy = true;

float clouds(vec2 p) {
    return .58*texture(noise_field,p).r + .29*texture(noise_field,p*2.87).r + .13*texture(noise_field,p*6.6).r;
}
void sky() {
    vec3 d = EYEDIR;
    float high = clamp(d.y,0.,1.);
    float scatter = dot(d,solar);
    vec3 air = mix(vec3(.51,.73,.92),vec3(.026,.232,.63),pow(smoothstep(.0,.52,high),.48));
    air += vec3(.96,.73,.41) * (.38*pow(max(.0,scatter),18.)+2.*pow(max(.0,scatter),600.));
    if (cloudy && d.y > 0.) {
        vec2 p = (d.xz/(high+.044))*.094+vec2(wind*.0035,0.);
        float f = clouds(p);
        float a = smoothstep(.477,.56,f)*smoothstep(0.,.12,high);
        float shade = 1.-smoothstep(.47,.65,clouds(p+.009*solar.xz));
        vec3 lit = mix(vec3(.58,.76,.94), vec3(1.13,1.19,1.22),.38+.62*shade);
        air = mix(air,lit,a);
    }
    COLOR = mix(air,air*vec3(.56,.62,.68)+vec3(.07,.08,.12),rain);
}
