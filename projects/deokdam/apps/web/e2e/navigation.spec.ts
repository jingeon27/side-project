import { createHash } from 'node:crypto';
import { DatabaseSync } from 'node:sqlite';

import { expect, test, type Page } from '@playwright/test';

import { findEpisode } from '../src/shared/episodes';
import { openLocalSession, testAccountFile, testOrigin } from './account-fixture';

const menu = (page: Page) => page.getByRole('navigation', { name: '주 메뉴' });

test('the guest menu works without JavaScript and starts login with the journal as its destination', async ({
  browser,
}) => {
  const client = await browser.newContext({ baseURL: testOrigin, javaScriptEnabled: false });
  try {
    const page = await client.newPage();
    await page.goto('/');
    await expect(menu(page).getByRole('link')).toHaveText(['이야기', '내 사주', '덕담', '로그인']);
    await menu(page).getByRole('link', { name: '로그인' }).click();
    await expect(page).toHaveURL('/login');
    await expect(menu(page).getByRole('link', { name: '로그인' })).toHaveAttribute('aria-current', 'page');
    await expect(page.locator('main input[name="next"]')).toHaveCount(2);
    expect(
      await page
        .locator('main input[name="next"]')
        .evaluateAll((inputs) => inputs.map((input) => input.getAttribute('value'))),
    ).toEqual(['/journal', '/journal']);
  } finally {
    await client.close();
  }
});

test('the session menu refreshes when a second tab signs in and signs out', async ({ page, context }) => {
  await page.goto('/');
  await expect(menu(page).getByRole('link', { name: '로그인' })).toBeVisible();
  const second = await context.newPage();
  await second.goto('/login');
  await openLocalSession(second.request, 'A');
  await second.goto('/journal');
  await expect(menu(second).getByRole('link', { name: '기록', exact: true })).toHaveAttribute(
    'aria-current',
    'page',
  );
  const status = await context.request.get('/api/auth/status');
  expect(status.status()).toBe(200);
  expect(status.headers()['cache-control']).toBe('private, no-store');
  expect(await status.json()).toEqual({ signedIn: true });

  await page.bringToFront();
  // Deliver the browser's visibility notification in Chromium's headless test environment.
  await page.evaluate(() => window.dispatchEvent(new Event('visibilitychange')));
  await expect(menu(page).getByRole('link', { name: '기록', exact: true })).toHaveAttribute(
    'href',
    '/journal',
  );

  await page.route('**/api/auth/status', (route) => route.fulfill({ status: 503 }), { times: 1 });
  const unavailable = page.waitForResponse(
    (response) => response.url().endsWith('/api/auth/status') && response.status() === 503,
  );
  await page.evaluate(() => window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true })));
  await unavailable;
  await page.waitForLoadState('networkidle');
  await expect(menu(page).getByRole('link', { name: '기록', exact: true })).toHaveAttribute(
    'href',
    '/journal',
  );

  await second.bringToFront();
  await second.getByRole('button', { name: '로그아웃' }).click();
  await expect(menu(second).getByRole('link', { name: '로그인' })).toBeVisible();
  await page.bringToFront();
  await page.evaluate(() => window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true })));
  await expect(menu(page).getByRole('link', { name: '로그인' })).toHaveAttribute('href', '/login');
  expect((await context.request.get('/api/journal')).status()).toBe(401);
});

test('an expired server session cannot open the journal from a previously active menu', async ({
  page,
  context,
}) => {
  await openLocalSession(context.request, 'B');
  await page.goto('/');
  const journal = menu(page).getByRole('link', { name: '기록', exact: true });
  await expect(journal).toBeVisible();
  const token = (await context.cookies()).find(({ name }) => name === 'deokdam.session');
  if (!token) throw new Error('Expected a server-issued session');
  const database = new DatabaseSync(testAccountFile);
  try {
    database.exec('PRAGMA busy_timeout = 5000');
    const hash = createHash('sha256').update(token.value).digest('base64url');
    expect(database.prepare('UPDATE sessions SET expires=0 WHERE hash=?').run(hash).changes).toBe(1);
  } finally {
    database.close();
  }
  await journal.click();
  await expect(page).toHaveURL('/login?next=%2Fjournal');
  await expect(menu(page).getByRole('link', { name: '로그인' })).toHaveAttribute('aria-current', 'page');
  expect(await (await context.request.get('/api/auth/status')).json()).toEqual({ signedIn: false });
  expect((await context.request.get('/api/journal')).status()).toBe(401);
});

test('a guest composes and saves a postcard while each template keeps its own draft', async ({
  page,
  context,
}) => {
  const first = findEpisode('baek-beonjjae-jiwonseo');
  const second = findEpisode('jiwotda-sseun-katok');
  if (!first || !second) throw new Error('Expected published templates');

  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  await page.goto('/');
  await menu(page).getByRole('link', { name: '덕담' }).click();
  await expect(page).toHaveURL('/cards');
  await expect(menu(page).getByRole('link', { name: '덕담' })).toHaveAttribute('aria-current', 'page');
  await expect(menu(page).locator('[aria-current]')).toHaveCount(1);
  await expect(page.getByRole('contentinfo')).toHaveCount(0);
  await page.getByText('기존 덕담 문장 고르기', { exact: true }).click();
  await page.getByRole('radio', { name: first.title }).check();
  const save = page.getByRole('button', { name: '덕담 만들기' });
  const savePosition = await save.boundingBox();
  if (!savePosition) throw new Error('The primary action must be visible with the editor');
  const templates = page.getByRole('group', { name: '덕담 문장 고르기' });
  const editor = page.getByLabel('내 말투로 바꿔 보내기');
  await expect(templates.getByText(second.message)).toBeVisible();
  await expect(editor).toHaveValue(first.message);
  await editor.fill('오늘은 이 첫 문장만 같이 보면 어때?');

  const secondOption = templates.getByRole('radio', { name: second.title });
  await expect(secondOption).toHaveAccessibleDescription(second.message);
  await secondOption.check();
  await expect(editor).toHaveValue(second.message);
  await editor.fill('저녁에 만두랑 같이 먹을 국도 골라줘.');
  await templates.getByRole('radio', { name: first.title }).check();
  await expect(editor).toHaveValue('오늘은 이 첫 문장만 같이 보면 어때?');
  await secondOption.check();
  await page.getByRole('button', { name: '문장 복사' }).click();
  expect(await page.evaluate(() => navigator.clipboard.readText())).toBe(
    '저녁에 만두랑 같이 먹을 국도 골라줘.',
  );
  const download = page.waitForEvent('download');
  await page.getByRole('link', { name: '이미지 저장' }).click();
  expect((await download).suggestedFilename()).toBe('덕담집-' + second.title + '.png');
  await page.getByRole('button', { name: '원본 링크 복사' }).click();
  expect(await page.evaluate(() => navigator.clipboard.readText())).toMatch(/\/cards\/jiwotda-sseun-katok$/);
  expect((await save.boundingBox())?.y).toBe(savePosition.y);
  await save.click();
  await expect(page.getByText('덕담을 만들었어요. 로그인하면 기록장에서 다시 볼 수 있어요.')).toBeVisible();

  await page.goto('/cards/' + second.slug);
  await expect(menu(page).getByRole('link', { name: '이야기' })).toHaveAttribute('aria-current', 'location');
  await expect(menu(page).locator('[aria-current]')).toHaveCount(1);
});

test('the home has four touch-sized links on one line and no rule before its introductory phrase', async ({
  page,
}) => {
  await page.setViewportSize({ width: 320, height: 844 });
  await page.route('**/api/auth/status', (route) => route.fulfill({ status: 503 }));
  const unavailable = page.waitForResponse(
    (response) => response.url().endsWith('/api/auth/status') && response.status() === 503,
  );
  await page.goto('/');
  await unavailable;
  for (const label of ['이야기', '내 사주', '덕담', '로그인']) {
    const link = menu(page).getByRole('link', { name: label, exact: true });
    if (label === '이야기') await link.focus();
    await expect(link).toBeFocused();
    const box = await link.boundingBox();
    expect(box?.width).toBeGreaterThanOrEqual(44);
    expect(box?.height).toBeGreaterThanOrEqual(44);
    await page.keyboard.press('Tab');
  }
  const links = await menu(page)
    .getByRole('link')
    .evaluateAll((elements) => elements.map((element) => element.getBoundingClientRect().y));
  expect(new Set(links).size).toBe(1);
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(320);
  const intro = page.getByText('사주와 오늘의 덕', { exact: true });
  expect(await intro.evaluate((element) => getComputedStyle(element, '::before').content)).toBe('none');
});
