import { expect, test, type Page } from '@playwright/test';

import { CATCH_MS, replayCatch } from '../src/catch';
import { LINK_MS, replayLink, SIZE } from '../src/game';

type TMode = 'link' | 'catch';
const seed = 42;
const name = '산호고양이';
const ranking = '**/api/ranking?*';

async function openIsland(page: Page) {
  // 게임 시간만 앞당긴다. 실제 서버는 더 짧은 시간에 제출한 기록을 받지 않는다.
  await page.clock.install();
  const sessions = new Map<string, TMode>();
  await page.route('**/api/start', async (route) => {
    const { mode } = route.request().postDataJSON();
    if (route.request().method() !== 'POST' || (mode !== 'link' && mode !== 'catch')) {
      return route.fulfill({ status: 400 });
    }
    const token = mode + '-' + sessions.size;
    sessions.set(token, mode);
    await route.fulfill({ json: { token, seed, name } });
  });
  await page.route('**/api/finish', async (route) => {
    const { token, actions } = route.request().postDataJSON();
    const mode = sessions.get(token);
    if (route.request().method() !== 'POST' || !mode) return route.fulfill({ status: 400 });
    const score = mode === 'link' ? replayLink(seed, actions) : replayCatch(seed, actions);
    if (score === null) return route.fulfill({ status: 422 });
    await route.fulfill({ json: { score, best: score, rank: 1, name } });
  });
  await page.route(ranking, async (route) => {
    const mode = new URL(route.request().url()).searchParams.get('mode');
    if (route.request().method() !== 'GET' || (mode !== 'link' && mode !== 'catch')) {
      return route.fulfill({ status: 400 });
    }
    const me = {
      rank: 1,
      score: mode === 'link' ? 135 : 235,
      name: mode === 'link' ? '새콤딸기' : '노랑레몬',
    };
    await route.fulfill({ json: { entries: [{ ...me, mine: true }], me, total: 1 } });
  });
  await page.goto('/');
  await expect(page.locator('#start')).toBeVisible();
}

async function play(page: Page, mode: TMode) {
  await page.locator('#mode-' + mode).click();
  await expect(page.locator('#mode-' + mode)).toHaveAttribute('aria-pressed', 'true');
  if (mode === 'link') await expect(page.locator('#board button[data-index]')).toHaveCount(SIZE ** 2);
  const area = page.locator(mode === 'link' ? '#board' : 'canvas#catch-game');
  await expect(area).toBeInViewport({ ratio: 0.99 });
  const [request] = await Promise.all([page.waitForRequest('**/api/start'), page.locator('#start').click()]);
  expect(request.postDataJSON()).toMatchObject({ mode });
  await expect(page.locator('main')).toHaveAttribute('data-phase', 'playing');
  await expect(page.locator('#seconds')).toHaveText(mode === 'link' ? '60' : '45');
}

async function finish(page: Page, mode: TMode) {
  const [request] = await Promise.all([
    page.waitForRequest('**/api/finish'),
    page.clock.fastForward((mode === 'link' ? LINK_MS : CATCH_MS) + 200),
  ]);
  await expect(page.locator('dialog#result')).toBeVisible();
  expect(request.postDataJSON()).toMatchObject({
    token: expect.stringMatching('^' + mode + '-'),
    actions: expect.any(Array),
  });
  return request.postDataJSON();
}

async function swipe(page: Page, points: { x: number; y: number }[], cancel = false) {
  const [first, ...rest] = points;
  if (!first) throw new Error('드래그 시작 위치가 없습니다.');
  if (!test.info().project.use.hasTouch) {
    await page.mouse.move(first.x, first.y);
    await page.mouse.down();
    for (const point of rest) await page.mouse.move(point.x, point.y, { steps: 3 });
    await page.mouse.up();
    return;
  }
  // Playwright의 touchscreen.tap은 드래그를 지원하지 않아 Chromium의 터치 입력을 사용한다.
  const client = await page.context().newCDPSession(page);
  try {
    await client.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [first] });
    for (const point of rest)
      await client.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [point] });
    await client.send('Input.dispatchTouchEvent', {
      type: cancel ? 'touchCancel' : 'touchEnd',
      touchPoints: [],
    });
  } finally {
    await client.detach();
  }
}

async function drag(page: Page, cells: number[], cancel = false) {
  const board = page.locator('#board');
  await expect(board).not.toHaveAttribute('aria-busy', 'true');
  const bounds = await board.boundingBox();
  if (!bounds) throw new Error('보드가 보이지 않습니다.');
  const points = cells.map((index) => ({
    x: bounds.x + (bounds.width * ((index % SIZE) + 0.5)) / SIZE,
    y: bounds.y + (bounds.height * (Math.floor(index / SIZE) + 0.5)) / SIZE,
  }));
  await swipe(page, points, cancel);
}

test('되짚기와 터치 취소는 기록에서 빼고 시간 종료 후 같은 게임에 다시 도전한다', async ({
  page,
  hasTouch,
  browserName,
}) => {
  if (browserName === 'webkit') test.setTimeout(60_000);
  const analytics: string[] = [];
  page.on('request', (request) => {
    if (new URL(request.url()).hostname.includes('amplitude')) analytics.push(request.url());
  });
  await openIsland(page);
  await play(page, 'link');
  await drag(page, [23, 24, 25, 24]);
  if (hasTouch) await drag(page, [23, 24, 25], true);
  await expect(page.locator('#score')).toHaveText('0');
  await drag(page, [23, 25]);
  await expect(page.locator('#score')).toHaveText('30');
  await expect(page.locator('#board')).not.toHaveAttribute('aria-busy', 'true');
  const payload = await finish(page, 'link');
  await expect(page.locator('#place')).toContainText(name);
  expect(payload.actions).toEqual([{ at: expect.any(Number), path: [23, 24, 25] }]);
  await page.locator('#result-ranking').click();
  await expect(page.locator('#leaders')).toContainText('새콤딸기');
  await page.locator('#close-ranks').click();
  // 재시작 직후의 시간을 읽기 전에 느린 브라우저에서 첫 1초가 지나지 않도록 한다.
  const gameTime = await page.evaluate(() => performance.timeOrigin + performance.now());
  await page.clock.pauseAt(gameTime + 5_000);
  await page.locator('#retry').click();
  await expect(page.locator('main')).toHaveAttribute('data-phase', 'playing');
  await expect(page.locator('#seconds')).toHaveText('60');
  await expect(page.locator('#score')).toHaveText('0');
  await page.clock.fastForward(1_000);
  await expect(page.locator('#seconds')).toHaveText('59');
  expect(analytics).toEqual([]);
});

test('도구는 한 번씩만 쓰며 모서리 망치, 섞기, 무지개 순서로 기록한다', async ({ page }) => {
  await openIsland(page);
  await play(page, 'link');
  await page.locator('#hammer').click();
  await drag(page, [0]);
  await expect(page.locator('#score')).toHaveText('40');
  await expect(page.locator('#board')).not.toHaveAttribute('aria-busy', 'true');
  await expect(page.locator('#hammer')).toBeDisabled();
  await page.locator('#shuffle').click();
  await expect(page.locator('#shuffle')).toBeDisabled();
  await expect(page.locator('#board')).not.toHaveAttribute('aria-busy', 'true');
  await expect(page.locator('#score')).toHaveText('40');
  await page.locator('#rainbow').click();
  await drag(page, [24]);
  await expect(page.locator('#rainbow')).toBeDisabled();
  await expect(page.locator('#board')).not.toHaveAttribute('aria-busy', 'true');
  const { actions } = await finish(page, 'link');
  expect(actions).toMatchObject([
    { booster: 'hammer', index: 0 },
    { booster: 'shuffle' },
    { booster: 'rainbow', index: 24 },
  ]);
  expect(replayLink(seed, actions)).toBeGreaterThan(40);
});

test('키보드로 선택과 취소가 가능하고 일시 정지 중에는 시간이 흐르지 않는다', async ({ page }) => {
  await openIsland(page);
  await page.locator('#sound').click();
  await page.reload();
  await expect(page.locator('#sound')).toHaveAttribute('aria-pressed', 'false');
  await play(page, 'link');
  await page.locator('#board button[data-index="23"]').focus();
  for (const key of ['Space', 'ArrowRight', 'Space', 'ArrowRight', 'Space', 'Backspace', 'Space', 'Enter']) {
    await page.keyboard.press(key);
  }
  await expect(page.locator('#score')).toHaveText('30');
  await expect(page.locator('#board')).not.toHaveAttribute('aria-busy', 'true');
  await page.locator('#pause').click();
  await expect(page.locator('dialog#menu')).toBeVisible();
  const seconds = await page.locator('#seconds').innerText();
  await page.clock.fastForward(6500);
  await expect(page.locator('#seconds')).toHaveText(seconds);
  await page.locator('#resume').click();
  await expect(page.locator('#menu')).toBeHidden();
  await page.clock.fastForward(1500);
  await expect(page.locator('#seconds')).not.toHaveText(seconds);
  await page.locator('#pause').click();
  await page.locator('#quit').click();
  await expect(page.locator('#start')).toBeVisible();
  await page.locator('#mode-catch').click();
  await expect(page.locator('#catch-game')).toBeVisible();
  await expect(page.locator('#board')).toBeHidden();
});

test('바구니를 옮겨 기록을 남기고 45초 종료 뒤 홈으로 돌아온다', async ({ page }) => {
  await openIsland(page);
  await play(page, 'catch');
  const bounds = await page.locator('#catch-game').boundingBox();
  if (!bounds) throw new Error('바구니 게임이 보이지 않습니다.');
  await swipe(
    page,
    [0.27, 0.19].map((x) => ({ x: bounds.x + bounds.width * x, y: bounds.y + bounds.height * 0.8 })),
  );
  await page.clock.runFor(120);
  await page.clock.fastForward(1600);
  await expect(page.locator('#score')).not.toHaveText('0');
  await page.keyboard.down('ArrowRight');
  await page.clock.runFor(200);
  await page.keyboard.up('ArrowRight');
  const { actions } = await finish(page, 'catch');
  expect(actions[0].x).toBeLessThan(310);
  expect(actions.at(-1).x).toBeGreaterThan(390);
  expect(replayCatch(seed, actions)).not.toBeNull();
  await page.locator('#home').click();
  await expect(page.locator('#start')).toBeVisible();
  await page.locator('#mode-link').click();
  await expect(page.locator('#board')).toBeVisible();
  await expect(page.locator('#catch-game')).toBeHidden();
});

test('순위표 조회 실패 후 재시도하고 게임마다 별도 기록을 표시한다', async ({ page }) => {
  await openIsland(page);
  await page.route(ranking, (route) => route.abort(), { times: 1 });
  await page.locator('#ranking').click();
  const leaders = page.locator('dialog#leaders');
  await expect(leaders).toBeVisible();
  await page.locator('#reload-rank').click();
  await expect(leaders.locator('li.mine')).toContainText('새콤딸기');
  await expect(leaders.locator('li.mine')).toContainText('135');
  await page.locator('#rank-catch').click();
  await expect(leaders).toContainText('노랑레몬');
  await expect(leaders).not.toContainText('새콤딸기');
  await page.locator('#rank-link').click();
  await expect(leaders).toContainText('새콤딸기');
  await page.locator('#close-ranks').click();
  await expect(leaders).toBeHidden();
});

test('시작 요청이 실패해도 연습할 수 있고 기록을 서버에 제출하지 않는다', async ({ page }) => {
  await openIsland(page);
  await page.route('**/api/start', (route) => route.abort(), { times: 1 });
  const submissions: string[] = [];
  page.on('request', (request) => {
    if (new URL(request.url()).pathname === '/api/finish') submissions.push(request.url());
  });
  await play(page, 'link');
  await expect(page.locator('#practice')).toBeVisible();
  await drag(page, [23, 24, 25]);
  await expect(page.locator('#score')).toHaveText('30');
  await page.clock.fastForward(LINK_MS + 200);
  await expect(page.locator('#result')).toBeVisible();
  expect(submissions).toEqual([]);
});

test('등록 실패 후 같은 토큰과 동작으로 다시 제출한다', async ({ page }) => {
  await openIsland(page);
  await page.route('**/api/finish', (route) => route.abort(), { times: 1 });
  await play(page, 'link');
  await drag(page, [23, 24, 25]);
  await expect(page.locator('#score')).toHaveText('30');
  const original = await finish(page, 'link');
  const [response] = await Promise.all([
    page.waitForResponse('**/api/finish'),
    page.locator('#upload-retry').click(),
  ]);
  expect(response.ok()).toBe(true);
  expect(response.request().postDataJSON()).toEqual(original);
  await expect(page.locator('#upload-retry')).toBeHidden();
  await expect(page.locator('#place')).toContainText(name);
});

test('화면 회전 뒤에도 퍼즐, 바구니와 조작 버튼이 시야 안에 남는다', async ({ page, browserName }) => {
  if (browserName === 'webkit') test.setTimeout(60_000);
  await openIsland(page);
  for (const mode of ['link', 'catch'] as const) {
    await play(page, mode);
    const area = mode === 'link' ? '#board' : '#catch-game';
    const tools = mode === 'link' ? ['#hammer', '#shuffle', '#rainbow'] : [];
    for (const [width, height] of [
      [320, 568],
      [390, 844],
      [844, 390],
      [1440, 900],
    ] as const) {
      await page.setViewportSize({ width, height });
      for (const selector of [area, '#pause', '#sound', '#seconds', ...tools]) {
        await expect(page.locator(selector)).toBeInViewport({ ratio: 0.99 });
      }
    }
    await page.locator('#pause').click();
    await page.locator('#quit').click();
  }
});
