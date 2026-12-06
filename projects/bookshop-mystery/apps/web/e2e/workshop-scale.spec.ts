import { expect, test } from '@playwright/test';

test('320px 화면에서 저울의 두 위치를 시험하고 사진과 맞는 메모를 고른다', async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 568 });
  const path = '/cases/workshop-scale/?from=youtube-shorts#case';
  await page.goto(path);
  await expect(page).toHaveTitle('문 닫은 공방의 마지막 저울');

  const start = page.getByRole('button', { name: '조사 시작', exact: true });
  await expect(start).toBeInViewport({ ratio: 1 });
  await start.click();
  const timeline = page.getByRole('list', { name: '조사 진행도' });
  const actions = page.locator('.case-action');
  await expect(page.getByRole('heading', { name: '저울 사진 두 장' })).toBeVisible();
  await expect(page.locator('.scale-document img:visible')).toHaveJSProperty('naturalWidth', 960);
  await expect(timeline.getByRole('button', { name: '추리 잠김' })).toBeDisabled();
  await timeline.getByRole('button', { name: '저울', exact: true }).click();

  const figure = page.getByRole('figure', { name: '저울 재현 결과' });
  const shift = page.getByRole('button', { name: '한 칸 뒤' });
  await expect(figure).toContainText('수평');
  await shift.click();
  await expect(shift).toHaveAttribute('aria-pressed', 'true');
  await expect(figure).toContainText('기준추 쪽이 내려감');
  await expect(figure).toContainText('상자 30g, 1칸');
  await expect(figure).toBeInViewport({ ratio: 1 });
  const memo = actions.getByRole('button', { name: '메모 보기' });
  await expect(memo).toBeInViewport({ ratio: 1 });
  await memo.click();
  await page.reload();
  await expect(page.getByRole('heading', { name: '섞인 작업 메모' })).toBeVisible();
  await timeline.getByRole('button', { name: '추리', exact: true }).click();

  const selection = page.getByRole('combobox', { name: '작업 메모' });
  const submit = actions.getByRole('button', { name: '추리 제출' });
  await selection.selectOption('1');
  await submit.click();
  await expect(page.getByRole('status')).toContainText('둘 다 한 칸');
  await timeline.getByRole('button', { name: '사진 확인 완료' }).click();
  await timeline.getByRole('button', { name: '추리', exact: true }).click();
  await expect(selection).toHaveValue('1');
  await selection.selectOption('2');
  await submit.click();
  await expect(page.getByRole('status')).toContainText('처음 위치');
  await selection.selectOption('3');
  await submit.click();
  await expect(page.getByRole('heading', { name: '마지막 시험을 재현했어요' })).toBeVisible();
  await expect(page).toHaveURL((url) => url.pathname + url.search + url.hash === path);
  await actions.getByRole('link', { name: '사건 목록' }).click();
  await page.getByRole('link', { name: '문 닫은 공방의 마지막 저울' }).click();
  await expect(page.getByRole('button', { name: '결말 다시 보기' })).toBeVisible();
});
