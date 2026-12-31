import { expect, test } from '@playwright/test';

test('a wrong birth date is explained beside its field, which takes focus until it is corrected', async ({
  page,
}) => {
  await page.goto('/reading');
  const date = page.getByLabel('내 생년월일');
  const submit = page.getByRole('button', { name: '내 풀이 보기' });
  for (const [value, message] of [
    ['1992', '생년월일을 숫자 8자리로 적어 주세요.'],
    ['19920231', '양력 생년월일을 확인해 주세요.'],
  ] as const) {
    await date.fill(value);
    await submit.click();
    await expect(page.getByRole('main').getByRole('alert')).toHaveText(message);
    await expect(date).toBeFocused();
    await expect(date).toHaveAttribute('aria-invalid', 'true');
    await expect(date).toHaveAccessibleDescription(new RegExp('^' + message));
  }
  await date.fill('19920417');
  await submit.click();
  await expect(page.getByRole('heading', { name: '내 사주 풀이' })).toBeFocused();
});
