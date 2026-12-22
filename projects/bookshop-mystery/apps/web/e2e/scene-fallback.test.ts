import { expect, test } from '@playwright/test';

test('배포로 3D 파일이 바뀌어도 불러오기에 머물지 않고 조사 화면을 띄운다', async ({ page }) => {
  await page.route(/\/unity-player/, (route) => route.abort());
  await page.goto('/play/');
  await page
    .getByRole('list', { name: '조사 진행도' })
    .getByRole('button', { name: '프린터', exact: true })
    .click();
  await expect(page.locator('.stage')).toHaveAttribute('data-renderer', /webgl|photo/);
});
