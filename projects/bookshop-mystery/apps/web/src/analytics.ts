import {
  CASE_ID,
  type TCaseStep,
  type TEvidence,
  type TLaunchIntent,
  type TPrinter,
  type TRecordDocument,
  type TRenderer,
} from './case-file';
import {
  GREENHOUSE_SHADOW_ID,
  type TLampStand,
  type TShadowClue,
} from './greenhouse-shadow/greenhouse-shadow';
import { LAST_PROJECTION_ID, type TFilmId, type TProjectionClue } from './last-projection/last-projection';
import { MUSIC_ROLL_ID, type TMusicClue, type TRollDirection } from './music-roll/music-roll';
import { RETURNED_KEY_ID, type TReturnedKeyClue, type TReturnedKeyStep } from './returned-key/returned-key';
import { WET_MAP_ID, type TWetMapClue } from './wet-map/wet-map';
import {
  WORKSHOP_SCALE_ID,
  type TScaleClue,
  type TScalePhase,
  type TScaleRecord,
} from './workshop-scale/workshop-scale';

export type TCaseEntryPoint = 'start' | 'primary' | 'previous' | 'timeline' | 'history' | 'resume' | 'replay';
export type TRecordEntryPoint = 'step' | 'document' | 'primary';
export type TPrinterFlipEntryPoint = 'primary' | 'toolbar';

type TSource = 'youtube_shorts' | 'shared' | 'community' | 'direct';
export type TCaseId =
  | typeof CASE_ID
  | typeof RETURNED_KEY_ID
  | typeof WET_MAP_ID
  | typeof MUSIC_ROLL_ID
  | typeof LAST_PROJECTION_ID
  | typeof GREENHOUSE_SHADOW_ID
  | typeof WORKSHOP_SCALE_ID;
type TObservedStep = TCaseStep | TReturnedKeyStep | TObservedClue;
type TObservedClue =
  TEvidence | TReturnedKeyClue | TWetMapClue | TMusicClue | TProjectionClue | TShadowClue | TScaleClue;

interface ICaseEvents {
  case_catalog_viewed: { source: TSource };
  case_catalog_selected: { source: TSource };
  case_catalog_link_clicked: { from_step: 'landing' | TObservedStep };
  case_opened: { source: TSource };
  case_landing_viewed: { source: TSource };
  case_landing_cta_clicked: { intent: TLaunchIntent };
  case_landing_link_clicked: { from_step: TObservedStep };
  case_timeline_clicked: { from_step: TObservedStep; to_step: TObservedStep; suggested_next: boolean };
  case_scene_loaded: { renderer: TRenderer; load_bucket: 'under_8s' | '8s_or_more' };
  case_evidence_opened: { clue_id: TObservedClue; entry_point: TCaseEntryPoint };
  case_printer_selected: { printer_id: TPrinter; entry_point: 'primary' | 'comparison' };
  case_printer_bottom_viewed: {
    printer_id: TPrinter;
    first_view: boolean;
    entry_point: TPrinterFlipEntryPoint;
  };
  case_recording_played: Record<never, never>;
  case_roll_direction_selected: { direction: TRollDirection };
  case_film_selection_changed: { film_id: TFilmId; selected: boolean; selected_count: number };
  case_lamp_position_selected: { stand_id: TLampStand };
  case_scale_record_selected: { record_id: TScaleRecord };
  case_scale_trial_changed: { phase: TScalePhase };
  case_record_viewed: { document_id: TRecordDocument; entry_point: TRecordEntryPoint; first_view: boolean };
  case_notebook_opened: { from_step: TCaseStep; item_count: number };
  case_notebook_item_opened: { item_id: 'receipt' | 'printers' | TRecordDocument };
  case_hint_revealed: { hint_index: number };
  case_replay_started: Record<never, never>;
  case_verdict_opened: { entry_point: TCaseEntryPoint };
  case_clue_found: { clue_id: TObservedClue; first_clue: boolean };
  case_answer_submitted: Record<never, never>;
  case_completed: Record<never, never>;
  case_shared: { method: 'native' | 'copy' };
  case_follow_clicked: Record<never, never>;
  case_interest_saved: { persistence: 'device' };
}

const apiKey = (import.meta.env.VITE_AMPLITUDE_API_KEY as string | undefined)?.trim();

const stage = import.meta.env.VITE_AMPLITUDE_STAGE === 'preview' ? 'preview' : 'production';

async function initialize(key: string) {
  const amplitude = await import('@amplitude/analytics-browser');
  await amplitude.init(key, undefined, {
    autocapture: false,
    remoteConfig: { fetchRemoteConfig: false },
    identityStorage: 'none',
    trackingOptions: {
      ipAddress: false,
      language: false,
      platform: false,
    },
  }).promise;
  return amplitude;
}

const analytics = apiKey ? initialize(apiKey).catch(() => null) : null;

export async function trackEvent<T extends keyof ICaseEvents>(
  event: T,
  data: ICaseEvents[T],
  caseId: TCaseId = CASE_ID,
) {
  if (!analytics) return;
  const amplitude = await analytics;
  if (!amplitude) return;
  try {
    const context = event === 'case_catalog_viewed' ? { stage } : { case_id: caseId, stage };
    await amplitude.track(event, { ...context, ...data }).promise;
  } catch {
    // Optional analytics cannot interrupt investigation.
  }
}
