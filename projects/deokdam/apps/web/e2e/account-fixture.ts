import { randomUUID } from 'node:crypto';
import { fileURLToPath } from 'node:url';

import { expect, type APIRequestContext, type BrowserContext } from '@playwright/test';

import type { TProvider } from '../src/features/account/navigation';
import { AccountStore } from '../src/features/account/store';

export const testOrigin = 'http://127.0.0.1:3461';
export const testAccountFile = fileURLToPath(new URL('../test-results/accounts.sqlite', import.meta.url));

export async function openLocalSession(request: APIRequestContext, account: 'A' | 'B') {
  const response = await request.post('/api/auth/local-login', {
    form: { account },
    headers: { origin: testOrigin },
    maxRedirects: 0,
  });
  expect(response.status()).toBe(303);
  expect(response.headers().location).toBe(testOrigin + '/journal');
}

export async function signInFixture(
  context: BrowserContext,
  provider: TProvider = 'google',
  subject: string = randomUUID(),
) {
  const store = new AccountStore(testAccountFile);
  try {
    const { session, owner } = store.signIn(provider, subject);
    await context.addCookies([
      { name: 'deokdam.session', value: session, url: testOrigin, httpOnly: true, sameSite: 'Lax' },
    ]);
    return owner;
  } finally {
    store.close();
  }
}
