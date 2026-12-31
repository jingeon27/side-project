shader_type sky;
uniform sampler2D turbulence : repeat_enable, filter_linear_mipmap;
uniform float time_s;
uniform float bloom;
uniform float depth;
uniform float marine;
void sky() {
    vec3 d = EYEDIR;
    vec2 uv = d.xy / max(.28,abs(d.z));
    vec2 p = vec2(uv.x-.5*uv.y, uv.y);
    float t = time_s*.008;
    float mist = texture(turbulence,p*.46+vec2(t,.19)).r;
    float fine = texture(turbulence,uv*1.18+vec2(.07,-t)).r;
    float ray = texture(turbulence,vec2(p.x + .044*mist+t,.08*p.y+t*.6)).r;
    float beam = smoothstep(.37,.78,ray)*(.43+mist);
    float upper = smoothstep(-.68,.51,uv.y);
    vec3 deep = mix(vec3(.001,.011,.024),vec3(.003,.029,.047),upper);
    vec3 tint = mix(vec3(.017,.24,.178),vec3(.01,.154,.277),marine);
    tint = mix(tint,vec3(.11,.28,.045),.56*bloom);
    float glow = (.16+.51*beam+.135*fine)*(.3+.7*upper)*(.48+mist);
    float vignette = 1. - .69*smoothstep(.24,1.,length(uv));
    COLOR = (deep + tint*glow*(1.-depth*.46))*vignette;
}
