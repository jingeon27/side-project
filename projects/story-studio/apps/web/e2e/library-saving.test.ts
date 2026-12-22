import { expect, test } from '@playwright/test';

import { sampleProject } from '../src/features/story/model/sample';
import { mockLibrary, openSavedProject } from './library';

test('저장에 실패하면 다시 고치지 않아도 작업실이 돌아온 뒤 저장한다', async ({ page }) => {
  const library = await mockLibrary(page, [sampleProject()]);
  const server = { down: true, attempts: 0 };
  await page.route('**/api/projects/*', (route) => {
    if (route.request().method() !== 'PUT' || !server.down) return route.fallback();
    server.attempts += 1;
    return route.fulfill({ status: 503, json: { error: '저장소가 응답하지 않습니다.' } });
  });
  await page.goto('/studio');
  await openSavedProject(page, /비가 오면, 편지가 도착해/);
  await page.getByLabel('한 줄 소개', { exact: true }).fill('서버가 꺼진 동안 고친 소개');
  const failure = page.getByText('작품을 이 컴퓨터에 저장하지 못했습니다.', { exact: false });
  await expect(failure).toBeVisible();
  await expect.poll(() => server.attempts).toBeGreaterThan(1);
  server.down = false;
  await expect
    .poll(() => library.projects[0]?.logline, { timeout: 15_000 })
    .toBe('서버가 꺼진 동안 고친 소개');
  await expect(failure).toHaveCount(0);
});

test('다른 곳에서 바뀐 작품을 불러왔다는 안내는 다시 고칠 때까지 남긴다', async ({ page }) => {
  const library = await mockLibrary(page, [sampleProject()]);
  await page.goto('/studio');
  await openSavedProject(page, /비가 오면, 편지가 도착해/);
  const stored = library.projects[0];
  if (!stored) throw new Error('No project');
  library.projects[0] = {
    ...stored,
    logline: '다른 창에서 고친 소개',
    updatedAt: '2030-01-01T00:00:00.000Z',
  };
  const logline = page.getByLabel('한 줄 소개', { exact: true });
  await logline.fill('이 창에서 고친 소개');
  const notice = page.getByText('다른 곳에서 바뀐 작품을 다시 불러왔습니다.', { exact: false });
  await expect(notice).toBeVisible();
  await expect(logline).toHaveValue('다른 창에서 고친 소개');
  // The reloaded work is written back to state, which runs one more save with nothing to send.
  await page.waitForTimeout(1_500);
  await expect(notice).toBeVisible();
  await logline.fill('확인하고 다시 고친 소개');
  await expect.poll(() => library.projects[0]?.logline).toBe('확인하고 다시 고친 소개');
  await expect(notice).toHaveCount(0);
});

test('제목을 모두 지우고 새로 쓸 수 있고, 비운 채 나가면 마지막 제목으로 돌아온다', async ({ page }) => {
  const library = await mockLibrary(page, [sampleProject()]);
  await page.goto('/studio');
  await openSavedProject(page, /비가 오면, 편지가 도착해/);
  for (const label of ['작품 제목', '1번째 제목']) {
    const title = page.getByLabel(label, { exact: true });
    await title.click();
    await title.press('ControlOrMeta+A');
    await title.press('Backspace');
    await expect(title).toHaveValue('');
    await title.pressSequentially('새 제목');
    await expect(title).toHaveValue('새 제목');
    await title.fill('');
    await title.blur();
    await expect(title).toHaveValue('새 제목');
  }
  await expect.poll(() => library.projects[0]?.title).toBe('새 제목');
  expect(library.projects[0]?.scenes[0]?.title).toBe('새 제목');
});
