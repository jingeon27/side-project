import { readFile } from 'node:fs/promises';

import { expect, test, type Page } from '@playwright/test';

const message = '새해엔 둘이서 꼭 바다 보러 가자!\n약속이야 🌊';
const greeting = (page: Page) => page.getByRole('textbox', { name: '덕담', exact: true });

async function checkWidth(page: Page) {
  await page.evaluate(() => document.fonts.ready);
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth),
  ).toBeLessThanOrEqual(0);
}

test('a guest can export a PNG and deliver an envelope without sending data to a server', async ({
  context,
  page,
  baseURL,
}) => {
  const unexpected: string[] = [];
  await context.route(/^https?:\/\//, async (route) => {
    const request = route.request();
    const url = new URL(request.url());
    if (url.origin !== baseURL || request.method() !== 'GET' || url.search || url.hash) {
      unexpected.push(request.url());
      await route.abort();
      return;
    }
    await route.continue();
  });
  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  await page.goto('/');
  await expect(page.getByRole('button', { name: '이 카드로 덕담 쓰기' })).toBeInViewport();
  await checkWidth(page);
  await page.getByRole('button', { name: '다음 카드' }).click();
  await expect(page.getByRole('button', { name: /꽃길만 걸으세요 카드에 쓰기/ })).toBeVisible();
  await page.getByRole('button', { name: '이 카드로 덕담 쓰기' }).click();
  await page.getByLabel('받는 사람').fill('은하');
  await greeting(page).fill(message);
  await page.getByLabel('보내는 사람').fill('해솔');
  await checkWidth(page);
  await page.getByRole('button', { name: '카드 완성하기' }).click();
  await expect(page.getByRole('article')).toContainText(message);
  await checkWidth(page);

  const pending = page.waitForEvent('download');
  await page.getByRole('button', { name: '이미지 저장' }).click();
  const download = await pending;
  expect(download.suggestedFilename()).toMatch(/\.png$/);
  const bytes = await readFile(await download.path());
  expect(bytes.subarray(0, 8).toString('hex')).toBe('89504e470d0a1a0a');
  expect(bytes.readUInt32BE(16)).toBe(1080);
  expect(bytes.readUInt32BE(20)).toBeGreaterThan(1350);

  await page.getByRole('button', { name: '링크 복사하기' }).click();
  await expect(page.getByText(/카드 링크를 복사했어요/)).toBeVisible();
  const link = await page.evaluate(() => navigator.clipboard.readText());
  expect(link.startsWith(baseURL + '/c/blossom/#card=')).toBe(true);
  const recipient = await context.newPage();
  await recipient.goto(link);
  await expect(recipient.locator('meta[property="og:image"]')).toHaveAttribute(
    'content',
    /blossom-preview\.jpg$/,
  );
  await expect(recipient.getByRole('heading', { name: /은하에게/ })).toBeVisible();
  await expect(recipient.getByRole('article')).toHaveCount(0);
  await checkWidth(recipient);
  await recipient.getByRole('button', { name: '카드 열어보기' }).click();
  const letter = recipient.getByRole('article');
  await expect(letter.getByRole('img', { name: '꽃길만 걸으세요' })).toBeVisible();
  await expect(letter).toContainText('은하');
  await expect(letter).toContainText(message);
  await expect(letter).toContainText('해솔');
  await checkWidth(recipient);
  await recipient.getByRole('button', { name: '새해 복 뽑기' }).click();
  await expect(recipient.getByRole('dialog')).toContainText('카드를 보낸 사람과 함께');
  await checkWidth(recipient);
  await recipient.getByRole('button', { name: '닫기' }).click();
  await recipient.getByRole('button', { name: '나도 카드 보내기' }).click();
  await expect(recipient.getByRole('region', { name: '카드 고르기' })).toBeVisible();
  expect(new URL(recipient.url()).hash).toBe('');
  expect(unexpected).toEqual([]);
});

test('validation, changing the cover and returning to the editor preserve the draft', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: '이 카드로 덕담 쓰기' }).click();
  const create = page.getByRole('button', { name: '카드 완성하기' });
  await create.click();
  await expect(page.getByRole('alert')).toContainText('덕담을 적어 주세요');
  await greeting(page).fill(Array(9).fill('하나').join('\n'));
  await create.click();
  await expect(page.getByRole('alert')).toContainText('8줄');
  await page.getByRole('button', { name: '추천 덕담' }).click();
  const suggestion = page.getByRole('button', { name: /^친구/ });
  const suggestedMessage = (await suggestion.textContent())?.replace(/^친구/, '').trim();
  await suggestion.click();
  await expect(greeting(page)).toHaveValue(suggestedMessage ?? '');
  await expect(page.getByRole('alert')).toHaveCount(0);

  await greeting(page).fill(message);
  await page.getByLabel('받는 사람').fill('다솜');
  await page.getByRole('button', { name: '카드 바꾸기' }).click();
  await page.getByRole('button', { name: '카드 모아보기' }).click();
  await page.getByRole('dialog').getByRole('button', { name: '힘차게 날아오르길' }).click();
  await page.getByRole('button', { name: '이 카드로 덕담 쓰기' }).click();
  await expect(page.getByLabel('받는 사람')).toHaveValue('다솜');
  await expect(greeting(page)).toHaveValue(message);
  await page.setViewportSize({ width: 360, height: 440 });
  await greeting(page).focus();
  await expect(create).toBeInViewport({ ratio: 1 });
  await checkWidth(page);
  await create.click();
  await expect(page.getByRole('article').getByRole('img')).toHaveAccessibleName('힘차게 날아오르길');
  await page.getByRole('button', { name: '수정하기' }).click();
  await expect(greeting(page)).toHaveValue(message);
});

test('the chosen fortune survives blocked sharing and offers a manual link', async ({ page }) => {
  await page.addInitScript(() => {
    Object.defineProperties(navigator, {
      share: {
        value: async (data: ShareData) => {
          document.body.dataset.shared = data.url;
          throw new DOMException('Blocked', 'NotAllowedError');
        },
      },
      clipboard: {
        value: {
          writeText: async () => {
            throw new DOMException('Blocked', 'NotAllowedError');
          },
        },
      },
    });
  });
  await page.goto('/');
  await page.getByRole('button', { name: '새해 복 뽑기' }).click();
  const dialog = page.getByRole('dialog');
  const wish = await dialog.getByRole('paragraph').innerText();
  await dialog.getByRole('button', { name: '이 복을 카드로 보내기' }).click();
  await expect(greeting(page)).toHaveValue(wish);
  await page.getByRole('button', { name: '카드 완성하기' }).click();
  await page.getByRole('button', { name: '카드 공유하기' }).click();
  await expect(page.getByText(/공유 창을 열 수 없어요/)).toBeVisible();
  await page.getByRole('button', { name: '링크 복사하기' }).click();
  const input = page.getByRole('textbox', { name: /직접 복사/ });
  await expect(input).toHaveValue(/\/#card=/);
  await expect(page.locator('body')).toHaveAttribute('data-shared', await input.inputValue());
  await expect(page.getByRole('article')).toContainText(wish);
  await checkWidth(page);
});

test('a broken link can be dismissed to start a fresh card', async ({ page }) => {
  await page.goto('/#card=invalid');
  await expect(page.getByRole('heading', { name: '카드를 열 수 없어요' })).toBeVisible();
  await page.getByRole('button', { name: '새 카드 만들기' }).click();
  await page.getByRole('button', { name: '이 카드로 덕담 쓰기' }).click();
  await expect(greeting(page)).toHaveValue('');
});

test('reopening the preview without a draft returns to the editor until the card is finished', async ({
  page,
}) => {
  await page.goto('/?step=preview&design=crane');
  const create = page.getByRole('button', { name: '카드 완성하기' });
  await create.click();
  await expect(page.getByRole('alert')).toContainText('덕담을 적어 주세요');
  await greeting(page).pressSequentially('새해');
  await expect(page.getByRole('alert')).toHaveCount(0);
  await expect(greeting(page)).toHaveValue('새해');
  await create.click();
  await expect(page.getByRole('article')).toContainText('새해');
});
