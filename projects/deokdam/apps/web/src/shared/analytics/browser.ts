'use client';

import type { IEventProperties } from './events';

const apiKey = process.env.NEXT_PUBLIC_DEOKDAM_AMPLITUDE_KEY?.trim();
const deviceKey = 'deokdam.analytics-device';

export function analyticsDeviceId() {
  if (typeof window === 'undefined' || !apiKey) return undefined;
  try {
    const existing = localStorage.getItem(deviceKey);
    if (existing) return existing;
    const deviceId = crypto.randomUUID();
    localStorage.setItem(deviceKey, deviceId);
    return deviceId;
  } catch {
    return undefined;
  }
}

// The SDK is larger than the rest of the shared layout, so it loads after the page scripts.
async function connect(key: string) {
  try {
    const { createInstance } = await import('@amplitude/analytics-browser');
    const client = createInstance();
    client.init(key, {
      deviceId: analyticsDeviceId(),
      identityStorage: 'none',
      autocapture: false,
      trackingOptions: { ipAddress: false, language: false },
    });
    return client;
  } catch {
    return null;
  }
}

const connection = typeof window === 'undefined' || !apiKey ? null : connect(apiKey);

async function send<T extends keyof IEventProperties>(name: T, properties: IEventProperties[T]) {
  const client = await connection;
  client?.track(name, properties);
}

export function track<T extends keyof IEventProperties>(name: T, properties: IEventProperties[T]) {
  if (connection) void send(name, properties);
}
