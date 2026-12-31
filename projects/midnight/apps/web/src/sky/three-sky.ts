import { PerspectiveCamera, Scene, WebGLRenderer } from 'three';

import type { ISky } from './bursts';
import { createOrbits } from './orbits';
import { createShells } from './shells';
import { createStarlight } from './starlight';

export function createThreeSky(onFailure: () => void): ISky | null {
  const canvas = document.createElement('canvas');
  const context = canvas.getContext('webgl2', { alpha: false, antialias: false, depth: false });
  if (!context) return null;
  canvas.dataset.renderer = 'three';
  const renderer = new WebGLRenderer({ canvas, context, alpha: false, antialias: false, depth: false });
  const camera = new PerspectiveCamera(43, 1, 0.1, 40);
  const viewHeight = 2 * Math.tan((camera.fov * Math.PI) / 360);
  const scene = new Scene();
  const stars = createStarlight();
  const shells = createShells(scene);
  const orbits = createOrbits();
  scene.add(stars.points, orbits.rim, orbits.belt);
  canvas.addEventListener('webglcontextlost', onFailure);
  renderer.debug.onShaderError = (gl, program, vertex, fragment) => {
    console.error(
      'Sky shader failure',
      gl.getProgramInfoLog(program),
      gl.getShaderInfoLog(vertex),
      gl.getShaderInfoLog(fragment),
    );
    queueMicrotask(onFailure);
  };
  return {
    canvas,
    resize(width, height, dial, axis) {
      camera.aspect = width / height;
      camera.updateProjectionMatrix();
      // Cap fill rate on high density phones and external displays.
      renderer.setPixelRatio(Math.min(devicePixelRatio, 2, Math.sqrt(2_300_000 / (width * height))));
      renderer.setSize(width, height, false);
      orbits.resize(dial, axis, camera.aspect, renderer.getPixelRatio(), viewHeight);
      stars.resize(dial, axis);
    },
    paint(elapsed, bursts, celebrating, finalSeconds) {
      const seconds = elapsed / 1000;
      const density = renderer.getPixelRatio();
      stars.update(seconds, camera.aspect, density, celebrating, finalSeconds);
      orbits.update(seconds, celebrating, finalSeconds);
      shells.update(bursts, elapsed, camera.aspect, canvas.height, density, viewHeight);
      renderer.render(scene, camera);
    },
    dispose() {
      canvas.removeEventListener('webglcontextlost', onFailure);
      shells.dispose();
      stars.dispose();
      orbits.dispose();
      renderer.dispose();
      if (!context.isContextLost()) renderer.forceContextLoss();
      canvas.remove();
    },
  };
}
