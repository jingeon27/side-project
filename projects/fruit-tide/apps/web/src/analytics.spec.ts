import { afterEach, describe, expect, it, vi } from 'vitest';

const sdk = vi.hoisted(() => ({
  init: vi.fn(() => ({ promise: Promise.resolve() })),
  track: vi.fn(() => ({ promise: Promise.resolve() })),
}));
vi.mock('@amplitude/analytics-browser', () => sdk);

afterEach(() => {
  vi.unstubAllEnvs();
  vi.resetModules();
  vi.clearAllMocks();
});

describe('게임 측정', () => {
  it('공개 키가 없으면 SDK 초기화와 전송을 생략한다', async () => {
    vi.stubEnv('VITE_AMPLITUDE_API_KEY', '  ');
    const { track } = await import('./analytics');
    await track('game_opened', 'link', { offline: false });
    expect(sdk.init).not.toHaveBeenCalled();
    expect(sdk.track).not.toHaveBeenCalled();
  });

  it('자동 수집을 끄고 도구 선택과 확정된 턴의 속성을 분리한다', async () => {
    vi.stubEnv('VITE_AMPLITUDE_API_KEY', 'local-test-key');
    vi.stubEnv('VITE_AMPLITUDE_STAGE', 'preview');
    const { track } = await import('./analytics');
    await track('booster_clicked', 'link', { booster: 'hammer', selected: true });
    await track('game_turn_completed', 'link', {
      action: 'hammer',
      length: 0,
      cleared: 9,
      combo: 1,
      shuffled: false,
    });
    expect(sdk.init).toHaveBeenCalledWith(
      'local-test-key',
      undefined,
      expect.objectContaining({
        autocapture: false,
        identityStorage: 'none',
        trackingOptions: expect.objectContaining({ ipAddress: false }),
      }),
    );
    const common = { game_id: 'fruit-tide', stage: 'preview', mode: 'link' };
    expect(sdk.track.mock.calls).toEqual([
      ['booster_clicked', { ...common, booster: 'hammer', selected: true }],
      [
        'game_turn_completed',
        { ...common, action: 'hammer', length: 0, cleared: 9, combo: 1, shuffled: false },
      ],
    ]);
  });

  it('바다 캐치의 조작과 서버 응답 이벤트에는 별명과 세션 정보를 넣지 않는다', async () => {
    vi.stubEnv('VITE_AMPLITUDE_API_KEY', 'local-test-key');
    vi.stubEnv('VITE_AMPLITUDE_STAGE', 'production');
    const { track } = await import('./analytics');
    await track('game_control_clicked', 'catch', { control: 'start' });
    await track('game_started', 'catch', { ranked: true });
    await track('game_finished', 'catch', { score: 325, best_combo: 6, ranked: true });
    await track('game_score_failed', 'catch', { retryable: true });
    await track('game_control_clicked', 'catch', { control: 'retry_upload' });
    await track('game_score_saved', 'catch', { rank: 2, is_personal_best: true });
    await track('game_ranking_viewed', 'catch', { entry_count: 20, has_rank: true });
    const common = { game_id: 'fruit-tide', stage: 'production', mode: 'catch' };
    expect(sdk.track.mock.calls).toEqual([
      ['game_control_clicked', { ...common, control: 'start' }],
      ['game_started', { ...common, ranked: true }],
      ['game_finished', { ...common, score: 325, best_combo: 6, ranked: true }],
      ['game_score_failed', { ...common, retryable: true }],
      ['game_control_clicked', { ...common, control: 'retry_upload' }],
      ['game_score_saved', { ...common, rank: 2, is_personal_best: true }],
      ['game_ranking_viewed', { ...common, entry_count: 20, has_rank: true }],
    ]);
  });
});
