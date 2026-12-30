import { expect, test } from '@playwright/test';

import { LINK_MS } from '../src/game';

test('실제 경기의 최고점은 다른 브라우저에도 공개되고 게임별로 분리된다', async ({
  page,
  browser,
  hasTouch,
}) => {
  // 로컬 서버와 브라우저가 각자 잰 제한 시간이 모두 지나야 등록할 수 있다.
  test.setTimeout(LINK_MS + 35_000);
  await page.goto('/');
  await page.locator('#start').click();
  await expect(page.locator('main')).toHaveAttribute('data-phase', 'playing');
  await expect(page.locator('#practice')).toBeHidden();

  // 병렬 프로젝트가 같은 순위표를 사용하므로 순위와 참여자 수는 고정하지 않는다.
  const cell = hasTouch ? 0 : 24;
  const score = hasTouch ? 40 : 90;
  await page.locator('#hammer').click();
  await page.locator('#board button[data-index="' + cell + '"]').click();
  await expect(page.locator('#score')).toHaveText(String(score));

  const finish = await page.waitForResponse('**/api/finish', { timeout: LINK_MS + 15_000 });
  expect(finish.ok()).toBe(true);
  const record = await finish.json();
  expect(record).toMatchObject({ name: expect.any(String), score, best: score });
  expect(record.rank).toBeGreaterThan(0);
  await expect(page.locator('#final-score')).toHaveText(score + '점');
  await expect(page.locator('#place')).toContainText(record.name);
  await page.locator('#result-ranking').click();
  const mine = page.locator('#rank-list li.mine');
  await expect(mine.locator('span')).toHaveText(record.name + ' (나)');
  await expect(mine.locator('strong')).toHaveText(String(score));

  const visitor = await browser.newPage();
  try {
    await visitor.goto(page.url());
    await visitor.locator('#ranking').click();
    const row = visitor
      .locator('#rank-list li')
      .filter({ hasText: record.name, has: visitor.getByText(String(score), { exact: true }) });
    await expect(row.locator('strong')).toHaveText(String(score));
    await expect(visitor.locator('#rank-list li.mine')).toHaveCount(0);

    const [other] = await Promise.all([
      visitor.waitForResponse('**/api/ranking?mode=catch'),
      visitor.locator('#rank-catch').click(),
    ]);
    expect(other.ok()).toBe(true);
    const board = await other.json();
    expect(board.me).toBeNull();
    expect(board.entries).not.toContainEqual(expect.objectContaining({ name: record.name, score }));
    await expect(row).toHaveCount(0);
  } finally {
    await visitor.close();
  }
});
