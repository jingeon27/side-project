shader_type spatial;
render_mode unshaded, blend_mix, cull_back, depth_draw_never, shadows_disabled, fog_disabled;
uniform float time_s;
uniform sampler2D turbulence : repeat_enable, filter_linear_mipmap;
varying vec3 point;
varying vec4 info;

float grain(vec3 p) {
    p = fract(p * vec3(.1321,.102,.1103));
    p += dot(p,p.yzx+26.4);
    return fract((p.x+p.y)*p.z);
}
void vertex(){
    info = INSTANCE_CUSTOM;
    float kind = info.r;
    float t = time_s*1.4 + info.g*49.;
    vec3 p = VERTEX;
    if (kind < .5) {
        // Short rods constrict near the middle before two daughters separate.
        float waist = info.a*exp(-p.x*p.x*22.);
        VERTEX.yz *= (1.07-waist*.79)*(1.+.24*p.x*p.x);
        VERTEX.x *= 1.+.38*info.a;
        VERTEX.y += .18*sin(p.x*3.1+t*3.);
    } else if (kind < 1.5) {
        VERTEX.yz *= 1.+.085*sin(p.x*18.+t*.24);
    } else if (kind < 2.5) {
        VERTEX.yz *= (.87-.18*p.x+.065*sin(p.x*8.-t*2.3));
        VERTEX.y += .18*sin(p.x*3.+t*2.);
    } else if (kind < 3.5) {
        VERTEX *= .79+.19*sin(p.x*7.+p.z*3.)+.15*cos(p.y*7.);
    }
    point = p;
}
void fragment(){
    float kind = info.r;
    float seed = info.g;
    vec3 p = point;
    float t = time_s*.53+seed*61.;
    float lambert = max(0.,dot(normalize(NORMAL),normalize(vec3(-.53,.77,.28))));
    float rim = 1.-clamp(dot(normalize(NORMAL),VIEW),0.,1.);
    float halo = pow(rim,1.67);
    float grains = grain(floor(p*49.));
    float cell = texture(turbulence,p.xy*.94+p.z*.37+seed).r;
    float edge = smoothstep(.28,.74,rim)*(1.-smoothstep(.74,1.,rim));
    float phase = .5+.5*cos(19.*rim);
    float opacity = .68;
    vec3 rgb;
    if(kind < .5) {
        float genome = 1.-smoothstep(.03,.36,abs(p.y+.35*sin(7.*p.x+t)));
        rgb = vec3(.061,.63,.71)*(.38+grains*.45+.44*genome)+vec3(.33,1.28,1.4)*edge;
        opacity = .36+.47*edge+.22*genome;
    } else if(kind < 1.5) {
        float r = length(p.xy);
        float a = atan(p.y,p.x);
        bool diatom = seed > .56;
        float ribs = diatom ? cos(p.x*77.+abs(p.y)*3.2) : cos(a*29.+r*6.);
        float rings = .5+.5*cos(.23*ribs+36.*r);
        float lattice = smoothstep(.27,.84,ribs) * smoothstep(.11,.6,r);
        vec3 pigment = diatom ? vec3(.84,.36,.037) : vec3(.124,.62,.052);
        vec3 gold = diatom ? vec3(1.25,.94,.37) : vec3(.72,1.21,.33);
        vec2 stroma = fract(p.xy*3.3+.17*vec2(sin(t),cos(t)))-.5;
        float chloroplast = (1.-smoothstep(.19,.42,length(stroma)))*smoothstep(.34,.64,cell);
        rgb = pigment*(.17+.66*cell+.17*grains+chloroplast*.83) +
            gold*(.25*edge+.13*rings+.46*lattice+.52*halo);
        if(diatom) rgb += gold*.64*(1.-smoothstep(.00,.047,abs(p.y)));
        else rgb += vec3(.34,.74,.139)*(1.-smoothstep(.11,.167,r));
        opacity = .61+.23*edge+.26*chloroplast;
    } else if(kind < 2.5) {
        // Semitransparent pellicle, food vacuoles, kidney-like nucleus and oral groove.
        vec2 uv = vec2(p.x,p.y+.056*sin(p.x*6.+t*3.));
        vec2 k = (uv-vec2(-.17,.12))*vec2(1.9,1.);
        k.y += .16*sin(k.x*5.+.25);
        float nucleus = 1.-smoothstep(.245,.344,length(k));
        float inner = smoothstep(.23,.32,length(k))*(1.-smoothstep(.30,.36,length(k)));
        float granules = .4*grains+.6*cell;
        rgb = vec3(.11,.46,.48)*(.38+.66*granules);
        float vacuoles = 0.;
        for(int i=0;i<7;i++) {
            float h = float(i)+seed;
            vec2 c = vec2(.68*cos(3.9*h+.065*t),.59*sin(2.6*h+.092*t));
            float r = length((uv-c)*vec2(1.95,1.));
            float radius = .111+.055*sin(h*47.+t);
            float ring = 1.-smoothstep(.008,.034,abs(r-radius));
            float full = 1.-smoothstep(.65*radius,radius,r);
            rgb += vec3(.55,.92,.83)*ring*.65 + vec3(.39,.83,.104)*full*(.12+.8*info.a);
            vacuoles += ring*.47+full*.35;
        }
        rgb = mix(rgb,vec3(.33,.192,.54)*(.85+.92*granules),nucleus*.92);
        rgb += vec3(.95,.64,1.)*inner*.61;
        float groove = max(.0,1.-smoothstep(.012,.084,abs(uv.y+.5-.6*uv.x)))*smoothstep(.04,.74,uv.x);
        rgb += vec3(.29,.74,.84)*(.41*groove+.15*phase*rim+.49*edge+.39*halo);
        opacity = .34+vacuoles+.31*nucleus+.42*edge+.18*groove+.18*halo;
    } else if(kind < 3.5) {
        rgb = vec3(.68,.303,.062)*(.14+.46*grains+.61*cell)+vec3(.92,.69,.32)*edge*.31;
        opacity = .39+.52*cell;
    } else {
        rgb = mix(vec3(.31,.69,.68),vec3(.72,.94,.84),seed);
        opacity = (.18+.46*seed)*(1.-smoothstep(.0,.92,rim));
    }
    float distance_fog = smoothstep(9.,17.,length(VERTEX));
    rgb *= (.79+.53*lambert)*(1.-.65*distance_fog);
    ALBEDO = rgb;
    ALPHA = clamp(opacity * info.b * (1.-.54*distance_fog),0.,.97);
}
