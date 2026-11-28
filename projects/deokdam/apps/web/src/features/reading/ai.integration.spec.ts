import request from 'supertest';
import { expect, it } from 'vitest';

import { postcardDraftSchema } from '@/features/postcard/contracts';

import { readingSchema, type TReadingInput } from './contracts';
import { readingReferences } from './knowledge/corpus';

const origin = new URL(process.env.DEOKDAM_TEST_ORIGIN ?? 'http://127.0.0.1:3469');
if (origin.protocol !== 'http:' || origin.hostname !== '127.0.0.1') {
  throw new Error('DEOKDAM_TEST_ORIGIN must identify an isolated loopback web server');
}

const cases = [
  { topic: 'job', concern: 'silence', element: 'metal', experience: 'application' },
  { topic: 'job', concern: 'silence', element: 'metal', experience: 'interview' },
  { topic: 'parent', concern: 'first-words', element: 'wood', experience: 'conversation' },
  { topic: 'admission', concern: 'scores', element: 'water' },
] as const satisfies readonly TReadingInput[];

it.each(cases)('uses the running local model to select referenced advice for %j', async (input) => {
  const response = await request(origin.origin).post('/api/readings').send(input).expect(200);
  const reading = readingSchema.parse(response.body);
  expect(reading.mode).toBe('ai');
  expect(reading.sources).toHaveLength(2);
  expect(reading.sources?.[0]?.id).toBe(input.element);

  const selected = readingReferences.find(({ id }) => id === reading.sources?.[1]?.id);
  if (selected?.source !== 'editorial') throw new Error('Expected the model to select an editorial practice');
  expect(selected.scope).toBe(input.concern);
  expect(reading.interpretation).toContain(selected.advice);
  expect(reading.example).toBe(selected.example);
  expect(reading.action).toBe(selected.title);
});

it('writes a private postcard with the running model', async () => {
  const response = await request(origin.origin)
    .post('/api/postcard-drafts')
    .send({
      recipient: '엄마',
      situation: '매일 아침 일찍 일어나 도시락을 챙겨 주셔서 고맙다고 전하고 싶어요.',
    })
    .expect(200)
    .expect('Cache-Control', 'private, no-store');
  const { message } = postcardDraftSchema.parse(response.body);
  expect(message).toMatch(/도시락/);
  expect(message).toMatch(/고맙|고마|감사|덕분|든든/);
  expect(message).toMatch(/(?:요|니다)[.!]$/);
}, 70_000);

it.each([
  {
    input: {
      recipient: '고등학교 때부터 친한 친구',
      situation: '입사지원서를 백 통 넘게 냈는데 아직 면접 연락이 한 번도 안 왔대. 응원해 주고 싶어.',
    },
    scene: /면접 연락/,
    sentiment: /지치|괜찮|응원할|얘기해|나는 네 편/,
    reversal: /면접을 보러|면접을 앞두고|잘 다녀와/,
  },
  {
    input: {
      recipient: '친한 동생',
      situation: '이번 주말에 처음으로 기타 공연 무대에 서게 됐어. 객석에서 응원한다고 전하고 싶어.',
    },
    scene: /기타 공연/,
    sentiment: /객석에서.*(?:응원할|힘을 보탤|박수)/,
    reversal: /공연을 마쳤|다른 공연/,
  },
])(
  'keeps the real situation and sends support for $input.situation',
  async ({ input, scene, sentiment, reversal }) => {
    const response = await request(origin.origin)
      .post('/api/postcard-drafts')
      .send(input)
      .expect(200)
      .expect('Cache-Control', 'private, no-store');
    const { message } = postcardDraftSchema.parse(response.body);
    expect(message).toMatch(scene);
    expect(message).toMatch(sentiment);
    expect(message).not.toMatch(reversal);
  },
  70_000,
);

it.each([
  {
    input: {
      recipient: '친한 친구',
      situation: '이번 달에 여러 회사에 지원했는데 전화가 한 통도 없대. 같이 걷자고 말해 주고 싶어.',
    },
    scene: /여러 회사|전화/,
    message: /같이 걷자/,
  },
  {
    input: {
      recipient: '이웃 언니',
      situation: '처음 만든 도자기 그릇을 작은 전시회에 내게 됐대. 초대해 줘서 고마워.',
    },
    scene: /전시회|도자기 그릇/,
    message: /고마워요|고맙습니다|감사해요|감사합니다/,
  },
])(
  'composes an unfamiliar scene and intention for $input.situation',
  async ({ input, scene, message: sentiment }) => {
    const response = await request(origin.origin)
      .post('/api/postcard-drafts')
      .send(input)
      .expect(200)
      .expect('Cache-Control', 'private, no-store');
    const { message } = postcardDraftSchema.parse(response.body);
    expect(message).toMatch(scene);
    expect(message).toMatch(sentiment);
    expect(input.situation).not.toContain(message);
  },
  70_000,
);
