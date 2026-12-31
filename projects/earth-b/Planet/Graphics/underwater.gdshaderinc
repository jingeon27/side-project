uniform sampler2D light_map : filter_linear_mipmap, repeat_enable;
uniform sampler2D turbulence : filter_linear_mipmap, repeat_enable;
uniform float time_s;
uniform float water_type;
uniform float current;
uniform vec4 life;
uniform vec4 decay;
uniform vec3 eye;

// Follow a shaft back to the surface. Two wave trains make narrow, changing
// caustics with the same phase on sand, sessile organisms and swimming fish.
float focus_light(vec3 p) {
    vec2 source = p.xz + p.y * vec2(-.5125,.4875);
    vec2 q = source*.313;
    vec2 drift = vec2(-time_s*current*.076, time_s*.030);
    vec3 a = texture(light_map,q+drift).rgb;
    vec3 b = texture(light_map,q.yx*1.31-drift*.73+.046*(a.gb-.5)).rgb;
    float caustic = a.r*.81 + b.r*.52 + 2.6*a.r*b.r;
    return caustic * (1.-.77*life.y);
}

vec3 absorption(vec3 p) {
    float depth = clamp((5.-p.y)*.2,0.,1.);
    return exp(-depth * vec3(.51+.43*life.y,.09,.08+.42*life.y));
}

// A finite bed and the open water behind it converge on one radiance field.
// Attenuation is evaluated in metres along each ray, with denser river silt.
float transmission(vec3 p) {
    float range_m = distance(eye,p);
    float k = (water_type>1.5 ? .0054 : .0078) * (.72+1.61*life.y);
    return exp(-k*range_m*range_m) * (1.-smoothstep(9.,15.,range_m));
}

vec3 column_light(vec3 d) {
    vec3 deep = water_type>1.5 ? vec3(.009,.175,.317) :
        (water_type>.5 ? vec3(.012,.097,.165) : vec3(.042,.139,.101));
    deep = mix(deep,vec3(.146,.17,.054),life.y*life.y*.62);
    float upper = smoothstep(-.31,.51,d.y);
    deep *= .61+upper*.99;
    vec3 light_dir = normalize(vec3(.5125,1.,-.4875));
    vec3 cross_ray = cross(light_dir,d);
    float width = max(.016,length(cross_ray));
    vec2 fan = cross_ray.xz / width;
    float phase = time_s*.016;
    float fog = texture(turbulence,d.xz*.85+d.y*.37+phase*.16).r;
    float fine = texture(turbulence,fan*2.4+vec2(phase,.029*fog)).r;
    float beam = texture(turbulence,fan*.73+vec2(-phase*.4,.021*d.y)).r;
    float ray = smoothstep(.31,.85,beam*.63+fine*.37);
    float amount = max(0.,dot(d,light_dir));
    vec3 daylight = mix(vec3(.71,1.,.96),vec3(1.,.94,.6),life.y*.59);
    vec3 radiance = daylight * (.035+.186*upper) * (.3+.7*amount);
    deep += radiance * ray * (.4+fog) * (1.-.63*life.y);
    if (d.y > .035) {
        vec2 plane = eye.xz + (5.15-eye.y)*d.xz/max(.061,d.y);
        vec3 a = texture(light_map,plane*.091+vec2(-phase,.014)).rgb;
        vec3 b = texture(light_map,plane.yx*.19+.066*(a.gb-.5)+vec2(.61*phase,phase*.32)).rgb;
        vec2 slope = (a.gb+b.bg-1.)*.52;
        vec3 normal = normalize(vec3(slope.x,1.,slope.y));
        float cone = smoothstep(.61,.729,dot(normal,d));
        vec3 r = reflect(d,-normal);
        float streak = pow(max(0.,dot(r,vec3(light_dir.x,-light_dir.y,light_dir.z))),27.);
        float glints = smoothstep(.21,.69,a.r*.66+.54*b.r)*(.45+.52*b.g);
        vec3 ceiling = deep*(.63+.8*glints+.69*normal.z);
        ceiling += daylight*(.19*glints+.73*cone+1.64*streak);
        deep = mix(deep,ceiling,smoothstep(.035,.34,d.y)*(1.-.45*life.y));
    }
    return deep + radiance * pow(amount,12.) * 3.;
}
