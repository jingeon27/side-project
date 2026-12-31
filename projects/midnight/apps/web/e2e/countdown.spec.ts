import { expect, test, type Page } from '@playwright/test';
import dayjs from 'dayjs';

test.use({ reducedMotion: 'reduce', timezoneId: 'America/New_York' });

async function openCountdown(page: Page, secondsLeft: number) {
  const time = dayjs('2027-01-01T00:00:00+09:00').subtract(secondsLeft, 'second');
  await page.clock.install({ time: time.subtract(1, 'minute').valueOf() });
  await page.goto('/');
  await page.clock.pauseAt(time.add(250, 'millisecond').valueOf());
}

test('기기 시간대와 무관하게 서울 자정에 축하하고 1분 뒤 다음 해로 넘어간다', async ({ page }) => {
  await openCountdown(page, 11);
  const preview = page.getByRole('button', { name: '10초 미리보기' });
  await expect(page.getByRole('heading', { name: '2027년 새해까지' })).toBeVisible();
  await expect(page.getByRole('timer')).toHaveAccessibleName('0일 0시간 0분 11초');
  await expect(page.getByText(/midnight/i)).toHaveCount(0);
  await expect(page.locator('header img, link[rel~="icon"]')).toHaveCount(0);

  await page.clock.fastForward(1000);
  await expect(page.getByRole('status').filter({ hasText: /^10초$/ })).toBeAttached();
  await expect(preview).toBeHidden();
  await page.clock.fastForward(9000);
  await expect(page.getByRole('status').filter({ hasText: /^1초$/ })).toBeAttached();
  await page.clock.fastForward(1000);
  await expect(page.getByRole('heading', { name: '새해 복 많이 받으세요!' })).toBeVisible();
  await expect(preview).toBeHidden();

  await page.clock.fastForward(60_000);
  await expect(page.getByRole('heading', { name: '2028년 새해까지' })).toBeVisible();
  await expect(page.getByRole('timer')).toHaveAccessibleName('364일 23시간 59분 0초');
  await expect(preview).toBeVisible();
});

test('작은 화면에서 남은 날이 없어지면 시분초만 남고 미리보기가 숫자를 가리지 않는다', async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 568 });
  await openCountdown(page, 86_400);
  const timer = page.getByRole('timer');
  const preview = page.getByRole('button', { name: '10초 미리보기' });
  await expect(timer.getByText('일', { exact: true })).toBeVisible();
  await page.clock.fastForward(1000);
  await expect(timer.getByText('일', { exact: true })).toHaveCount(0);
  await expect(timer).toHaveAccessibleName('0일 23시간 59분 59초');
  await expect(preview).toBeInViewport({ ratio: 1 });
  const bounds = await timer.boundingBox();
  const button = await preview.boundingBox();
  if (!bounds || !button) throw new Error('시계와 미리보기가 모두 보여야 합니다.');
  expect(bounds.x).toBeGreaterThanOrEqual(0);
  expect(bounds.x + bounds.width).toBeLessThanOrEqual(320);
  expect(bounds.y + bounds.height).toBeLessThan(button.y);
});

test('휴대폰에서 폭죽을 터뜨리고 미리보기를 취소하거나 끝까지 보면 실시간으로 돌아간다', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await openCountdown(page, 90);
  const preview = page.getByRole('button', { name: '10초 미리보기' });
  const sky = page.getByRole('button', { name: '폭죽 터뜨리기' });
  const canvas = sky.locator('canvas');
  await expect(canvas).toBeVisible();
  expect(await canvas.evaluate((layer: HTMLCanvasElement) => Boolean(layer.getContext('2d')))).toBe(true);
  const before = await canvas.evaluate((layer: HTMLCanvasElement) => layer.toDataURL());
  await sky.click({ position: { x: 116, y: 162 } });
  const after = await canvas.evaluate((layer: HTMLCanvasElement) => layer.toDataURL());
  expect(after === before).toBe(false);
  await preview.click();
  await page.clock.fastForward(4000);
  await page.getByRole('button', { name: '미리보기 종료' }).click();
  await expect(page.getByRole('timer')).toHaveAccessibleName('0일 0시간 1분 26초');

  await preview.click();
  await page.clock.fastForward(10_000);
  await expect(page.getByRole('heading', { name: '새해 복 많이 받으세요!' })).toBeVisible();
  await page.clock.fastForward(6000);
  await expect(page.getByRole('timer')).toHaveAccessibleName('0일 0시간 1분 10초');
  await expect(preview).toBeVisible();
});

async function expectPaintedSky(page: Page, renderer: 'webgl2' | '2d') {
  const canvas = page.getByRole('button', { name: '폭죽 터뜨리기' }).locator('canvas');
  await expect(canvas).toBeVisible();
  await expect
    .poll(
      () =>
        canvas.evaluate(async (layer: HTMLCanvasElement, api) => {
          // WebGL can discard its drawing buffer as soon as the frame is composited.
          await new Promise(requestAnimationFrame);
          const sample = document.createElement('canvas').getContext('2d');
          if (!sample || !layer.isConnected || !layer.width || !layer.height) return false;
          sample.drawImage(layer, 0, 0, 128, 72);
          const pixels = sample.getImageData(0, 0, 128, 72).data;
          const lit = pixels.some((value, index) => index % 4 !== 3 && value > 20);
          return lit && Boolean(layer.getContext(api));
        }, renderer),
      { intervals: [75], timeout: 10_000 },
    )
    .toBe(true);
  return canvas;
}

test.describe('움직이는 밤하늘', () => {
  test.use({ reducedMotion: 'no-preference' });
  const start = dayjs('2026-12-31T23:59:30+09:00').valueOf();

  async function checkFallback(page: Page) {
    await expectPaintedSky(page, '2d');
    await page.getByRole('button', { name: '폭죽 터뜨리기' }).click({ position: { x: 116, y: 162 } });
    await page.clock.setFixedTime(start + 1000);
    await expect(page.getByRole('timer')).toHaveAccessibleName('0일 0시간 0분 29초');
    await page.getByRole('button', { name: '10초 미리보기' }).click();
    await expect(page.getByRole('button', { name: '미리보기 종료' })).toBeVisible();
  }

  test('WebGL2로 폭죽을 그리다가 컨텍스트가 끊겨도 카운트다운이 계속된다', async ({ page }) => {
    const supported = await page.evaluate(() =>
      Boolean(document.createElement('canvas').getContext('webgl2')),
    );
    test.skip(!supported, '이 브라우저는 WebGL2를 지원하지 않음');
    const errors: string[] = [];
    page.on('pageerror', (error) => errors.push(error.message));
    page.on('console', (message) => {
      if (message.type() === 'error' && /shader|linkProgram/i.test(message.text()))
        errors.push(message.text());
    });
    await page.clock.setFixedTime(start);
    await page.goto('/');
    const canvas = await expectPaintedSky(page, 'webgl2');
    const lost = await canvas.evaluate((layer: HTMLCanvasElement) => {
      const extension = layer.getContext('webgl2')?.getExtension('WEBGL_lose_context');
      if (!extension) return false;
      extension.loseContext();
      return true;
    });
    if (lost) await checkFallback(page);
    expect(errors).toEqual([]);
  });

  test('WebGL2를 사용할 수 없어도 폭죽과 미리보기가 작동한다', async ({ page }) => {
    await page.addInitScript(() => {
      HTMLCanvasElement.prototype.getContext = new Proxy(HTMLCanvasElement.prototype.getContext, {
        apply(target, receiver, args) {
          if (args[0] === 'webgl2') return null;
          return Reflect.apply(target, receiver, args);
        },
      });
    });
    await page.clock.setFixedTime(start);
    await page.goto('/');
    await checkFallback(page);
  });
});

test('기본 공유 기능이 없으면 검색어나 해시 없이 주소만 복사한다', async ({ page }) => {
  await page.addInitScript(() => {
    Object.defineProperty(navigator, 'share', { value: undefined });
    Object.defineProperty(navigator, 'clipboard', {
      value: { writeText: async (text: string) => sessionStorage.setItem('copied', text) },
    });
  });
  await page.goto('/?q=private#ignored');
  await page.getByRole('button', { name: '공유하기' }).click();
  await expect(page.getByText('링크를 복사했어요')).toBeVisible();
  expect(await page.evaluate(() => sessionStorage.getItem('copied'))).toBe(new URL('/', page.url()).href);
});

test('실제 마지막 10초가 시작되면 미리보기보다 우선한다', async ({ page }) => {
  await openCountdown(page, 13);
  await page.getByRole('button', { name: '10초 미리보기' }).click();
  await page.clock.fastForward(3000);
  await expect(page.getByRole('button', { name: '미리보기 종료' })).toBeHidden();
  await expect(page.getByRole('status').filter({ hasText: /^10초$/ })).toBeAttached();
  await page.clock.fastForward(10_000);
  await expect(page.getByRole('heading', { name: '새해 복 많이 받으세요!' })).toBeVisible();
});

test('효과음과 전체 화면은 사용자가 직접 켰다가 끌 수 있다', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: '소리 켜기' }).click();
  await page.getByRole('button', { name: '소리 끄기' }).click();
  await expect(page.getByRole('button', { name: '소리 켜기' })).toBeEnabled();
  await page.getByRole('button', { name: '전체 화면' }).click();
  await expect.poll(() => page.evaluate(() => Boolean(document.fullscreenElement))).toBe(true);
  await page.getByRole('button', { name: '전체 화면 종료' }).click();
  await expect.poll(() => page.evaluate(() => Boolean(document.fullscreenElement))).toBe(false);
});

test('공유 취소는 조용히 닫고 실패한 경우만 안내한 뒤 다시 시도할 수 있다', async ({ page }) => {
  await page.addInitScript(() => {
    const results = ['AbortError', 'NotAllowedError'];
    Object.defineProperty(navigator, 'share', {
      value: async ({ url }: ShareData) => {
        const error = results.shift();
        if (error) throw new DOMException('Cannot share', error);
        sessionStorage.setItem('shared', url ?? '');
      },
    });
  });
  await page.goto('/?q=private#ignored');
  const share = page.getByRole('button', { name: '공유하기' });
  await share.click();
  await expect(page.locator('.notice')).toBeEmpty();
  await share.click();
  await expect(page.locator('.notice')).toContainText('공유할 수 없어요.');
  await share.click();
  await expect(page.locator('.notice')).toBeEmpty();
  await expect
    .poll(() => page.evaluate(() => sessionStorage.getItem('shared')))
    .toBe(new URL('/', page.url()).href);
});
