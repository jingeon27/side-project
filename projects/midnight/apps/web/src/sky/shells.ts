import {
  AdditiveBlending,
  BufferGeometry,
  Color,
  Float32BufferAttribute,
  Points,
  Scene,
  ShaderMaterial,
} from 'three';

import { climb, duration, range, type IBurst } from './bursts';

// One point per sample along each spark's ballistic path. All shells share the velocity buffer.
const rayCount = 156;
const trailCount = 31;

function trajectories() {
  const velocity: number[] = [];
  const samples: number[] = [];
  const heart: number[] = [];
  for (const ray of range(rayCount)) {
    const a = ray * 2.399963 + Math.random() * 0.087;
    const z = 1 - ((ray + 0.5) * 2) / rayCount;
    const speed = (ray % 4 === 0 ? 0.52 : 0.87) + Math.random() * 0.213;
    const r = Math.sqrt(1 - z * z) * speed;
    const t = (ray * 2 * Math.PI) / rayCount;
    const u = Math.sin(t) ** 3;
    const v = (13 * Math.cos(t) - 5 * Math.cos(2 * t) - 2 * Math.cos(3 * t) - Math.cos(4 * t) + 2) / 16;
    const seed = Math.random();
    for (const sample of range(trailCount)) {
      velocity.push(Math.cos(a) * r, Math.sin(a) * r, z * speed);
      samples.push(sample / (trailCount - 1), seed, Math.random());
      heart.push(u, v);
    }
  }
  const geometry = new BufferGeometry();
  geometry.setAttribute('position', new Float32BufferAttribute(velocity, 3));
  geometry.setAttribute('spark', new Float32BufferAttribute(samples, 3));
  geometry.setAttribute('outline', new Float32BufferAttribute(heart, 2));
  return geometry;
}

const vertexShader = /* glsl */ `
  attribute vec3 spark;
  attribute vec2 outline;
  uniform float age, seed, diameter, density, launchHeight, resolution;
  uniform bool heart;
  uniform vec3 tint, tip;
  varying vec3 light;
  varying vec2 axis;
  varying float span, extent, flare;
  const float life = ${duration / 1000};
  const float climb = ${climb / 1000};
  const float sampleDistance = 1. / ${trailCount - 1}.;

  // The projected chord of each short arc is drawn as a fine streak. That keeps
  // the initial high speed burst continuous even on large or high DPI displays.
  void streak(vec4 p, vec4 q, float halo) {
    vec2 chord = (p.xy / p.w - q.xy / q.w) * (.5 * resolution);
    chord.x *= projectionMatrix[1][1] / projectionMatrix[0][0];
    float stride = length(chord);
    axis = stride > .001 ? chord / stride : vec2(1., 0.);
    span = .5 * stride;
    extent = max(2., stride + halo * density);
    gl_Position = .5 * (p + q);
    gl_PointSize = extent;
  }

  vec4 rocket(float h, float jitter) {
    vec3 p = vec3(h * sin(seed * 41.) * .42 + jitter,
                  -launchHeight * h * (h * .71 + .29), 0.);
    return projectionMatrix * modelViewMatrix * vec4(p, 1.);
  }

  vec4 ballistic(vec3 v, float dt, float gravity, float wind) {
    vec3 p = v * (1. - exp(-2.21 * dt));
    p.xy += vec2(wind,-gravity) * dt * dt;
    return projectionMatrix * modelViewMatrix * vec4(p, 1.);
  }

  void main() {
    float u = spark.x;
    float phase = fract(spark.y + seed);
    float glitter = spark.z;
    flare = 0.;
    if (age < 0.) {
      float f = float(gl_VertexID) / 102.;
      float h = -age / climb + f * .4;
      if (f >= 1. || h > 1.) { gl_Position = vec4(2.,2.,2.,1.); gl_PointSize = 1.; return; }
      float jitter = f * (glitter - .5) * .046;
      flare = exp(-f * 77.);
      streak(rocket(h, jitter),rocket(h + .004, jitter), 4. + 18. * flare);
      light = mix(vec3(1.,.49,.11),tip,flare) * (1.-f) * (.22 + glitter);
      return;
    }

    float t = age / life;
    vec4 anchor = projectionMatrix * modelViewMatrix * vec4(0.,0.,0.,1.);
    if (gl_VertexID == 0) {
      // Brief flash and a slower cooling plume.
      streak(anchor, anchor, 0.);
      gl_PointSize = diameter * (.23 + .86 * (1. - exp(-age * 3.)));
      light = mix(tint, tip, .25) * (.21 + .79 * exp(-age * 6.)) * (1.-t);
      flare = -1.;
      return;
    }

    float a = seed * 6.2831853;
    float gravity = .069 + .044 * phase;
    vec3 v = position;
    v.xy = mat2(cos(a), sin(a), -sin(a), cos(a)) * v.xy;
    float lag = min(age * .98, 1.46 + .61 * phase);
    if (heart) {
      v = vec3(outline, position.z * .12);
      gravity = .031;
      lag *= .36;
    }
    float wind = .015 * sin(seed * 37.);
    float dt = age - u * lag;
    vec4 p = ballistic(v, dt, gravity, wind);
    vec4 q = ballistic(v, dt - lag * sampleDistance, gravity, wind);
    float shimmer = sin(phase * 119. + age * 17. + glitter * 5.);
    float head = exp(-u * 68.);
    float flake = smoothstep(.88, 1., shimmer) * smoothstep(.62, 1., glitter);
    flare = (head * (.21 + .53 * shimmer * shimmer) + flake * .51);
    streak(p, q, 3.7 + flare * 11.);
    float depth = clamp(anchor.w / p.w, .72, 1.42);
    float heat = 1. - smoothstep(.31 + .4 * phase, .72 + .28 * phase, t);
    float hot = smoothstep(.02, .55, 1. - exp(-2.21 * dt));
    float tail = (1. - u) * (.31 + glitter * .65 + 1.17 * flake);
    float lum = (tail + .68 * head) * heat * mix(.12, 1., hot);
    // Short segments otherwise stack up into a white ball at the apex.
    lum *= mix(.38, 1.12, smoothstep(0., 1., span / density));
    lum *= (.54 + .53 * phase) * depth;
    vec3 color = mix(tint, tip, .18 + .58 * head);
    vec3 ember = vec3(1.,.43,.106);
    color = mix(color, ember, .62 * smoothstep(.17,.76,t) + .22 * u);
    light = color * lum * (heart ? .46 : 1.);
  }
`;

const fragmentShader = /* glsl */ `
  uniform float density;
  varying vec3 light;
  varying vec2 axis;
  varying float span, extent, flare;

  void main() {
    vec2 uv = gl_PointCoord * 2. - 1.;
    if (flare < 0.) {
      gl_FragColor = vec4(light * exp(-dot(uv,uv) * 4.), 1.);
      return;
    }
    vec2 delta = uv * vec2(.5, -.5) * extent;
    vec2 d = (delta - axis * clamp(dot(delta,axis),-span,span)) / density;
    float r2 = dot(d,d);
    float line = exp(-r2 * 3.9);
    float glow = exp(-r2 * .45);
    float spark = exp(-r2 * 1.68) + .18 * exp(-r2 * .124);
    float star = exp(-min(abs(d.x),abs(d.y)) * 3.8) * exp(-r2 * .06);
    gl_FragColor = vec4(light * (line * 1.18 + glow * .24 + flare * (spark + .38 * star)),1.);
  }
`;

function makeShell(geometry: BufferGeometry) {
  const uniforms = {
    resolution: { value: 1 },
    age: { value: 0 },
    seed: { value: 0 },
    diameter: { value: 0 },
    density: { value: 1 },
    launchHeight: { value: 0 },
    heart: { value: false },
    tint: { value: new Color() },
    tip: { value: new Color() },
  };
  const material = new ShaderMaterial({
    uniforms,
    vertexShader,
    fragmentShader,
    blending: AdditiveBlending,
    transparent: true,
    depthTest: false,
    depthWrite: false,
  });
  const points = new Points(geometry, material);
  points.frustumCulled = false;
  return { points, uniforms };
}

export function createShells(scene: Scene) {
  const geometry = trajectories();
  const pool: ReturnType<typeof makeShell>[] = [];
  return {
    update(
      bursts: IBurst[],
      elapsed: number,
      aspect: number,
      height: number,
      density: number,
      viewHeight: number,
    ) {
      // Reuse the GPU allocations, including across preview and live celebrations.
      while (pool.length < bursts.length) {
        const shell = makeShell(geometry);
        scene.add(shell.points);
        pool.push(shell);
      }
      pool.forEach(({ points, uniforms }, index) => {
        const burst = bursts[index];
        points.visible = Boolean(burst);
        if (!burst) return;
        const seed = Math.abs(Math.sin(burst.start * 4.16));
        const distance = 5 + 6 * seed;
        const plane = distance * viewHeight;
        const radius = burst.radius * Math.min(1, 0.68 * aspect);
        points.position.set((burst.x - 0.5) * aspect * plane, (0.5 - burst.y) * plane, -distance);
        points.scale.setScalar(radius * plane);
        uniforms.resolution.value = height;
        uniforms.density.value = Math.max(
          0.84,
          density * Math.max(0.61, Math.min(1.12, (radius * height) / (143 * density))),
        );
        uniforms.diameter.value = radius * height * 2;
        uniforms.launchHeight.value = (0.79 - burst.y) / radius;
        uniforms.age.value = (elapsed - burst.start) / 1000;
        uniforms.seed.value = seed;
        uniforms.heart.value = Boolean(burst.heart);
        uniforms.tint.value.set(burst.palette[0]);
        uniforms.tip.value.set(burst.palette[1]);
      });
    },
    dispose() {
      geometry.dispose();
      for (const { points } of pool) points.material.dispose();
    },
  };
}
