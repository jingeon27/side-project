import { readFile } from 'node:fs/promises';

import { expect, test } from '@playwright/test';

import { openLocalSession } from './account-fixture';

const responseDraft = '도시락을 챙겨 주신 덕분에 바쁜 날에도 든든했어요. 정말 고마워요.';
const edited = '엄마 덕분에 바쁜 날에도 배가 든든했어. 내일은 내가 아침을 챙길게.';
const recipient = '엄마라는 비공개 호칭';
const situation = '아침마다 도시락을 준비해 주신 일을 내 말투로 적고 싶어요.';

test('a guest can generate, edit, export and then find only the edited custom postcard in the journal', async ({
  page,
  context,
}) => {
  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  await page.addInitScript(() => {
    Object.defineProperties(navigator, {
      canShare: { value: () => true },
      share: {
        value: async (data: ShareData) => {
          const file = data.files?.[0];
          if (!file) throw new Error('Expected the PNG to share');
          document.body.dataset.sharedFile = file.name;
          document.body.dataset.sharedBytes = String((await file.arrayBuffer()).byteLength);
        },
      },
    });
  });
  await page.route('**/api/postcard-drafts', (route) => route.fulfill({ json: { message: responseDraft } }));
  await page.goto('/cards');
  const generate = page.getByRole('button', { name: '맞춤 문구 만들기', exact: true });
  await expect(generate).toBeInViewport();
  await generate.click();
  await expect(page.locator('main').getByRole('alert')).toContainText('받을 사람을 적어 주세요.');
  await page.getByLabel('받을 사람').fill(recipient);
  await generate.click();
  await expect(page.locator('main').getByRole('alert')).toContainText('어떤 상황인지 적어 주세요.');
  await page.getByLabel('전하고 싶은 상황').fill(situation);
  const sent = page.waitForRequest((request) => request.url().endsWith('/api/postcard-drafts'));
  await generate.click();
  expect((await sent).postDataJSON()).toEqual({ recipient, situation });

  const editor = page.getByLabel('내 말투로 바꿔 보내기');
  await expect(editor).toHaveValue(responseDraft);
  await expect(editor).toBeFocused();
  expect(
    await page.evaluate(async () =>
      (await indexedDB.databases()).some(({ name }) => name === 'deokdam.unfinished-history'),
    ),
  ).toBe(false);
  await expect(page.getByRole('button', { name: '원본 링크 복사' })).toHaveCount(0);
  await editor.fill(edited);
  const image = page.getByRole('figure', { name: '공유할 엽서 미리보기' }).getByRole('img');
  await expect(image).toHaveAttribute('alt', edited);
  const inline = await image.getAttribute('src');
  const downloaded = page.waitForEvent('download');
  await page.getByRole('link', { name: '이미지 저장' }).click();
  const file = await downloaded;
  expect(file.suggestedFilename()).toBe('덕담집-오늘의 덕담.png');
  const saved = await readFile(await file.path());
  expect(saved).toEqual(Buffer.from(inline?.split(',')[1] ?? '', 'base64'));
  await page.getByRole('button', { name: '엽서 공유' }).click();
  await expect(page.locator('body')).toHaveAttribute('data-shared-file', '덕담집-오늘의 덕담.png');
  await expect(page.locator('body')).toHaveAttribute('data-shared-bytes', String(saved.byteLength));
  await page.getByRole('button', { name: '문장 복사' }).click();
  expect(await page.evaluate(() => navigator.clipboard.readText())).toBe(edited);
  await page.getByRole('button', { name: '덕담 기록에 남기기' }).click();
  await expect(page.getByText('덕담을 만들었어요. 로그인하면 기록장에서 다시 볼 수 있어요.')).toBeVisible();

  await openLocalSession(context.request, 'B');
  await page.goto('/journal');
  const message = page.getByRole('region', { name: '만든 덕담' }).getByText(edited, { exact: true });
  await expect(message).toHaveCount(1);
  await expect(message.locator('..').getByText('맞춤 덕담', { exact: true })).toBeVisible();
  await expect(message.locator('..').getByRole('link')).toHaveCount(0);
  const records = JSON.stringify(await (await context.request.get('/api/journal')).json());
  expect(records).not.toContain(recipient);
  expect(records).not.toContain(situation);
  expect(records).not.toContain(responseDraft);
});

test('a busy request can be retried, and a later answer cannot replace a newer edit or template', async ({
  page,
}) => {
  const pending = Promise.withResolvers<void>();
  await page.route(
    '**/api/postcard-drafts',
    (route) => route.fulfill({ status: 503, json: { error: 'busy' } }),
    { times: 1 },
  );
  await page.goto('/cards');
  await page.getByLabel('받을 사람').fill(recipient);
  await page.getByLabel('전하고 싶은 상황').fill(situation);
  await page.getByRole('button', { name: '맞춤 문구 만들기', exact: true }).click();
  await expect(page.locator('main').getByRole('alert')).toContainText('잠시 뒤 다시 시도해 주세요.');
  await expect(page.getByLabel('전하고 싶은 상황')).toHaveValue(situation);

  await page.route('**/api/postcard-drafts', async (route) => {
    await pending.promise;
    await route.fulfill({ json: { message: responseDraft } });
  });
  await page.getByRole('button', { name: '맞춤 문구 만들기', exact: true }).click();
  await expect(page.getByRole('status')).toContainText('맞춤 문구를 쓰고 있어요.');
  const editor = page.getByLabel('내 말투로 바꿔 보내기');
  try {
    await editor.fill(edited);
    await page.getByText('기존 덕담 문장 고르기', { exact: true }).click();
    await page.getByRole('radio', { name: '엄마가 지운 카톡' }).check();
    await expect(editor).not.toHaveValue(edited);
  } finally {
    pending.resolve();
  }
  await expect(page.getByText('작성하던 문장을 유지했어요.', { exact: false })).toBeVisible();
  await page.getByRole('radio', { name: '맞춤 덕담', exact: true }).check();
  await expect(editor).toHaveValue(edited);
  await expect(editor).not.toHaveValue(responseDraft);
});

test('cancelling a generation leaves the prompt available for a fresh successful request', async ({
  page,
}) => {
  const waiting = Promise.withResolvers<void>();
  await page.route(
    '**/api/postcard-drafts',
    async (route) => {
      await waiting.promise;
      await route.abort().catch(() => undefined);
    },
    { times: 1 },
  );
  await page.goto('/cards');
  await page.getByLabel('받을 사람').fill(recipient);
  await page.getByLabel('전하고 싶은 상황').fill(situation);
  const started = page.waitForRequest((entry) => entry.url().endsWith('/api/postcard-drafts'));
  await page.getByRole('button', { name: '맞춤 문구 만들기', exact: true }).click();
  await started;
  await page.getByRole('button', { name: '생성 취소' }).click();
  waiting.resolve();
  await expect(page.getByRole('button', { name: '생성 취소' })).toHaveCount(0);
  await expect(page.getByLabel('받을 사람')).toHaveValue(recipient);
  await expect(page.locator('main').getByRole('alert')).toHaveCount(0);
  await page.route('**/api/postcard-drafts', (route) => route.fulfill({ json: { message: responseDraft } }));
  await page.getByRole('button', { name: '맞춤 문구 만들기', exact: true }).click();
  await expect(page.getByLabel('내 말투로 바꿔 보내기')).toHaveValue(responseDraft);
});
