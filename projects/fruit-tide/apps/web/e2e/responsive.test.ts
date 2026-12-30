import { expect, test, type Page } from '@playwright/test';

const sizes = [
  [320, 568],
  [390, 844],
  [844, 390],
  [390, 844],
  [768, 1024],
  [1024, 768],
  [1440, 900],
  [2560, 1080],
] as const;

async function checkBackground(page: Page, width: number, height: number) {
  const shore = page.locator('#shore');
  await expect(shore).toHaveCSS('background-size', 'cover');
  const image = await shore.evaluate(async (element) => {
    const url = getComputedStyle(element).backgroundImage.match(/url\(["']?([^"')]+)["']?\)/)?.[1];
    if (!url) throw new Error('배경 원화가 없습니다.');
    const art = new Image();
    art.src = url;
    await art.decode();
    return new URL(art.src).pathname;
  });
  // 태블릿의 원화 전환 기준은 레이아웃에 맡기고, 휴대폰을 돌렸을 때 양 방향을 확인한다.
  if (width === 390 && height === 844) expect(image).toBe('/art/cove.webp');
  if (width === 844 && height === 390) expect(image).toBe('/art/island.webp');
  const box = await shore.boundingBox();
  if (!box) throw new Error('배경이 보이지 않습니다.');
  expect(box.x).toBeLessThanOrEqual(0);
  expect(box.y).toBeLessThanOrEqual(0);
  expect(box.x + box.width).toBeGreaterThanOrEqual(width - 1);
  expect(box.y + box.height).toBeGreaterThanOrEqual(height - 1);
}

async function checkLayout(page: Page, board: string) {
  const boxes = await Promise.all(
    [board, '#modes', '#start', '#ranking'].map(async (selector) => {
      const element = page.locator(selector);
      await expect(element).toBeInViewport({ ratio: 0.99 });
      const box = await element.boundingBox();
      if (!box) throw new Error(selector + ' 요소가 보이지 않습니다.');
      if (selector === board) expect(Math.abs(box.width - box.height)).toBeLessThanOrEqual(1);
      return { selector, ...box };
    }),
  );
  for (const [index, a] of boxes.entries()) {
    for (const b of boxes.slice(index + 1)) {
      const apart =
        a.x + a.width <= b.x || b.x + b.width <= a.x || a.y + a.height <= b.y || b.y + b.height <= a.y;
      expect(apart, a.selector + '와 ' + b.selector + ' 영역이 겹칩니다.').toBe(true);
    }
  }
  await page.locator('#start').click({ trial: true });
  await page.locator('#ranking').click({ trial: true });
}

test('화면 크기와 방향이 바뀌어도 배경은 화면을 채우고 게임 선택과 시작 버튼은 분리된다', async ({
  page,
}) => {
  await page.goto('/');
  await page.evaluate(() => document.fonts.ready);
  for (const [width, height] of sizes) {
    await test.step(width + ' × ' + height, async () => {
      await page.setViewportSize({ width, height });
      await checkBackground(page, width, height);
      for (const mode of ['link', 'catch'] as const) {
        const button = page.locator('#mode-' + mode);
        await button.click();
        await expect(button).toHaveAttribute('aria-pressed', 'true');
        await expect(page.locator('main')).toHaveAttribute('data-phase', 'ready');
        await checkLayout(page, mode === 'link' ? '#board' : '#catch-game');
      }
    });
  }
});
