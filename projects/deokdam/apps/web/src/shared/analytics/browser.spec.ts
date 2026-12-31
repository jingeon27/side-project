import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { event } from './events';

const sdk = vi.hoisted(() => ({ init: vi.fn(), track: vi.fn(), createInstance: vi.fn() }));
vi.mock('@amplitude/analytics-browser', () => ({ createInstance: sdk.createInstance }));

beforeEach(() => {
  vi.resetModules();
  vi.clearAllMocks();
  sdk.createInstance.mockReturnValue({ init: sdk.init, track: sdk.track });
  vi.stubGlobal('window', {});
});
afterEach(() => {
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
});

describe('browser analytics', () => {
  it('never loads the SDK without a key', async () => {
    vi.stubEnv('NEXT_PUBLIC_DEOKDAM_AMPLITUDE_KEY', '');
    const { analyticsDeviceId, track } = await import('./browser');
    track(event.JournalImported, { count: 1 });
    await vi.dynamicImportSettled();
    expect(sdk.createInstance).not.toHaveBeenCalled();
    expect(analyticsDeviceId()).toBeUndefined();
  });

  it('sends events in order when they arrive before the SDK', async () => {
    vi.stubEnv('NEXT_PUBLIC_DEOKDAM_AMPLITUDE_KEY', 'test-key');
    const { track } = await import('./browser');
    track(event.JournalImported, { count: 1 });
    track(event.JournalImported, { count: 2 });
    expect(sdk.track).not.toHaveBeenCalled();
    await vi.waitFor(() => expect(sdk.track).toHaveBeenCalledTimes(2));
    expect(sdk.init).toHaveBeenCalledExactlyOnceWith(
      'test-key',
      expect.objectContaining({ identityStorage: 'none', autocapture: false }),
    );
    expect(sdk.track.mock.calls.map(([, properties]) => properties)).toEqual([{ count: 1 }, { count: 2 }]);
  });
});
