import { afterEach, describe, expect, it, vi } from 'vitest';

const sdk = vi.hoisted(() => ({
  init: vi.fn(() => ({ promise: Promise.resolve() })),
  track: vi.fn(() => ({ promise: Promise.resolve() })),
}));
vi.mock('@amplitude/analytics-browser', () => sdk);

afterEach(() => {
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
  vi.resetModules();
  vi.clearAllMocks();
});

describe('New Year analytics', () => {
  it('skips SDK initialization and events without a key', async () => {
    vi.stubEnv('VITE_AMPLITUDE_API_KEY', '  ');
    const { measure, measureShare } = await import('./analytics');
    measure('enter');
    measureShare('clicked', 'link', 'sheep');
    await vi.dynamicImportSettled();
    expect(sdk.init).not.toHaveBeenCalled();
    expect(sdk.track).not.toHaveBeenCalled();
  });

  it('keeps URLs, letter fragments and fortune text out of view and action events', async () => {
    vi.stubGlobal('location', new URL('https://example.com/?name=someone#card=1.private'));
    vi.stubEnv('VITE_AMPLITUDE_API_KEY', 'test-key');
    vi.stubEnv('VITE_AMPLITUDE_STAGE', 'production');
    const { measure } = await import('./analytics');
    measure('enter');
    measure('select', 'pouch');
    measure('create', 'pouch');
    measure('receive', 'pouch');
    measure('open', 'pouch');
    measure('fortune');
    measure('send-fortune');
    measure('invalid');
    await vi.waitFor(() => expect(sdk.track).toHaveBeenCalledTimes(8));
    expect(sdk.init).toHaveBeenCalledExactlyOnceWith('test-key', undefined, {
      autocapture: false,
      remoteConfig: { fetchRemoteConfig: false },
      identityStorage: 'none',
      trackingOptions: { ipAddress: false, language: false, platform: false },
    });
    const base = { surface: 'new-year', stage: 'production' };
    expect(sdk.track.mock.calls).toEqual([
      ['cards_opened', base],
      ['card_template_selected', { ...base, design: 'pouch' }],
      ['message_create_clicked', { ...base, design: 'pouch' }],
      ['new_year_card_received', { ...base, design: 'pouch' }],
      ['new_year_action_clicked', { ...base, design: 'pouch', action: 'open' }],
      ['new_year_action_clicked', { ...base, action: 'fortune' }],
      ['new_year_action_clicked', { ...base, action: 'send-fortune' }],
      ['new_year_invalid_link_opened', base],
    ]);
  });

  it('distinguishes export intent from browser-confirmed success', async () => {
    vi.stubEnv('VITE_AMPLITUDE_API_KEY', 'test-key');
    vi.stubEnv('VITE_AMPLITUDE_STAGE', 'preview');
    const { measureShare } = await import('./analytics');
    measureShare('clicked', 'kakao', 'sheep');
    measureShare('clicked', 'share', 'sheep');
    measureShare('clicked', 'link', 'sheep');
    measureShare('exported', 'link', 'sheep');
    await vi.waitFor(() => expect(sdk.track).toHaveBeenCalledTimes(4));
    const base = { surface: 'new-year', stage: 'preview', design: 'sheep' };
    expect(sdk.track.mock.calls).toEqual([
      ['postcard_action_clicked', { ...base, method: 'kakao' }],
      ['postcard_action_clicked', { ...base, method: 'share' }],
      ['postcard_action_clicked', { ...base, method: 'link' }],
      ['postcard_exported', { ...base, method: 'link' }],
    ]);
  });
});
