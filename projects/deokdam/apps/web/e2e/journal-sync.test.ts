import { randomUUID } from 'node:crypto';

import { expect, test } from '@playwright/test';

import { activitySchema } from '../src/features/journal/activity';
import { signInFixture } from './account-fixture';

test('one entry the server refuses does not keep the other device records from the account', async ({
  page,
  context,
}) => {
  const refused = '거절된 덕담 ' + randomUUID().slice(0, 8);
  const accepted = '이어서 옮길 덕담 ' + randomUUID().slice(0, 8);
  for (const text of [refused, accepted]) {
    await page.goto('/cards/chingu-hapgyeok');
    await page.getByLabel('내 말투로 바꿔 보내기').fill(text);
    await page.getByRole('button', { name: '덕담 만들기' }).click();
    await expect(page.getByText('덕담을 만들었어요. 로그인하면 기록장에서 다시 볼 수 있어요.')).toBeVisible();
  }
  const attempts: string[] = [];
  await page.route('**/api/journal/activity', async (route) => {
    const { page: entry } = activitySchema.parse(route.request().postDataJSON());
    if (entry.kind !== 'message') throw new Error('Expected only the two saved messages');
    attempts.push(entry.text);
    // The first entry in the queue is the one refused, whichever message that is.
    if (entry.text === attempts[0]) {
      await route.fulfill({ status: 400, json: { error: 'invalid_input' } });
      return;
    }
    await route.continue();
  });
  await signInFixture(context);
  await page.goto('/journal');
  const list = page.getByRole('region', { name: '만든 덕담' });
  await expect(list.getByRole('listitem')).toHaveCount(1);
  expect(new Set(attempts)).toEqual(new Set([refused, accepted]));
  const retry = page.getByRole('button', { name: '이 기기의 기록 다시 동기화' });
  await expect(retry).toBeVisible();

  await page.unroute('**/api/journal/activity');
  await retry.click();
  await expect(list.getByRole('listitem')).toHaveCount(2);
  await expect(retry).toHaveCount(0);
});
