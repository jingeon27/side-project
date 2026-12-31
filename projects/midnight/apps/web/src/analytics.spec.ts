import { afterEach, beforeEach, expect, it, vi } from 'vitest';

const sdk = vi.hoisted(() => ({ createInstance: vi.fn(), init: vi.fn(), track: vi.fn() }));
vi.mock('@amplitude/analytics-browser', () => ({ createInstance: sdk.createInstance }));

beforeEach(() => {
  vi.stubGlobal('window', {});
  vi.stubEnv('VITE_MIDNIGHT_AMPLITUDE_API_KEY', 'test-only');
  sdk.createInstance.mockReturnValue({ init: sdk.init, track: sdk.track });
  sdk.init.mockReturnValue({ promise: Promise.resolve() });
  sdk.track.mockReturnValue({ promise: Promise.resolve() });
});

afterEach(() => {
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
  vi.resetAllMocks();
  vi.resetModules();
});

it('키가 없거나 비어 있으면 SDK를 초기화하지 않는다', async () => {
  const { track } = await import('./analytics');
  vi.stubEnv('VITE_MIDNIGHT_AMPLITUDE_API_KEY', undefined);
  await track('countdown_viewed', { year: 2027 });
  vi.stubEnv('VITE_MIDNIGHT_AMPLITUDE_API_KEY', '  ');
  await track('firework_launched', { preview: false });
  expect(sdk.createInstance).not.toHaveBeenCalled();
  expect(sdk.track).not.toHaveBeenCalled();
});

it('처음 한 번만 연결하고 공유 클릭과 결과, 실제 새해와 미리보기를 구분한다', async () => {
  const { track } = await import('./analytics');
  expect(sdk.createInstance).not.toHaveBeenCalled();
  await Promise.all([
    track('share_clicked', { method: 'native' }),
    track('share_result', { method: 'native', result: 'cancel' }),
    track('share_clicked', { method: 'copy' }),
    track('share_result', { method: 'copy', result: 'success' }),
    track('celebration_viewed', { year: 2027, preview: true }),
    track('celebration_viewed', { year: 2027, preview: false }),
  ]);
  expect(sdk.init).toHaveBeenCalledTimes(1);
  expect(sdk.init).toHaveBeenCalledWith(
    'test-only',
    expect.objectContaining({
      autocapture: false,
      customEnrichment: false,
      remoteConfig: { fetchRemoteConfig: false },
      enableDiagnostics: false,
      trackingOptions: { ipAddress: false, language: false, platform: false },
      identityStorage: 'none',
      transport: { type: 'fetch', referrerPolicy: 'no-referrer' },
    }),
  );
  const common = { service: 'midnight', timezone: 'Asia/Seoul' };
  expect(sdk.track.mock.calls).toEqual([
    ['share_clicked', { ...common, method: 'native' }],
    ['share_result', { ...common, method: 'native', result: 'cancel' }],
    ['share_clicked', { ...common, method: 'copy' }],
    ['share_result', { ...common, method: 'copy', result: 'success' }],
    ['celebration_viewed', { ...common, year: 2027, preview: true }],
    ['celebration_viewed', { ...common, year: 2027, preview: false }],
  ]);
});

it('초기화 실패 후 다음 이벤트에서 재시도하고 전송 오류를 화면으로 전파하지 않는다', async () => {
  const { track } = await import('./analytics');
  sdk.init.mockImplementationOnce(() => ({ promise: Promise.reject(new Error('blocked')) }));
  await track('countdown_viewed', { year: 2027 });
  expect(sdk.track).not.toHaveBeenCalled();
  sdk.track.mockImplementationOnce(() => ({ promise: Promise.reject(new Error('offline')) }));
  await track('preview_started', { year: 2027 });
  await track('preview_ended', { reason: 'cancel' });
  expect(sdk.init).toHaveBeenCalledTimes(2);
  expect(sdk.track).toHaveBeenCalledTimes(2);
});
