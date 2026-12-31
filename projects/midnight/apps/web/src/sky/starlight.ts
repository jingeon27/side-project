import { AdditiveBlending, BufferGeometry, Float32BufferAttribute, Points, ShaderMaterial } from 'three';

import { range } from './bursts';

const vertexShader = /* glsl */ `
  uniform float seconds, aspect, density, finalSeconds, dial, axis;
  uniform bool celebrating;
  varying vec3 light;
  varying float shape, spin;

  void main() {
    float phase = position.z;
    float t = seconds + phase * 173.;
    vec2 uv = position.xy;
    float size;
    shape = 0.;
    spin = 0.;
    vec3 amber = vec3(1.,.62,.16);
    vec3 pearl = vec3(1.,.85,.55);
    vec3 ice = vec3(.31,.69,1.);
    float pulse = .5 + .5*sin(t * (1.05 + phase*2.));
    if (gl_VertexID < 160) {
      // Two comets have staggered flight times and independent luminous tails.
      float second = step(79.5, float(gl_VertexID));
      float u = mod(float(gl_VertexID), 80.) / 80.;
      float flight = mod(seconds + .43 + second * 3.7, 8.1) * .75;
      float dx = (flight - u*.35) * .55;
      uv = vec2(.7 - .24 * second - dx, .008 + dx * .36);
      float fade = smoothstep(.0, .21, flight) * (1.-smoothstep(.64, 1., flight));
      size = mix(3., 18., exp(-u*30.));
      light = mix(ice, vec3(1.,.92,.73), exp(-u * 10.)) * fade * (1.-u);
    } else if (gl_VertexID < 810) {
      uv.y *= .68;
      float large = step(.955,phase);
      size = mix(2. + 3.*pulse, 8. + 15.*pulse, large);
      light = mix(ice,vec3(1.,.85,.63),position.y) * (.15 + pulse * pulse) * (1. + large);
      shape = large;
    } else if (gl_VertexID < 990) {
      float fall = fract(position.y + seconds * (.089 + phase*.09));
      float climb = fract(position.y - seconds * (.01 + phase*.025));
      uv.y = celebrating ? fall : .95 - .56 * (1.-climb);
      uv.x += .024 * sin(t * .69) + .009 * sin(t*1.38);
      float opacity = sin(3.14159 * (celebrating ? fall : climb));
      size = (celebrating ? 6. : 4.) + phase * phase * 12.;
      light = mix(amber, pearl, position.x) * opacity * (.27 + pulse*.8);
      if (celebrating) {
        if (phase < .34) light = ice * opacity;
        shape = 2.;
        spin = t * (2. + phase*2.);
      }
    } else {
      // Two counterbalanced comet tails orbit the last ten digits, brightening toward midnight.
      float k = float(gl_VertexID - 990);
      float stream = step(640., k);
      float u = mod(k,640.) / 640.;
      float radius = .263 * dial;
      float angle = seconds * 2.9 - u * 3.36 + stream * 3.14159;
      float twist = sin(phase*27. + seconds * 6.) * u * .083;
      float x = cos(angle) * radius * (1.15 + twist);
      float y = sin(angle) * radius * (.54 + twist) + .14*x;
      float grain = u * u * radius * .41;
      uv = vec2(.5 + x / aspect, axis + y) + (position.xy - .5) * grain;
      size = 4. + 7. * phase + 12. * exp(-u * 35.);
      light = mix(vec3(.54,.8,1.), vec3(1.,.72,.27),stream) * (1.-u) * (.36 + pulse);
      light *= 1.4 + .09 * (10. - finalSeconds);
      shape = step(.96,phase);
    }
    gl_Position = vec4(uv.x*2.-1., 1.-uv.y*2., 0., 1.);
    gl_PointSize = size * density * clamp(aspect+.25, .75, 1.);
  }
`;

const fragmentShader = /* glsl */ `
  varying vec3 light;
  varying float shape, spin;
  void main() {
    vec2 p = gl_PointCoord * 2. - 1.;
    float d = dot(p,p);
    float alpha = exp(-d*18.) + .23*exp(-d*3.);
    if (shape > 0.) {
      vec2 q = abs(p);
      alpha += exp(-18.*min(q.x,q.y))*max(0.,1.-length(q));
    }
    if (shape > 1.) {
      vec2 q = abs(mat2(cos(spin),sin(spin),-sin(spin),cos(spin))*p);
      alpha = (1.-smoothstep(.7,.88,q.y)) * (1.-smoothstep(.08,.19,q.x-.19*abs(cos(spin*1.45))));
    }
    gl_FragColor = vec4(alpha*light, 1.);
  }
`;

export function createStarlight() {
  const uniforms = {
    seconds: { value: 0 },
    density: { value: 1 },
    aspect: { value: 1 },
    celebrating: { value: false },
    finalSeconds: { value: 0 },
    dial: { value: 1 },
    axis: { value: 0.5 },
  };
  const geometry = new BufferGeometry();
  geometry.setAttribute(
    'position',
    new Float32BufferAttribute(
      range(2270 * 3).map(() => Math.random()),
      3,
    ),
  );
  const material = new ShaderMaterial({
    uniforms,
    vertexShader,
    fragmentShader,
    blending: AdditiveBlending,
    transparent: true,
    depthWrite: false,
    depthTest: false,
  });
  const points = new Points(geometry, material);
  points.frustumCulled = false;
  return {
    points,
    resize(dial: number, axis: number) {
      uniforms.dial.value = dial;
      uniforms.axis.value = axis;
    },
    update(seconds: number, aspect: number, density: number, celebrating: boolean, finalSeconds: number) {
      uniforms.finalSeconds.value = finalSeconds;
      geometry.setDrawRange(0, finalSeconds > 0 ? 2270 : 990);
      uniforms.seconds.value = seconds;
      uniforms.aspect.value = aspect;
      uniforms.density.value = density;
      uniforms.celebrating.value = celebrating;
    },
    dispose() {
      material.dispose();
      geometry.dispose();
    },
  };
}
