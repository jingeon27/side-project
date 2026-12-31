import { expect, test, type Page } from '@playwright/test';

import type { TVoiceSample } from '../src/features/voice/model/voice-training';
import { mockLibrary } from './library';

const voice = {
  id: '29edf583-4d34-4b0a-99e4-9f66bf1c6400',
  name: '별을 읽는 목소리',
  createdAt: '2026-11-15T00:00:00.000Z',
};
const sample = {
  id: 'bf7078f1-77b4-47dc-8e34-fbb097616629',
  filename: '첫 녹음.wav',
  transcript: '작은 별이 밤하늘을 밝혔어요',
  duration: 3,
  asset: '/api/assets/46e1c3bb-383b-49fa-82db-2504b8eadff6.wav',
  contentHash: 'a'.repeat(64),
  audioHash: 'b'.repeat(64),
};
const recording = { name: '새 녹음.wav', mimeType: 'audio/wav', buffer: Buffer.from('RIFF') };

async function openVoice(page: Page, samples: TVoiceSample[]) {
  const deleted: string[] = [];
  await mockLibrary(page);
  await page.route('**/api/voices', (route) =>
    route.fulfill({ json: { voices: [voice], trained: [], trainingReady: true } }),
  );
  await page.route(`**/api/voices/${voice.id}`, (route) =>
    route.fulfill({
      json: {
        voice,
        samples: samples.filter((item) => !deleted.includes(item.id)),
        runs: [],
        trainingReady: true,
      },
    }),
  );
  await page.route(`**/api/voices/${voice.id}/samples/*`, (route) => {
    deleted.push(new URL(route.request().url()).pathname.split('/').at(-1) ?? '');
    return route.fulfill({ json: null });
  });
  await page.goto(`/studio/voices/${voice.id}`);
  await expect(page.getByRole('heading', { level: 1 })).toHaveText(voice.name);
  return { deleted };
}

test('저장하지 않은 녹음이 있으면 화면을 떠나기 전에 알린다', async ({ page }) => {
  await openVoice(page, []);
  await page.getByLabel('녹음 선택').setInputFiles([recording]);
  const transcript = page.getByLabel('녹음한 대본', { exact: true });
  await transcript.fill('아직 저장하지 않은 대본');
  const list = page.getByRole('link', { name: '목소리 목록' });
  await list.click();
  await expect(page.getByRole('alert').filter({ hasText: '저장하지 않은 녹음이 있어요' })).toBeVisible();
  await expect(transcript).toHaveValue('아직 저장하지 않은 대본');

  const dialog = page.waitForEvent('dialog');
  await page.evaluate(() => void setTimeout(() => location.reload()));
  const warning = await dialog;
  expect(warning.type()).toBe('beforeunload');
  await warning.dismiss();
  await expect(transcript).toHaveValue('아직 저장하지 않은 대본');

  await list.click();
  await expect(page).toHaveURL(/\/studio\/voices$/);
});

test('저장할 녹음이 없으면 바로 이동한다', async ({ page }) => {
  await openVoice(page, [sample]);
  await page.getByRole('link', { name: '목소리 목록' }).click();
  await expect(page).toHaveURL(/\/studio\/voices$/);
});

test('저장한 녹음은 한 번 더 눌러야 삭제한다', async ({ page }) => {
  const { deleted } = await openVoice(page, [sample]);
  const saved = page.getByRole('article').filter({ hasText: sample.filename });
  await saved.getByRole('button', { name: '삭제', exact: true }).click();
  const confirm = saved.getByRole('button', { name: '한 번 더 눌러 삭제', exact: true });
  await expect(confirm).toBeVisible();
  expect(deleted).toEqual([]);
  await confirm.click();
  await expect(saved).toHaveCount(0);
  expect(deleted).toEqual([sample.id]);
});
