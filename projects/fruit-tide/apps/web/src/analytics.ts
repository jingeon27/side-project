import type { TBooster } from './game';
import type { TMode } from './ranking';

interface IGameEvents {
  game_opened: { offline: boolean };
  game_mode_selected: { from_mode: TMode };
  game_control_clicked: {
    control:
      | 'help'
      | 'start'
      | 'pause'
      | 'resume'
      | 'quit'
      | 'retry'
      | 'home'
      | 'ranking'
      | 'retry_upload'
      | 'retry_ranking'
      | 'close_ranking'
      | 'switch_ranking'
      | 'close_help';
  };
  game_started: { ranked: boolean };
  game_sound_changed: { enabled: boolean };
  booster_clicked: { booster: TBooster; selected: boolean };
  game_turn_completed: {
    action: TBooster | 'link';
    length: number;
    cleared: number;
    combo: number;
    shuffled: boolean;
  };
  game_finished: { score: number; best_combo: number; ranked: boolean };
  game_score_saved: { rank: number; is_personal_best: boolean };
  game_score_failed: { retryable: boolean };
  game_ranking_viewed: { entry_count: number; has_rank: boolean };
}
async function initialize(key: string) {
  const sdk = await import('@amplitude/analytics-browser');
  await sdk.init(key, undefined, {
    autocapture: false,
    remoteConfig: { fetchRemoteConfig: false },
    identityStorage: 'none',
    trackingOptions: { ipAddress: false, language: false, platform: false },
  }).promise;
  return sdk;
}

const apiKey = import.meta.env.VITE_AMPLITUDE_API_KEY;
const stage = import.meta.env.VITE_AMPLITUDE_STAGE === 'production' ? 'production' : 'preview';
const analytics = apiKey && apiKey.trim() ? initialize(apiKey.trim()).catch(() => null) : null;

export async function track<T extends keyof IGameEvents>(event: T, mode: TMode, data: IGameEvents[T]) {
  if (!analytics) return;
  const sdk = await analytics;
  if (!sdk) return;
  try {
    await sdk.track(event, { game_id: 'fruit-tide', stage, mode, ...data }).promise;
  } catch {
    // Optional telemetry must never block play or saving a move.
  }
}
