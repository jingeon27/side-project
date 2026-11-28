import { afterEach, beforeEach, expect, it, vi } from 'vitest';

import { POST } from '@/app/api/postcard-drafts/route';
import { runLocalInference } from '@/shared/local-model';

const prompt = { recipient: '엄마', situation: '출근하는 날마다 도시락을 챙겨 주셔서 고마워요.' };
const message = '매일 챙겨 주시는 도시락 덕분에 점심때마다 마음이 든든해요.';

function completion(message: string, stopType = 'eos') {
  return Response.json({ content: message, stop_type: stopType });
}

function draft(body: unknown) {
  return POST(
    new Request('http://localhost/api/postcard-drafts', {
      method: 'POST',
      headers: { 'content-type': 'application/json' },
      body: JSON.stringify(body),
    }),
  );
}

beforeEach(() => {
  vi.stubEnv('DEOKDAM_AI_CONTAINER', '');
  vi.stubEnv('DEOKDAM_AI_MODEL', 'fixture');
  vi.stubEnv('DEOKDAM_AI_LOCAL_PORT', '3476');
});

afterEach(() => {
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
});

it('sends private prompts only to the configured local model and never reuses a draft', async () => {
  const fetch = vi.fn().mockImplementation(() => completion(message));
  vi.stubGlobal('fetch', fetch);
  for (const input of [prompt, prompt]) {
    const response = await draft(input);
    expect(response.status).toBe(200);
    expect(response.headers.get('cache-control')).toBe('private, no-store');
    expect(await response.json()).toEqual({ message });
  }
  expect(fetch).toHaveBeenCalledTimes(2);
  const [url, init] = fetch.mock.calls[0] ?? [];
  expect(String(url)).toBe('http://127.0.0.1:3476/completion');
  expect(init).toMatchObject({ cache: 'no-store', redirect: 'error' });
  expect(JSON.parse(init.body)).toMatchObject({
    cache_prompt: false,
    n_predict: 64,
    prompt: expect.stringContaining(prompt.situation),
  });
});

it('rejects invalid or oversized input before invoking the shared model', async () => {
  const fetch = vi.fn();
  vi.stubGlobal('fetch', fetch);
  for (const input of [
    { ...prompt, recipient: ' ' },
    { ...prompt, situation: '' },
    { ...prompt, situation: '가'.repeat(181) },
    { ...prompt, extra: '개인 값' },
    { ...prompt, situation: '가'.repeat(4_000) },
  ]) {
    const response = await draft(input);
    expect(response.status).toBe(400);
    expect(await response.json()).toEqual({ error: 'invalid_input' });
  }
  expect(fetch).not.toHaveBeenCalled();
});

it('rejects a truncated completion and makes another request possible', async () => {
  const fetch = vi
    .fn()
    .mockImplementationOnce(() => completion(message, 'limit'))
    .mockImplementationOnce(() => completion(message, 'limit'))
    .mockImplementationOnce(() => completion(message, 'limit'))
    .mockImplementationOnce(() => completion(message));
  vi.stubGlobal('fetch', fetch);
  expect((await draft(prompt)).status).toBe(503);
  expect((await draft(prompt)).status).toBe(200);
});

it('does not return reasoning, unrelated language, copied context or a guaranteed outcome as a message', async () => {
  const fetch = vi.fn();
  vi.stubGlobal('fetch', fetch);
  for (const invalid of [
    '<think>private</think>',
    'Thanks for the 도시락.',
    prompt.situation,
    '도시락 덕분에 반드시 합격할 거야.',
    '아빠, 아침 도시락을 신경 써 주셔서 늘 고마워요.',
    '지난주 일찍 일어나 도시락을 챙겨 주셔서 고마워요.',
  ]) {
    fetch.mockImplementation(() => completion(invalid));
    const response = await draft(prompt);
    expect(response.status).toBe(503);
    expect(await response.json()).toEqual({ error: 'unavailable' });
  }
});

it('lets the local model write a second time when the first answer changes a known event', async () => {
  const fetch = vi
    .fn()
    .mockImplementationOnce(() => completion('오늘 발표를 잘 마쳤으니까 마음이 편하겠어요.'))
    .mockImplementationOnce(() => completion(' 긴장되면 천천히 시작해도 괜찮아요.'));
  vi.stubGlobal('fetch', fetch);

  const response = await draft({
    recipient: '직장 선배',
    situation: '내일 팀 앞에서 처음 발표하시는 선배를 응원하고 싶어요.',
  });
  expect(response.status).toBe(200);
  expect(await response.json()).toEqual({
    message: '내일 첫 발표를 앞두고 긴장되면 천천히 시작해도 괜찮아요.',
  });
  expect(fetch).toHaveBeenCalledTimes(2);
});

it.each([
  {
    prompt: {
      recipient: '오랜 친구',
      situation: '입사지원서를 백 통 넘게 냈는데 아직 면접 연락이 한 번도 안 왔대. 응원해 주고 싶어.',
    },
    premature: '면접을 보실 때 잘 다녀와.',
    continuation: '마음이 지칠 때는 잠깐 쉬어도 괜찮아.',
    expected: '면접 연락을 기다리느라 마음이 지칠 때는 잠깐 쉬어도 괜찮아.',
  },
  {
    prompt: {
      recipient: '친한 동생',
      situation: '이번 주말에 처음으로 기타 공연 무대에 서게 됐어. 객석에서 응원한다고 전하고 싶어.',
    },
    premature: '이번 주말에 다른 공연 무대에 서게 됐어.',
    continuation: '긴장되면 객석에서 응원할게.',
    expected: '이번 주말 첫 기타 공연을 앞두고 긴장되면 객석에서 응원할게.',
  },
  {
    prompt: {
      recipient: '친구',
      situation: '동네 축제에서 처음으로 엽서 부스를 맡게 됐어. 긴장하고 있어서 응원하고 싶어.',
    },
    premature: '처음에 엽서 부스를 맡게 됐어.',
    continuation: '부담되면 나는 네 편이야.',
    expected: '첫 엽서 부스를 앞두고 부담되면 나는 네 편이야.',
  },
])(
  'preserves the context and requires a direct sentiment for $prompt.situation',
  async ({ prompt: situation, premature, continuation, expected }) => {
    const fetch = vi
      .fn()
      .mockImplementationOnce(() => completion(premature))
      .mockImplementationOnce(() => completion(continuation));
    vi.stubGlobal('fetch', fetch);

    const response = await draft(situation);
    expect(response.status).toBe(200);
    expect(await response.json()).toEqual({ message: expected });
    expect(fetch).toHaveBeenCalledTimes(2);
  },
);

it('composes an unfamiliar scene and the stated proposal in the local model', async () => {
  const fetch = vi
    .fn()
    .mockImplementationOnce(() => completion('전화가 한 통도 없대. 같이 걷자고 말해 주고 싶어.'))
    .mockImplementationOnce(() => completion(' 전화 생각이 자꾸 날 때는, 잠깐 같이 걷자.'));
  vi.stubGlobal('fetch', fetch);
  const situation = '이번 달에 여러 회사에 지원했는데 전화가 한 통도 없대. 같이 걷자고 말해 주고 싶어.';

  const response = await draft({ recipient: '친한 친구', situation });
  expect(response.status).toBe(200);
  expect(await response.json()).toEqual({ message: '전화 생각이 자꾸 날 때는, 잠깐 같이 걷자.' });

  const [, init] = fetch.mock.calls[1] ?? [];
  expect(JSON.parse(init.body)).toMatchObject({
    cache_prompt: false,
    grammar: expect.stringContaining('같이 걷자'),
    prompt: expect.stringContaining(situation),
  });
});

it('does not produce a substitute message when a local model has not been configured', async () => {
  vi.stubEnv('DEOKDAM_AI_MODEL', '');
  const fetch = vi.fn();
  vi.stubGlobal('fetch', fetch);

  const response = await draft({
    recipient: '친한 친구',
    situation: '여러 회사에 지원했는데 기운이 없대. 같이 걷자고 말해 주고 싶어.',
  });
  expect(response.status).toBe(503);
  expect(await response.json()).toEqual({ error: 'unavailable' });
  expect(fetch).not.toHaveBeenCalled();
});

it('keeps the meaningful scene when a generic thank-you would be too short', async () => {
  const fetch = vi
    .fn()
    .mockImplementationOnce(() => completion('초대해 줘서 고마워요.'))
    .mockImplementationOnce(() => completion(' 진심으로 고마워요.'))
    .mockImplementationOnce(() => completion(' 작은 전시회에 초대해 줘서 정말 고마워요.'));
  vi.stubGlobal('fetch', fetch);

  const response = await draft({
    recipient: '이웃 언니',
    situation: '처음 만든 도자기 그릇을 작은 전시회에 내게 됐대. 초대해 줘서 고마워.',
  });
  expect(response.status).toBe(200);
  expect(await response.json()).toEqual({ message: '작은 전시회에 초대해 줘서 정말 고마워요.' });
  expect(fetch).toHaveBeenCalledTimes(3);
});

it('shares the busy guard with reading and releases it after aborting a postcard request', async () => {
  const pending = Promise.withResolvers<void>();
  const occupied = runLocalInference(() => pending.promise);
  try {
    const response = await draft(prompt);
    expect(response.status).toBe(503);
    expect(await response.json()).toEqual({ error: 'busy' });
  } finally {
    pending.resolve();
    await occupied;
  }
  const called = Promise.withResolvers<void>();
  vi.stubGlobal(
    'fetch',
    vi
      .fn()
      .mockImplementationOnce((_, { signal }) => {
        called.resolve();
        return new Promise((_, reject) => {
          signal.addEventListener('abort', () => reject(signal.reason), { once: true });
        });
      })
      .mockImplementationOnce(() => completion(message)),
  );
  const controller = new AbortController();
  const first = POST(
    new Request('http://localhost/api/postcard-drafts', {
      method: 'POST',
      headers: { 'content-type': 'application/json' },
      body: JSON.stringify(prompt),
      signal: controller.signal,
    }),
  );
  await called.promise;
  const busy = await draft(prompt);
  expect(await busy.json()).toEqual({ error: 'busy' });
  controller.abort();
  expect((await first).status).toBe(503);
  expect((await draft(prompt)).status).toBe(200);
});
