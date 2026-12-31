import type { TDesign } from './card';

const events = {
  enter: 'cards_opened',
  select: 'card_template_selected',
  create: 'message_create_clicked',
  receive: 'new_year_card_received',
  invalid: 'new_year_invalid_link_opened',
  all: 'new_year_action_clicked',
  write: 'new_year_action_clicked',
  choose: 'new_year_action_clicked',
  suggestions: 'new_year_action_clicked',
  apply: 'new_year_action_clicked',
  edit: 'new_year_action_clicked',
  open: 'new_year_action_clicked',
  restart: 'new_year_action_clicked',
  fortune: 'new_year_action_clicked',
  'send-fortune': 'new_year_action_clicked',
} as const satisfies Record<string, string>;

type TAction = keyof typeof events;
type TMethod = 'kakao' | 'download' | 'share' | 'link';
type TEvent = (typeof events)[TAction] | 'postcard_action_clicked' | 'postcard_exported';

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

const apiKey = import.meta.env.VITE_AMPLITUDE_API_KEY?.trim();
const stage = import.meta.env.VITE_AMPLITUDE_STAGE === 'production' ? 'production' : 'preview';
const analytics = apiKey ? initialize(apiKey).catch(() => null) : null;

async function track(event: TEvent, design?: TDesign, detail?: { action: TAction } | { method: TMethod }) {
  if (!analytics) return;
  const sdk = await analytics;
  if (!sdk) return;
  try {
    await sdk.track(event, { surface: 'new-year', stage, ...(design && { design }), ...detail }).promise;
  } catch {
    // A blocked analytics request must not interrupt making or opening a card.
  }
}

export function measure(action: TAction, design?: TDesign): void {
  const event = events[action];
  void track(event, design, event === 'new_year_action_clicked' ? { action } : undefined);
}

export function measureShare(status: 'clicked' | 'exported', method: TMethod, design: TDesign): void {
  void track(status === 'clicked' ? 'postcard_action_clicked' : 'postcard_exported', design, { method });
}
