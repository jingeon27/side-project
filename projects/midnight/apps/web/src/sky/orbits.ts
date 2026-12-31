import {
  AdditiveBlending,
  BufferGeometry,
  Float32BufferAttribute,
  Mesh,
  PlaneGeometry,
  Points,
  ShaderMaterial,
  Vector2,
} from 'three';

import { range } from './bursts';

// The bezel and the dust share the same origin and apparent diameter as the HTML dial.
// The particles themselves live in perspective space, on a tilted disk around it.
const bezel = /* glsl */ `
  uniform vec2 center;
  uniform float diameter, aspect;
  varying vec2 plane;
  void main(){
    plane = position.xy;
    vec2 screen = center + plane*diameter / vec2(aspect,1.);
    gl_Position = vec4(screen*2.-1.,0.,1.);
  }
`;

const gilding = /* glsl */ `
  uniform float time, tension, wave;
  varying vec2 plane;
  float ridge(float d, float width) {
    return 1. - smoothstep(width,width+fwidth(d),abs(d));
  }

  void main() {
    float r = length(plane);
    if (r < .323 || r > .84) discard;
    float a = atan(plane.y,plane.x);
    float phi = a + time * .18;
    float d = r - .451;
    // Alternating hard and broad reflections in the rolled edge of the dial.
    vec3 gold = vec3(1.,.54,.135);
    vec3 pearl = vec3(1.,.85,.55);
    float gloss = pow(.5+.5*cos(phi*4.+sin(phi*3.)),9.);
    float edge = .41 + .28*sin(a*7.+.44*time) + .5*gloss;
    vec3 light = pearl * edge * (ridge(d,.00145)+.46*ridge(d-.006,.00075));
    light += gold * exp(-120.*abs(d)) * (.14 + .32*gloss + .26*tension);
    float fleck = pow(max(0.,cos(a*7. + sin(a*13.) + time*.34)),19.);
    float scatter = 0.32 + .42*gloss + .3*fleck;
    float fibers = sin(a*96.+1.6*sin(a*53.)+time) * sin(a*22.-time*.8);
    float falloff = exp(-max(0., d) * 18.) * smoothstep(-.025,.01,d);
    light += mix(vec3(.26,.42,1.), gold,gloss) * scatter * falloff * (.36 + fibers*.19 + tension*.5);
    light += gold*gloss*.49*ridge(r-.483,.001);
    light += pearl*ridge(r-.41,.0011)*(.12+.54*gloss);
    float pulse = (1.-wave) * exp(-abs(r-.45-.39*wave)*32.);
    light += pulse * (1.+fibers*.32)*pearl;
    gl_FragColor = vec4(light,1.);
  }
`;

const dust = /* glsl */ `
  uniform float time, density, tension, diameter, aspect, wave;
  uniform vec2 center;
  varying vec3 color;
  varying float glint;
  void main() {
    float seed = position.z;
    float t = time * (.084 + seed*.047);
    float a = position.x * 6.283185 + t;
    float w = position.y-.5;
    float size = .637 + w*w*w*.46;
    float drift = time*.22 + 2.5*a;
    // Two braided streams share a plane that slowly tilts in depth.
    float arc = sin(a*3. + t*2.7);
    float wake = .049*arc;
    float haze = sin(seed*550. + t) * pow(abs(w)*2.,5.);
    float r = size + wake + .007*sin(seed*190.)+.053*haze;
    float h = .009*cos(seed*93. + a) + .058*haze + .025*cos(2.*drift);
    float opening = .49+.095*sin(time*.23);
    vec3 p = vec3(cos(a)*r, sin(a)*r*opening + h, sin(a)*r*.82);
    float tilt = -.26+.112*sin(time*.15);
    p.xy = mat2(cos(tilt),sin(tilt),-sin(tilt),cos(tilt))*p.xy;
    float intensity = .5+.5*sin(a*5. - time*.47);
    float spark = .5+.5*sin(2.*time + seed*431.);
    float rarity = pow(position.z,22.);
    float jet = wave * (1.-smoothstep(.76,.95,wave)) * (1.1+.75*seed);
    p *= 1. + jet;
    vec4 mv = modelViewMatrix * vec4(p,1.);
    gl_Position = projectionMatrix * mv;
    // Project relative to the same center as the flat dial at any aspect ratio.
    gl_Position.xy += (2.*center-1.) * gl_Position.w;
    float depth = -modelViewMatrix[3].z / (-mv.z);
    float distanceToFace = length((.5+.5*gl_Position.xy/gl_Position.w-center)*vec2(aspect,1.))/diameter;
    float visible = smoothstep(.426,.549,distanceToFace);
    float light = (.13+intensity*.68) * (.31+1.2*spark) * (.7+rarity*1.2);
    color = mix(vec3(1.,.45,.081), vec3(1.,.87,.52),spark) * visible * light;
    color *= (1. + 2.*wave) * (1.-smoothstep(.45,.75,wave)) + (1.+tension*.54)*smoothstep(.95,1.,wave);
    glint = rarity*spark*spark;
    gl_PointSize = density*depth*(1.9 + spark*1.3 + 7.*glint);
  }
`;
const sparkle = /* glsl */ `
  varying vec3 color;
  varying float glint;
  void main(){
    vec2 p = abs(gl_PointCoord - .5)*2.;
    float d = dot(p,p);
    float lamp = exp(-d*9.) + .23*exp(-d*2.8);
    lamp += glint * exp(-min(p.x,p.y)*26.)*(1.-smoothstep(0.,1.,length(p)));
    gl_FragColor = vec4(color*lamp,1.);
  }
`;

export function createOrbits() {
  const uniforms = {
    time: { value: 0 },
    density: { value: 1 },
    aspect: { value: 1 },
    diameter: { value: 1 },
    center: { value: new Vector2(0.5, 0.5) },
    tension: { value: 0 },
    wave: { value: 1 },
  };
  function material(vertexShader: string, fragmentShader: string) {
    return new ShaderMaterial({
      uniforms,
      vertexShader,
      fragmentShader,
      blending: AdditiveBlending,
      transparent: true,
      depthTest: false,
      depthWrite: false,
    });
  }
  const rim = new Mesh(new PlaneGeometry(1.7, 1.7), material(bezel, gilding));
  const particles = new BufferGeometry();
  particles.setAttribute(
    'position',
    new Float32BufferAttribute(
      range(6200 * 3).map(() => Math.random()),
      3,
    ),
  );
  const belt = new Points(particles, material(dust, sparkle));
  rim.frustumCulled = false;
  belt.frustumCulled = false;
  belt.position.z = -6;
  return {
    rim,
    belt,
    resize(diameter: number, axis: number, aspect: number, density: number, viewHeight: number) {
      uniforms.diameter.value = diameter;
      uniforms.center.value.y = 1 - axis;
      uniforms.aspect.value = aspect;
      uniforms.density.value = density;
      belt.scale.setScalar(-belt.position.z * viewHeight * diameter);
    },
    update(seconds: number, celebrating: boolean, finalSeconds: number) {
      uniforms.time.value = seconds;
      uniforms.tension.value = finalSeconds > 0 ? (11 - finalSeconds) / 10 : 0;
      uniforms.wave.value = celebrating ? Math.min(1, seconds / 1.35) : 1;
    },
    dispose() {
      rim.geometry.dispose();
      rim.material.dispose();
      particles.dispose();
      belt.material.dispose();
    },
  };
}
