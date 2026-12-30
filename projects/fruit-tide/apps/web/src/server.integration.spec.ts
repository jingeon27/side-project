import { expect, it, onTestFinished } from 'vitest';

import { CATCH_MS, CatchRound, replayCatch } from './catch';
import { LINK_MS } from './game';
import { localDatabase } from './local-db';
import { handleApi } from './server';

const origin = 'https://island.test';
const small = [{ at: 250, path: [23, 24, 25] }];
const large = [{ at: 250, path: [15, 23, 24, 25, 33, 39] }];

interface IStart {
  token: string;
  seed: number;
  name: string;
  cookie: string;
}

function setup() {
  const db = localDatabase();
  onTestFinished(() => db.close());

  function post(path: string, input: unknown, cookie = '', headers: Record<string, string> = {}) {
    const request = new Request(origin + '/api/' + path, {
      method: 'POST',
      headers: { 'content-type': 'application/json', origin, cookie, ...headers },
      body: JSON.stringify(input),
    });
    return handleApi(request, db);
  }

  async function start(mode = 'link', cookie = ''): Promise<IStart> {
    const response = await post('start', { mode }, cookie);
    expect(response.status).toBe(200);
    const header = response.headers.get('set-cookie');
    expect(header).toContain('HttpOnly');
    expect(header).toContain('Secure');
    expect(header).toContain('SameSite=Lax');
    expect(header).not.toContain('Domain=');
    const data = await response.json();
    expect(data).toEqual({
      name: expect.stringMatching(/^[가-힣]+\d{4}$/),
      token: expect.any(String),
      seed: expect.any(Number),
    });
    return { ...data, cookie: header?.split(';')[0] };
  }
  async function elapsed(run: IStart, ms: number) {
    await db
      .prepare('UPDATE game_runs SET started_at = started_at - ? WHERE token = ? RETURNING token')
      .bind(ms, run.token)
      .first();
  }
  function finish(run: IStart, actions: unknown) {
    return post('finish', { token: run.token, actions }, run.cookie);
  }

  async function ranking(mode = 'link', cookie = '') {
    const response = await handleApi(
      new Request(origin + '/api/ranking?mode=' + mode, { headers: { cookie } }),
      db,
    );
    expect(response.headers.get('cache-control')).toContain('no-store');
    expect(response.status).toBe(200);
    return response.json();
  }

  return { db, post, start, finish, ranking, elapsed };
}

it('공개 순위표에는 별명과 검증된 점수만 노출하고 본인 점수를 구분한다', async () => {
  const api = setup();
  expect(await api.ranking()).toEqual({ entries: [], me: null, total: 0 });
  const run = await api.start();
  expect((await api.finish(run, small)).status).toBe(409);
  await api.elapsed(run, LINK_MS);
  expect(await (await api.finish(run, small)).json()).toEqual({
    name: run.name,
    score: 30,
    best: 30,
    rank: 1,
  });
  const entry = { name: run.name, rank: 1, score: 30 };
  expect(await api.ranking()).toEqual({ entries: [{ ...entry, mine: false }], me: null, total: 1 });
  expect(await api.ranking('link', run.cookie)).toEqual({
    entries: [{ ...entry, mine: true }],
    me: entry,
    total: 1,
  });
});

it('동시에 제출하거나 다른 기록을 덧붙여도 먼저 확정한 점수로 응답한다', async () => {
  const api = setup();
  const run = await api.start();
  await api.elapsed(run, LINK_MS);
  const submissions = await Promise.all([api.finish(run, small), api.finish(run, large)]);
  const first = await submissions[0].json();
  expect([30, 175]).toContain(first.score);
  expect(await submissions[1].json()).toEqual(first);
  expect(await (await api.finish(run, large)).json()).toEqual(first);
  expect(await api.ranking()).toMatchObject({ total: 1, entries: [{ score: first.score }] });
});

it('낮은 재도전은 최고점을 유지하고 높은 재도전은 같은 행을 갱신한다', async () => {
  const api = setup();
  const run = await api.start();
  await api.elapsed(run, LINK_MS);
  await api.finish(run, small);
  const next = await api.start('link', run.cookie);
  expect(next.name).toBe(run.name);
  await api.elapsed(next, LINK_MS);
  expect(await (await api.finish(next, large)).json()).toMatchObject({ score: 175, best: 175 });
  const lower = await api.start('link', run.cookie);
  await api.elapsed(lower, LINK_MS);
  expect(await (await api.finish(lower, small)).json()).toMatchObject({ score: 30, best: 175 });
  expect(await api.ranking()).toMatchObject({ total: 1, entries: [{ score: 175 }] });
});

it('다른 브라우저의 토큰, 점수 주입, 불가능한 수와 만료된 판은 반영하지 않는다', async () => {
  const api = setup();
  const run = await api.start();
  const outsider = await api.start();
  await api.elapsed(run, LINK_MS);
  expect((await api.finish({ ...run, cookie: outsider.cookie }, small)).status).toBe(410);
  expect((await api.finish({ ...run, cookie: '' }, small)).status).toBe(410);
  expect(
    (await api.post('finish', { token: run.token, actions: small, score: 9999 }, run.cookie)).status,
  ).toBe(400);
  expect((await api.finish(run, [{ at: 1, path: [0, 1, 2] }])).status).toBe(400);
  expect((await api.finish(run, [{ at: LINK_MS, path: [23, 24, 25] }])).status).toBe(400);
  await api.elapsed(run, 900_001);
  expect((await api.finish(run, small)).status).toBe(410);
  expect(await api.ranking()).toEqual({ entries: [], me: null, total: 0 });
  await api.start();
  expect(
    await api.db.prepare('SELECT token FROM game_runs WHERE token = ?').bind(run.token).first(),
  ).toBeNull();
});

it('같은 사람이 두 게임을 해도 별도의 순위표에 각 게임의 규칙으로 집계한다', async () => {
  const api = setup();
  const link = await api.start();
  await api.elapsed(link, LINK_MS);
  await api.finish(link, small);
  const game = await api.start('catch', link.cookie);
  expect((await api.finish(game, [])).status).toBe(409);
  await api.elapsed(game, CATCH_MS);
  expect((await api.finish(game, small)).status).toBe(400);
  const actions = new CatchRound(game.seed).drops
    .filter((drop) => drop.kind !== 'urchin')
    .map((drop) => ({ at: drop.at - 250, x: drop.x }));
  const score = replayCatch(game.seed, actions);
  expect(score).toBeGreaterThan(0);
  expect(await (await api.finish(game, actions)).json()).toEqual({
    name: link.name,
    rank: 1,
    score,
    best: score,
  });
  expect(await api.ranking('catch', link.cookie)).toMatchObject({ total: 1, me: { score } });
  expect(await api.ranking('link', link.cookie)).toMatchObject({ total: 1, me: { score: 30 } });
});

it.each([
  ['link', LINK_MS],
  ['catch', CATCH_MS],
] as const)('%s에서 움직이지 않으면 순위에 올리지 않는다', async (mode, duration) => {
  const api = setup();
  const run = await api.start(mode);
  await api.elapsed(run, duration);
  expect(await (await api.finish(run, [])).json()).toMatchObject({ score: 0, best: 0, rank: 0 });
  expect(await api.ranking(mode, run.cookie)).toEqual({ entries: [], me: null, total: 0 });
});

it('동점자는 먼저 달성한 순서로 집계하고 20위 밖 본인 순위도 조회한다', async () => {
  const api = setup();
  const run = await api.start();
  await api.elapsed(run, LINK_MS);
  await api.finish(run, small);
  await api.db.batch(
    Array.from({ length: 21 }, (_, i) =>
      api.db
        .prepare("INSERT INTO player_bests(player,mode,score,achieved_at) VALUES(?, 'link', ?, ?)")
        .bind(i.toString(16).padStart(64, '0'), i === 0 ? 30 : 100 + i, i),
    ),
  );
  const board = await api.ranking('link', run.cookie);
  expect(board.me).toEqual({ rank: 22, name: run.name, score: 30 });
  expect(board.total).toBe(22);
  expect(board.entries).toHaveLength(20);
  expect(board.entries[0]).toMatchObject({ score: 120, rank: 1, mine: false });
  expect(board.entries[19]).toMatchObject({ score: 101, rank: 20, mine: false });
});

it('다른 출처, JSON 외 형식, 허용 크기를 넘은 실제 본문, 잘못된 게임을 거절한다', async () => {
  const api = setup();
  expect((await api.post('start', { mode: 'link' }, '', { origin: 'https://other.test' })).status).toBe(403);
  expect((await api.post('start', { mode: 'link' }, '', { 'sec-fetch-site': 'cross-site' })).status).toBe(
    403,
  );
  expect((await api.post('start', { mode: 'link' }, '', { 'content-type': 'text/plain' })).status).toBe(415);
  expect((await api.post('start', { mode: 'x'.repeat(512) })).status).toBe(413);
  expect((await api.post('finish', { actions: ['x'.repeat(98304)] })).status).toBe(413);
  expect((await api.post('start', { mode: 'other' })).status).toBe(400);
  expect(await api.db.prepare('SELECT count(*) AS total FROM game_runs').first()).toEqual({ total: 0 });
});

it('짧은 재시작은 허용하고 같은 플레이어의 분당 13번째 시작은 제한한다', async () => {
  const api = setup();
  const run = await api.start();
  for (const mode of Array.from({ length: 11 }, () => 'link')) {
    await api.start(mode, run.cookie);
  }
  const limited = await api.post('start', { mode: 'catch' }, run.cookie);
  expect(limited.status).toBe(429);
  await api.elapsed(run, 60_001);
  expect((await api.start('link', run.cookie)).name).toBe(run.name);
});
