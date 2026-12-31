import dayjs from 'dayjs';

type TShareMethod = 'native' | 'copy';

interface IMidnightEvents {
  countdown_viewed: { year: number };
  sound_toggled: { enabled: boolean };
  fullscreen_toggled: { enabled: boolean };
  share_clicked: { method: TShareMethod };
  share_result: { method: TShareMethod; result: 'success' | 'cancel' | 'failure' };
  firework_launched: { preview: boolean };
  preview_started: { year: number };
  preview_ended: { reason: 'cancel' | 'finished' };
  celebration_viewed: { year: number; preview: boolean };
}

async function initialize(key: string) {
  const { createInstance } = await import('@amplitude/analytics-browser');
  const client = createInstance();
  await client.init(key, {
    autocapture: false,
    customEnrichment: false,
    enableDiagnostics: false,
    remoteConfig: { fetchRemoteConfig: false },
    trackingOptions: { ipAddress: false, language: false, platform: false },
    transport: { type: 'fetch', referrerPolicy: 'no-referrer' },
    identityStorage: 'none',
    // The SDK otherwise accepts device and session IDs from the page URL.
    deviceId: crypto.randomUUID(),
    sessionId: dayjs().valueOf(),
  }).promise;
  return client;
}

const connection: { client?: ReturnType<typeof initialize> } = {};

export async function track<TName extends keyof IMidnightEvents>(
  name: TName,
  properties: IMidnightEvents[TName],
) {
  const key = (import.meta.env.VITE_MIDNIGHT_AMPLITUDE_API_KEY as string | undefined)?.trim();
  if (!key || typeof window === 'undefined') return;

  connection.client ??= initialize(key);
  const pending = connection.client;
  const client = await pending.catch(() => {
    if (connection.client === pending) delete connection.client;
  });
  if (!client) return;

  try {
    await client.track(name, { service: 'midnight', timezone: 'Asia/Seoul', ...properties }).promise;
  } catch {
    // A blocked network request must never interrupt the countdown.
  }
}
