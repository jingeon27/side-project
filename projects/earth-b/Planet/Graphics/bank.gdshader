shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
uniform vec2 wind_ms;
uniform float time_s;
uniform float water_level;
uniform float water_mark;
uniform float snow;
uniform float cold;
varying vec3 site;

void vertex() {
    float gust = sin(time_s*1.64 + dot(VERTEX.xz, vec2(.71,.93)));
    if (UV.x>1.5) {
        VERTEX.y += water_level + (.024*sin(VERTEX.x*1.38+VERTEX.z*.71-time_s*.81)
            + .015*cos(VERTEX.z*1.26+time_s*.67))*(1.-cold);
    } else if (UV.x>.5) {
        float aquatic = 1.-smoothstep(-.21,.04,VERTEX.y);
        vec2 drift = mix(.005*wind_ms*(.95+.57*gust),vec2(.05,.04)*gust,aquatic);
        VERTEX.xz += UV.y*drift;
    }
    site = VERTEX;
}

void fragment() {
    float wet = 1.-smoothstep(water_level-.06,water_mark+.12,site.y);
    float sparkle = .5+.5*sin(132.*site.x + 127.*site.z + 5.*sin(78.*site.y));
    vec3 color = COLOR.rgb * (.93+.13*sparkle);
    if (UV.x>1.5) color = mix(color,vec3(.25,.33,.31),cold);
    float cap = snow * smoothstep(water_level,water_level+.18,site.y);
    ALBEDO = mix(color*(1.-wet*.41),vec3(.69,.78,.88),cap);
    ROUGHNESS = mix(.82,.26,wet);
    if (UV.x>.5) BACKLIGHT = color*.34;
}
