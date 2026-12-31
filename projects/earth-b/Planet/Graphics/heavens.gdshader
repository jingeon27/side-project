shader_type sky;
uniform sampler2D noise_field : repeat_enable, filter_linear_mipmap;
uniform vec3 solar = vec3(-.45,.68,-.56);
uniform float time_s;
uniform vec2 drift;
uniform float cloud_cover;
uniform float rain;
uniform float dusk;
uniform float night;
uniform float latitude;
uniform float sheet_light;
uniform float dust;
uniform int biome;
uniform bool cloudy = true;

float clouds(vec2 p) {
    vec2 curl = vec2(texture(noise_field,p*.73).r,texture(noise_field,p*.83+vec2(.37,.25)).r)-.5;
    p += .066*curl;
    return .53*texture(noise_field,p).r + .28*texture(noise_field,p*2.64).r +
        .13*texture(noise_field,p*6.81).r + .06*texture(noise_field,p*15.2).r;
}

vec3 after_dark(vec3 d, float high, float scatter) {
    vec2 sphere = vec2(atan(d.x,-d.z),asin(clamp(d.y,-1.,1.)));
    vec3 dark = mix(vec3(.042,.067,.146),vec3(.002,.004,.021),smoothstep(-.1,.72,high));
    vec2 p = sphere*114.;
    vec2 id = floor(p);
    vec3 rand = fract(id.xyx * vec3(.1321,.102,.1103));
    rand += dot(rand,rand.zyx+26.4);
    rand = fract((rand.xyy+rand.yzx)*rand.zxy);
    vec2 star = fract(p)-.15-.7*rand.xy;
    float sparkle = smoothstep(.946,1.,rand.z)*exp(-dot(star,star)*72.);
    float twinkle = .83+.17*sin(time_s*(1.7+rand.y)+rand.x*TAU);
    dark += vec3(.69,.79,1.)*smoothstep(.02,.26,high)*sparkle*twinkle*(1.-cloud_cover);
    // Pale ribbons brighten only towards high-latitude horizons.
    float polar = smoothstep(.76,.929,abs(latitude));
    if (polar > 0.) {
        float flow = texture(noise_field,vec2(sphere.x*.14+.0016*time_s,.23)).r;
        float altitude = high-.26-.125*sin(sphere.x*3.+.029*time_s)-.37*(flow-.52);
        float veil = texture(noise_field,vec2(sphere.x*.82+.013*altitude,.0031*time_s)).r;
        vec3 hue = mix(vec3(.026,.58,.32),vec3(.32,.084,.47),smoothstep(.01,.29,altitude));
        dark += hue*polar*veil*exp(-6.1*abs(altitude))*smoothstep(-.02,.042,altitude)*smoothstep(.0,.18,high);
    }
    float halo = pow(scatter,53.)*.14 + pow(scatter,1260.)*.36;
    float craters = texture(noise_field,d.xy*6.2).r;
    float disc = smoothstep(.99964,.999702,scatter)*(.93+.51*craters);
    return dark+vec3(.71,.835,1.)*(halo+disc);
}

void sky() {
    vec3 d = EYEDIR;
    float high = clamp(d.y,0.,1.);
    float scatter = clamp(dot(d,solar),0.,1.);
    float dim = clamp(cloud_cover*.82+rain*.18,0.,1.);
    vec3 air = mix(vec3(.57,.785,.98),vec3(.023,.181,.562),pow(smoothstep(.0,.73,high),.44));
    if (biome == 2 || biome == 4) air = mix(air,vec3(1.,.72,.46),.52*exp(-high*6.));
    if (biome == 5) air = mix(air, vec3(.34,.53,.74),.31);
    vec3 evening = mix(vec3(1.14,.347,.105),vec3(.047,.037,.145),pow(smoothstep(0.,.58,high),.66));
    air = mix(air,evening,dusk);
    air = mix(air,vec3(.31,.401,.52)*(1.-.53*dusk),dim*dim);
    air += vec3(.96,.73,.41) * (.32*pow(scatter,18.)+1.68*pow(scatter,570.)+
        3.5*smoothstep(.999962,.999985,scatter))*(1.-.92*dim);
    if (night > .0) air = mix(air, after_dark(d,high,scatter), night);
    if (cloudy && d.y > 0.) {
        vec2 plane = d.xz/(high+.048);
        vec2 p = plane*.092 - drift*.00046;
        // High, wind-sheared ice wisps and a lower broken cloud deck.
        vec2 cis = plane*vec2(.036,.147)-drift*.00023;
        float cirrus = smoothstep(.49,.74,clouds(cis))*smoothstep(.015,.33,high);
        air = mix(air,vec3(.91,.95,1.)*(1.-.66*dusk),cirrus*.36*(1.-.88*night));
        float f = clouds(p);
        float threshold = mix(.696,.246,cloud_cover);
        float body = smoothstep(threshold-.04,threshold+.079,f);
        float top = clouds(p*.945 + .016*solar.xz + vec2(.0004*time_s,0.));
        float shade = clamp(.57 + 3.5*(f-top) - .67*(f-.42),0.,1.);
        float rim = smoothstep(.13,.56,body)*(1.-smoothstep(.58,1.,body));
        vec3 lit = mix(vec3(.383,.482,.63),vec3(1.31,1.32,1.34),shade);
        lit = mix(lit,mix(vec3(.17,.118,.22),vec3(1.,.47,.245),shade),dusk);
        lit += vec3(1.,.71,.44)*rim*(.16+1.35*pow(scatter,9.));
        vec3 silver = vec3(.26,.39,.65)*pow(scatter,12.)*(.08+rim*.36);
        lit = mix(lit,vec3(.058,.091,.166)*(.4+.53*shade)+silver,night);
        lit *= 1.-.63*dim*dim;
        lit += vec3(.33,.383,.54)*sheet_light*smoothstep(.29,.83,top);
        float horizon = smoothstep(.002,.105,high);
        air = mix(air,lit,body*horizon);
    }
    COLOR = mix(air,vec3(.735,.393,.147)*(1.-.58*dusk-.28*night),dust*(.84-.48*high));
}
