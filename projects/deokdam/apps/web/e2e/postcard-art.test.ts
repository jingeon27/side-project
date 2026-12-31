import { expect, test, type Page } from '@playwright/test';

const episode = 'santa-suyeom-jom-naeryeoyo';
const wideArt = '/images/postcards/' + episode + '.webp';

async function expectWidePostcard(page: Page) {
  const save = page.getByRole('link', { name: '이미지 저장' });
  await expect(save).toHaveAttribute('download', '덕담집-산타, 수염 좀 내려요.png');
  const matches = await save.evaluate(async (link, artwork) => {
    const source = new Image();
    const exported = new Image();
    source.src = artwork;
    exported.src = link.getAttribute('href') ?? '';
    await Promise.all([source.decode(), exported.decode()]);
    const canvas = document.createElement('canvas');
    canvas.width = source.naturalWidth;
    canvas.height = source.naturalHeight;
    const context = canvas.getContext('2d');
    if (!context || exported.naturalWidth !== canvas.width || exported.naturalHeight <= canvas.height) {
      return false;
    }
    context.drawImage(source, 0, 0);
    const expected = canvas.toDataURL();
    context.drawImage(exported, 0, 0);
    return canvas.toDataURL() === expected;
  }, wideArt);
  expect(matches).toBe(true);
}

test('the episode and template editor export the entire wide illustration after editing', async ({
  page,
}) => {
  await page.goto('/cards/' + episode);
  await expectWidePostcard(page);
  await page.goto('/cards');
  await page.getByText('기존 덕담 문장 고르기', { exact: true }).click();
  await page.getByRole('radio', { name: '산타, 수염 좀 내려요' }).check();
  const editor = page.getByLabel('내 말투로 바꿔 보내기');
  await expect(editor).toHaveValue('아까 그 문제, 한 번만 더 내 주세요.');
  await editor.fill('우리 눈을 맞추고 얘기하자.');
  await expect(page.getByRole('img', { name: '우리 눈을 맞추고 얘기하자.' })).toBeVisible();
  await expectWidePostcard(page);
});

test.describe('postcard preview before hydration', () => {
  test.use({ javaScriptEnabled: false });

  test('uses the wide illustration when available and keeps older covers', async ({ page }) => {
    for (const [slug, path] of [
      [episode, wideArt],
      ['baek-beonjjae-jiwonseo', '/images/baek-beonjjae-jiwonseo.webp'],
    ] as const) {
      await page.goto('/cards/' + slug);
      const image = page.getByRole('figure', { name: '공유할 엽서 미리보기' }).locator('img');
      await expect(image).toBeVisible();
      expect(decodeURIComponent((await image.getAttribute('src')) ?? '')).toContain(path);
    }
  });
});
