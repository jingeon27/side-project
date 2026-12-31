import { afterEach, expect, it, vi } from 'vitest';

import { prepareAvatar } from './prepare-avatar';

afterEach(() => vi.unstubAllGlobals());

it('fills the canvas with white before drawing so transparent pixels do not turn black in the JPEG', async () => {
  const calls: string[] = [];
  const context = {
    fillStyle: '#000',
    fillRect: () => calls.push('fill ' + context.fillStyle),
    drawImage: () => calls.push('draw'),
  };
  vi.stubGlobal('createImageBitmap', async () => ({ width: 640, height: 480, close: () => {} }));
  vi.stubGlobal('document', {
    createElement: () => ({
      width: 0,
      height: 0,
      getContext: () => context,
      toBlob: (done: (blob: Blob) => void) => done(new Blob(['jpeg'], { type: 'image/jpeg' })),
    }),
  });
  const avatar = await prepareAvatar(new File(['png'], 'logo.png', { type: 'image/png' }));
  expect(avatar.type).toBe('image/jpeg');
  expect(calls).toEqual(['fill #fff', 'draw']);
});
