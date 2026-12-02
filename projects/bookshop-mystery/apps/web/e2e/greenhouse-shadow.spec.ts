import { expect, test } from '@playwright/test';

test('320px 화면에서 두 그림자를 비교하고 점검등의 위치를 찾아낸다', async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 568 });
  const path = '/cases/greenhouse-shadow/?from=youtube-shorts#case';
  await page.goto(path);
  await expect(page).toHaveTitle('불 꺼진 온실의 두 그림자');

  const start = page.getByRole('button', { name: '조사 시작', exact: true });
  await expect(start).toBeInViewport({ ratio: 1 });
  await start.click();
  const timeline = page.getByRole('list', { name: '조사 진행도' });
  const actions = page.locator('.case-action');
  await expect(page.getByRole('heading', { name: '밤 11시 48분 사진' })).toBeVisible();
  await expect(page.locator('.shadow-figure img:visible')).toHaveJSProperty('naturalWidth', 960);
  await expect(timeline.getByRole('button', { name: '추리 잠김' })).toBeDisabled();
  await timeline.getByRole('button', { name: '그림자', exact: true }).click();

  const result = page.getByRole('figure', { name: '그림자 비교 결과' });
  await expect(result).toContainText('A봉 오른쪽');
  await expect(result).toContainText('B봉 배수선에 닿음');
  const nearDoor = page.getByRole('button', { name: '4번 출입구 오른편' });
  await nearDoor.click();
  await expect(nearDoor).toHaveAttribute('aria-pressed', 'true');
  await expect(result).toContainText('A봉 왼쪽');
  await expect(result).toContainText('B봉 배수선 앞에서 끝남');
  await expect(result.locator('img')).toHaveJSProperty('naturalWidth', 960);
  await expect(result).toBeInViewport({ ratio: 1 });
  const plan = actions.getByRole('button', { name: '배치도 보기' });
  await expect(plan).toBeInViewport({ ratio: 1 });
  await plan.click();
  await page.reload();
  await expect(page.getByRole('heading', { name: '점검등을 걸 수 있는 네 자리' })).toBeVisible();
  await timeline.getByRole('button', { name: '추리', exact: true }).click();

  const stand = page.getByRole('combobox', { name: '받침대' });
  const submit = actions.getByRole('button', { name: '추리 제출' });
  await stand.selectOption('4');
  await submit.click();
  await expect(page.getByRole('status')).toContainText('B봉 끝');
  await timeline.getByRole('button', { name: '사진 확인 완료' }).click();
  await timeline.getByRole('button', { name: '추리', exact: true }).click();
  await expect(stand).toHaveValue('4');
  await stand.selectOption('2');
  await submit.click();
  await expect(page.getByRole('heading', { name: '두 그림자의 자리를 찾았어요' })).toBeVisible();
  await expect(page).toHaveURL((url) => url.pathname + url.search + url.hash === path);
  await actions.getByRole('link', { name: '사건 목록' }).click();
  await page.getByRole('link', { name: '불 꺼진 온실의 두 그림자' }).click();
  await expect(page.getByRole('button', { name: '결말 다시 보기' })).toBeVisible();
});
