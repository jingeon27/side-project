export const SIZE = 7;
export const LINK_MS = 60_000;
const MIN_INTERVAL_MS = 160;
const COMBO_MS = 3_000;
const FRUITS = 5;
const cells = Array.from({ length: SIZE ** 2 }, (_, index) => index);
const columns = cells.slice(0, SIZE).map((column) => cells.filter((index) => index % SIZE === column));
const nearby = cells.map((index) =>
  cells.filter(
    (other) =>
      other !== index &&
      Math.abs((other % SIZE) - (index % SIZE)) <= 1 &&
      Math.abs(Math.floor(other / SIZE) - Math.floor(index / SIZE)) <= 1,
  ),
);

export type TBooster = 'hammer' | 'shuffle' | 'rainbow';

export type TLinkAction = { at: number; path: number[] } | { at: number; booster: TBooster; index?: number };

export interface IGame {
  seed: number;
  board: number[];
  score: number;
  boosters: Record<TBooster, number>;
  combo: number;
  bestCombo: number;
  lastAt: number;
}

export interface ITurn {
  game: IGame;
  cleared: number[];
  // 각 칸이 낙하하기 전의 위치. 음수는 보드 위에서 새로 내려온 과일이다.
  sources: number[];
  shuffled: boolean;
}

// 첫 판은 중앙에 딸기 여섯 개를 이어 폭발을 경험할 수 있게 배치한다.
const opening = ['3214031', '1432124', '2041313', '4100024', '2314102', '3242013', '1422320']
  .join('')
  .split('')
  .map(Number);

// 시드와 칸 번호로 과일을 만들어 브라우저와 서버에서 같은 낙하 순서를 재현한다.
function mix(seed: number) {
  const a = Math.imul(seed ^ (seed >>> 16), 0x7feb352d);
  const b = Math.imul(a ^ (a >>> 15), 0x846ca68b);
  return (b ^ (b >>> 16)) >>> 0;
}

function hasMove(board: number[]) {
  // 세 칸을 잇는 경로가 있으면 가운데 칸은 같은 과일 두 개 이상과 맞닿는다.
  return nearby.some(
    (neighbors, index) => neighbors.filter((neighbor) => board[index] === board[neighbor]).length >= 2,
  );
}

function shuffle(board: number[], seed: number) {
  const order = [...cells].sort((a, b) => mix(seed + a) - mix(seed + b));
  const shuffled = order.map((index) => board[index] ?? 0);
  if (hasMove(shuffled)) return order;
  // 한 종류가 반드시 세 개 이상 있으므로 난수 재시도 없이 막힘을 해소할 수 있다.
  const triple =
    Array.from({ length: FRUITS }, (_, fruit) =>
      order.filter((index) => board[index] === fruit).slice(0, 3),
    ).find((indices) => indices.length === 3) ?? [];
  return [...triple, ...order.filter((index) => !triple.includes(index))];
}

export function createGame(seed: number): IGame {
  return {
    seed: mix(seed + cells.length),
    board: [...opening],
    score: 0,
    boosters: { hammer: 1, shuffle: 1, rainbow: 1 },
    combo: 0,
    bestCombo: 0,
    lastAt: -1,
  };
}

function isCell(index: number) {
  return Number.isInteger(index) && index >= 0 && index < cells.length;
}

export function extendPath(board: number[], path: number[], index: number): number[] {
  if (!isCell(index)) return path;
  const last = path.at(-1);
  if (last === undefined) return [index];
  if (path.at(-2) === index) return path.slice(0, -1);
  if (board[last] !== board[index] || !nearby[last]?.includes(index) || path.includes(index)) return path;
  return [...path, index];
}

function chainFrom(board: number[], path: number[]): number[] {
  const last = path.at(-1);
  if (last === undefined || path.length >= 8) return path;
  const candidates = [path];
  for (const next of nearby[last] ?? []) {
    if (board[last] !== board[next] || path.includes(next)) continue;
    const chain = chainFrom(board, [...path, next]);
    if (chain.length >= 8) return chain;
    candidates.push(chain);
  }
  return candidates.reduce((best, chain) => (chain.length > best.length ? chain : best));
}

export function findHint(board: number[]): number[] {
  return cells
    .map((index) => chainFrom(board, [index]))
    .filter((chain) => chain.length >= 3)
    .reduce<number[]>((best, chain) => (chain.length > best.length ? chain : best), []);
}

function dropSources(cleared: Set<number>) {
  const sources = [...cells];
  for (const column of columns) {
    const kept = column.filter((index) => !cleared.has(index));
    const missing = SIZE - kept.length;
    column.forEach((index, row) => {
      sources[index] = kept[row - missing] ?? index - missing * SIZE;
    });
  }
  return sources;
}

function canPlay(game: IGame, at: number) {
  return (
    Number.isInteger(at) &&
    at >= 0 &&
    at < LINK_MS &&
    (game.lastAt < 0 || at - game.lastAt >= MIN_INTERVAL_MS)
  );
}

function advance(game: IGame, cleared: number[], action: number | TBooster, at: number): ITurn {
  const sources = dropSources(new Set(cleared));
  const board = sources.map((source, index) => game.board[source] ?? mix(game.seed + index) % FRUITS);
  const boosters = typeof action === 'number' ? game.boosters : { ...game.boosters, [action]: 0 };
  const longChain = typeof action === 'number' ? 5 * (action - 3) ** 2 : 0;
  const previousCombo = at - game.lastAt <= COMBO_MS ? game.combo : 0;
  const combo = cleared.length > 0 ? previousCombo + 1 : 0;
  const comboBonus = Math.min(4, Math.max(0, combo - 1)) * 10;
  const score = game.score + 10 * cleared.length + longChain + comboBonus;
  const seed = mix(game.seed + cells.length);
  const updated = {
    seed,
    board,
    boosters,
    score,
    combo,
    bestCombo: Math.max(game.bestCombo, combo),
    lastAt: at,
  };
  if (action !== 'shuffle' && hasMove(board)) {
    return { game: updated, cleared, sources, shuffled: false };
  }
  const order = shuffle(board, seed);
  return {
    game: { ...updated, board: order.map((index) => board[index] ?? 0) },
    cleared,
    sources: order.map((index) => sources[index] ?? -1),
    shuffled: true,
  };
}

function burst(index: number) {
  return [index, ...(nearby[index] ?? [])];
}

export function playPath(game: IGame, path: number[], at: number): ITurn | null {
  if (!canPlay(game, at) || !Array.isArray(path) || path.length < 3 || path.length > cells.length)
    return null;
  const last = path.at(-1);
  if (last === undefined || !isCell(last)) return null;
  if (
    new Set(path).size !== path.length ||
    !path.every(
      (index, step) =>
        isCell(index) &&
        game.board[index] === game.board[last] &&
        (step === 0 || nearby[index]?.includes(path[step - 1] ?? -1)),
    )
  )
    return null;
  const cleared = path.length >= 6 ? [...new Set([...path, ...burst(last)])] : [...path];
  return advance(game, cleared, path.length, at);
}

export function targets(board: number[], booster: TBooster, index: number) {
  if (!isCell(index) || booster === 'shuffle') return [];
  return booster === 'hammer' ? burst(index) : cells.filter((cell) => board[cell] === board[index]);
}

export function useBooster(
  game: IGame,
  booster: TBooster,
  index: number | undefined,
  at: number,
): ITurn | null {
  if (!canPlay(game, at) || game.boosters[booster] !== 1) return null;
  if (booster === 'shuffle') return index === undefined ? advance(game, [], booster, at) : null;
  if (index === undefined || !isCell(index)) return null;
  return advance(game, targets(game.board, booster, index), booster, at);
}

function replayTurn(game: IGame, action: unknown): ITurn | null {
  if (
    !action ||
    typeof action !== 'object' ||
    Array.isArray(action) ||
    !('at' in action) ||
    typeof action.at !== 'number'
  )
    return null;
  const keys = Object.keys(action);
  if ('path' in action) {
    if (!Array.isArray(action.path) || keys.length !== 2) return null;
    return playPath(game, action.path, action.at);
  }
  if (!('booster' in action) || !keys.every((key) => key === 'at' || key === 'booster' || key === 'index'))
    return null;
  if (action.booster !== 'hammer' && action.booster !== 'shuffle' && action.booster !== 'rainbow')
    return null;
  const index = 'index' in action ? action.index : undefined;
  if (index !== undefined && typeof index !== 'number') return null;
  return useBooster(game, action.booster, index, action.at);
}

export function replayLink(seed: number, actions: unknown): number | null {
  if (!Number.isInteger(seed) || seed < 0 || seed > 0xffffffff) return null;
  if (!Array.isArray(actions) || actions.length > Math.ceil(LINK_MS / MIN_INTERVAL_MS)) return null;
  const end = Array.from(actions).reduce<IGame | null>((game, action: unknown) => {
    if (!game) return null;
    return replayTurn(game, action)?.game ?? null;
  }, createGame(seed));
  return end?.score ?? null;
}
