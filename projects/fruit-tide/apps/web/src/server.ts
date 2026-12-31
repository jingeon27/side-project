import { CATCH_MS, replayCatch } from './catch';
import { LINK_MS, replayLink } from './game';

interface IStatement {
  bind(...params: (string | number)[]): IStatement;
  first<T>(): Promise<T | null>;
}

export interface IDatabase {
  prepare(sql: string): IStatement;
  batch(statements: IStatement[]): Promise<{ results: unknown[] }[]>;
}

type TMode = 'link' | 'catch';
interface IRun {
  mode: TMode;
  seed: number;
  score: number | null;
  age: number;
}

interface IBest {
  player: string;
  score: number;
  rank: number;
}

const games = {
  link: { duration: LINK_MS, replay: replayLink },
  catch: { duration: CATCH_MS, replay: replayCatch },
} satisfies Record<TMode, { duration: number; replay: (seed: number, actions: unknown) => number | null }>;

const now = "CAST(unixepoch('subsec') * 1000 AS INTEGER)";
const ttl = 15 * 60_000;
const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;
const names = [
  '느긋한',
  '산뜻한',
  '멋진',
  '통통한',
  '졸린',
  '포근한',
  '씩씩한',
  '반짝이는',
  '달리는',
  '신나는',
  '든든한',
  '재빠른',
];
const fruits = [
  '레몬',
  '딸기',
  '포도',
  '사과',
  '키위',
  '망고',
  '자두',
  '체리',
  '유자',
  '복숭아',
  '한라봉',
  '멜론',
];

function nickname(player: string) {
  const pick = (offset: number) => Number.parseInt(player.slice(offset, offset + 6), 16);
  const number = String(pick(12) % 10000).padStart(4, '0');
  return `${names[pick(0) % names.length]}${fruits[pick(6) % fruits.length]}${number}`;
}

function isMode(value: unknown): value is TMode {
  return value === 'link' || value === 'catch';
}

function json(data: unknown, status = 200, headers: Record<string, string> = {}) {
  return Response.json(data, { status, headers: { 'cache-control': 'private, no-store', ...headers } });
}

function invalid() {
  return json({ error: 'invalid' }, 400);
}

// A browser carries an opaque secret. D1 and public aliases never contain that secret.
async function playerId(secret: string) {
  const digest = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(secret));
  return Array.from(new Uint8Array(digest), (n) => n.toString(16).padStart(2, '0')).join('');
}

function browser(request: Request, url: URL) {
  const local = url.protocol === 'http:' && ['127.0.0.1', 'localhost', '[::1]'].includes(url.hostname);
  const key = local ? 'popo_dev' : '__Host-popo';
  const cookie = request.headers
    .get('cookie')
    ?.split(';')
    .map((s) => s.trim())
    .find((s) => s.startsWith(key + '='));
  const value = cookie?.slice(key.length + 1);
  const secret = value && uuid.test(value) ? value : null;
  return { secret, key, local };
}

// Also cap chunked requests that have no Content-Length.
async function readBytes(
  reader: ReadableStreamDefaultReader<Uint8Array>,
  bytes: Uint8Array,
  offset = 0,
): Promise<Uint8Array | null> {
  const part = await reader.read();
  if (part.done) return bytes.subarray(0, offset);
  if (part.value.byteLength + offset > bytes.length) {
    await reader.cancel();
    return null;
  }
  bytes.set(part.value, offset);
  return readBytes(reader, bytes, offset + part.value.byteLength);
}

async function body(request: Request, limit: number): Promise<Response | Record<string, unknown>> {
  if (request.headers.get('content-type')?.split(';')[0]?.trim().toLowerCase() !== 'application/json') {
    return json({ error: 'content_type' }, 415);
  }
  if (!request.body) return invalid();
  if (Number(request.headers.get('content-length')) > limit) return json({ error: 'too_large' }, 413);
  const reader = request.body.getReader();
  try {
    const bytes = await readBytes(reader, new Uint8Array(limit));
    if (!bytes) return json({ error: 'too_large' }, 413);
    const value: unknown = JSON.parse(new TextDecoder('utf-8', { fatal: true }).decode(bytes));
    if (!value || typeof value !== 'object' || Array.isArray(value)) return invalid();
    return value as Record<string, unknown>;
  } catch (error) {
    if (error instanceof SyntaxError || error instanceof TypeError) return invalid();
    throw error;
  } finally {
    reader.releaseLock();
  }
}

async function start(db: IDatabase, guest: ReturnType<typeof browser>, mode: TMode) {
  const secret = guest.secret ?? crypto.randomUUID();
  const player = await playerId(secret);
  const token = crypto.randomUUID();
  const seed = crypto.getRandomValues(new Uint32Array(1))[0] ?? 0;
  // Cap consecutive restarts without retaining IP addresses. Opportunistic cleanup is bounded.
  const [created] = await db.batch([
    db
      .prepare(
        `INSERT INTO game_runs (token, player, mode, seed, started_at)
      SELECT ?, ?, ?, ?, ${now}
      WHERE (SELECT count(*) FROM game_runs WHERE player = ? AND started_at >= ${now} - 60000) < 12
      RETURNING token`,
      )
      .bind(token, player, mode, seed, player),
    db
      .prepare(
        `DELETE FROM game_runs WHERE token IN
      (SELECT token FROM game_runs WHERE started_at < ${now} - ? ORDER BY started_at LIMIT 24)`,
      )
      .bind(ttl),
  ]);
  if (!created?.results.length) return json({ error: 'busy' }, 429, { 'retry-after': '60' });
  const cookie =
    guest.key +
    '=' +
    secret +
    '; Path=/; Max-Age=31536000; HttpOnly; SameSite=Lax' +
    (guest.local ? '' : '; Secure');
  return json({ token, seed, name: nickname(player) }, 200, { 'set-cookie': cookie });
}

function personalBest(db: IDatabase, mode: TMode, player: string) {
  // Use the same ordering outside the top 20. An equal score never resets a player's tie-break time.
  return db
    .prepare(
      `SELECT b.player, b.score, 1 + (
    SELECT count(*) FROM player_bests AS p
    WHERE p.mode = b.mode AND (p.score > b.score OR
      (p.score = b.score AND (p.achieved_at,p.player) < (b.achieved_at,b.player)))
    ) AS rank
    FROM player_bests AS b WHERE b.mode = ? AND b.player = ?`,
    )
    .bind(mode, player);
}

async function ranking(db: IDatabase, mode: TMode, player: string) {
  const [leaders, personal, count] = await db.batch([
    db
      .prepare(
        `SELECT player, score FROM player_bests WHERE mode = ?
      ORDER BY score DESC, achieved_at, player LIMIT 20`,
      )
      .bind(mode),
    personalBest(db, mode, player),
    db.prepare('SELECT count(*) AS total FROM player_bests WHERE mode = ?').bind(mode),
  ]);
  const me = personal?.results[0] as IBest | undefined;
  const entries = (leaders?.results as Pick<IBest, 'player' | 'score'>[]).map((row, index) => ({
    name: nickname(row.player),
    score: row.score,
    rank: index + 1,
    mine: row.player === player,
  }));
  return json({
    entries,
    me: me ? { rank: me.rank, name: nickname(me.player), score: me.score } : null,
    total: (count?.results[0] as { total: number }).total,
  });
}

function result(player: string, score: number, best: IBest | null) {
  return json({ score, best: best?.score ?? 0, rank: best?.rank ?? 0, name: nickname(player) });
}

async function finish(db: IDatabase, player: string, token: string, actions: unknown[]) {
  const run = await db
    .prepare(
      `SELECT mode, seed, score, ${now} - started_at AS age
    FROM game_runs WHERE token = ? AND player = ?`,
    )
    .bind(token, player)
    .first<IRun>();
  if (!run || run.age > ttl) return json({ error: 'expired' }, 410);
  const best = personalBest(db, run.mode, player);
  if (run.score !== null) return result(player, run.score, await best.first<IBest>());
  const game = games[run.mode];
  if (run.age < game.duration) return json({ error: 'early' }, 409);
  const score = actions.length === 0 ? 0 : game.replay(run.seed, actions);
  if (score === null) return invalid();

  // D1 executes a batch as one transaction. Concurrent submissions can only promote the first accepted score.
  const [, , saved, personal] = await db.batch([
    db
      .prepare(
        `UPDATE game_runs SET score = ?, submitted_at = ${now}
      WHERE token = ? AND player = ? AND score IS NULL AND started_at >= ${now} - ?`,
      )
      .bind(score, token, player, ttl),
    db
      .prepare(
        `INSERT INTO player_bests (player, mode, score, achieved_at)
      SELECT player, mode, score, submitted_at FROM game_runs WHERE token = ? AND player = ? AND score > 0
      ON CONFLICT(player,mode) DO UPDATE SET score = excluded.score, achieved_at = excluded.achieved_at
      WHERE excluded.score > player_bests.score`,
      )
      .bind(token, player),
    db.prepare('SELECT score FROM game_runs WHERE token = ? AND player = ?').bind(token, player),
    best,
  ]);
  const accepted = saved?.results[0] as { score: number | null } | undefined;
  if (!accepted || accepted.score === null) return json({ error: 'expired' }, 410);
  return result(player, accepted.score, (personal?.results[0] as IBest | undefined) ?? null);
}

export async function handleApi(request: Request, db: IDatabase) {
  const url = new URL(request.url);
  const guest = browser(request, url);
  if (url.pathname === '/api/ranking' && request.method === 'GET') {
    const mode = url.searchParams.get('mode');
    if (!isMode(mode)) return invalid();
    return ranking(db, mode, guest.secret ? await playerId(guest.secret) : '');
  }
  if (url.pathname !== '/api/start' && url.pathname !== '/api/finish')
    return json({ error: 'not_found' }, 404);
  if (request.method !== 'POST') return json({ error: 'method' }, 405, { allow: 'POST' });
  if (
    request.headers.get('origin') !== url.origin ||
    request.headers.get('sec-fetch-site') === 'cross-site'
  ) {
    return json({ error: 'origin' }, 403);
  }
  const starting = url.pathname === '/api/start';
  const data = await body(request, starting ? 512 : 96 * 1024);
  if (data instanceof Response) return data;
  if (starting) {
    if (!isMode(data.mode) || Object.keys(data).length !== 1) return invalid();
    return start(db, guest, data.mode);
  }
  if (!guest.secret) return json({ error: 'expired' }, 410);
  if (
    typeof data.token !== 'string' ||
    !uuid.test(data.token) ||
    !Array.isArray(data.actions) ||
    Object.keys(data).length !== 2
  )
    return invalid();
  return finish(db, await playerId(guest.secret), data.token, data.actions);
}
