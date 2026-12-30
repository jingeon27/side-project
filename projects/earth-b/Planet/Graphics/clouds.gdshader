shader_type spatial;
render_mode unshaded, depth_draw_never, fog_disabled;
#include "res://Graphics/atmosphere.gdshaderinc"
varying vec3 sphere;
void vertex() { sphere = normalize(VERTEX); }
void fragment() {
    vec3 n = normalize(sphere);
    vec3 eye = normalize(CAMERA_POSITION_WORLD - n*10.145);
    float alpha = vapor(n);
    float density = vapor(normalize(n+sunlight*.006));
    vec2 uv = coordinates(n);
    float folds = texture(weather,uv*vec2(29.,17.)+vec2(.0,time_s*.004)).r;
    float detail = texture(weather,uv*89.).r;
    float grain = .74*folds+.26*detail-.5;
    float elevation = dot(n,sunlight);
    float light = smoothstep(-.17,.41,elevation);
    float dusk = exp(-pow(abs(elevation+.045)*8.,2.));
    float rim = pow(1.-clamp(dot(eye,n),0.,1.), 3.);
    float lining = max(0.,alpha-density);
    vec3 white = mix(vec3(.026,.059,.143),vec3(.92,.986,1.),light);
    white += vec3(.76,.26,.066)*dusk;
    ALBEDO = white*(.68+.35*max(0.,elevation)+.46*lining-.15*density+grain*.56) + vec3(.19,.4,.68)*rim*light;
    ALPHA = alpha*clamp(.36+.31*light+.16*rim+grain*.61,.15,.94);
}
