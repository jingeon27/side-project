import { describe, expect, it } from 'vitest';

import {
  createGame,
  extendPath,
  findHint,
  LINK_MS,
  playPath,
  replayLink,
  SIZE,
  targets,
  useBooster,
  type TLinkAction,
} from './game';

const start = createGame(42);
const short = [23, 24, 25];
const chain = [15, 23, 24, 25, 33, 39];

describe('과일 잇기', () => {
  it('대각선으로 잇고 바로 전 칸으로 되짚을 수 있다', () => {
    const path = chain.reduce<number[]>((path, next) => extendPath(start.board, path, next), []);
    expect(path).toEqual(chain);
    expect(extendPath(start.board, path, 33)).toEqual(chain.slice(0, -1));
    expect(extendPath(start.board, path, 39)).toEqual(chain);
    expect(extendPath(start.board, path, 38)).toEqual(chain);
    expect(extendPath(start.board, [15], 24)).toEqual([15]);
    expect(extendPath(start.board, [], -1)).toEqual([]);
  });

  it('서로 다른 과일, 두 칸 이하, 재방문, 범위 밖, 줄바꿈을 연결한 경로를 거절한다', () => {
    const solid = { ...start, board: start.board.map(() => 0) };
    expect(playPath(start, [23, 24, 31], 0)).toBeNull();
    expect(playPath(start, [23, 24], 0)).toBeNull();
    expect(playPath(solid, [0, 1, 8, 0], 0)).toBeNull();
    expect(playPath(solid, [0, 1, 2.5], 0)).toBeNull();
    expect(playPath(solid, [47, 48, 49], 0)).toBeNull();
    expect(playPath(solid, [5, 6, 7], 0)).toBeNull();
    expect(extendPath(solid.board, [5, 6], 7)).toEqual([5, 6]);
  });

  it('시드가 달라도 처음에는 같은 배치로 시작하고 긴 연결을 안내한다', () => {
    expect(createGame(99).board).toEqual(start.board);
    const hint = findHint(start.board);
    expect(hint.length).toBeGreaterThanOrEqual(6);
    expect(playPath(start, hint, 1000)).not.toBeNull();
  });

  it('세 칸을 지우면 같은 열 위쪽의 과일만 내려온다', () => {
    const turn = playPath(start, short, 0);
    expect(turn?.game.score).toBe(30);
    expect(turn?.sources[2]).toBeLessThan(0);
    expect(turn?.sources[23]).toBe(16);
    expect(turn?.sources[30]).toBe(30);
    expect(turn?.sources[22]).toBe(22);
    expect(turn?.game.board[23]).toBe(start.board[16]);
    expect(start).toEqual(createGame(42));
  });

  it('여섯 칸부터 마지막 칸 주위의 과일도 한 번씩만 센다', () => {
    const turn = playPath(start, chain, 0);
    expect(playPath(start, chain.slice(0, 5), 0)?.cleared).toHaveLength(5);
    expect(turn?.cleared.toSorted((a, b) => a - b)).toEqual([
      15, 23, 24, 25, 31, 32, 33, 38, 39, 40, 45, 46, 47,
    ]);
    expect(turn?.game.score).toBe(175);
    expect(turn?.sources.filter((index) => index < 0)).toHaveLength(13);
  });
});

describe('도구와 막힘 해결', () => {
  it('미리보기와 실제 수확 범위가 같고 망치는 경계를 넘지 않는다', () => {
    expect(targets(start.board, 'shuffle', 0)).toEqual([]);
    expect(targets(start.board, 'hammer', 0)).toEqual([0, 1, 7, 8]);
    expect(useBooster(start, 'hammer', 0, 0)?.cleared).toEqual([0, 1, 7, 8]);
    expect(useBooster(start, 'hammer', 24, 0)?.cleared).toHaveLength(9);
    expect(useBooster(start, 'hammer', -1, 0)).toBeNull();
    expect(useBooster(start, 'rainbow', undefined, 0)).toBeNull();
    const turn = useBooster(start, 'rainbow', 23, 0);
    expect(turn?.cleared).toEqual(start.board.flatMap((fruit, index) => (fruit === 0 ? [index] : [])));
    expect(targets(start.board, 'rainbow', 23)).toEqual(turn?.cleared);
  });

  it('각 도구는 한 판에 한 번씩만 사용한다', () => {
    for (const item of ['shuffle', 'hammer', 'rainbow'] as const) {
      const index = item === 'shuffle' ? undefined : 23;
      const turn = useBooster(start, item, index, 0);
      expect(turn?.game.boosters).toEqual({ ...start.boosters, [item]: 0 });
      if (!turn) throw new Error('도구 사용 실패');
      expect(useBooster(turn.game, item, index, 500)).toBeNull();
    }
  });

  it('섞기는 과일을 보존하며 점수 없이 콤보를 끝낸다', () => {
    const previous = playPath(start, short, 0)?.game;
    if (!previous) throw new Error('첫 수확 실패');
    const turn = useBooster(previous, 'shuffle', undefined, 500);
    expect(turn?.shuffled).toBe(true);
    expect(turn?.game.board).not.toEqual(previous.board);
    expect(turn?.game.board.toSorted()).toEqual(previous.board.toSorted());
    expect(turn?.sources.map((index) => previous.board[index])).toEqual(turn?.game.board);
    expect(turn?.game).toMatchObject({ score: 30, combo: 0, bestCombo: 1, lastAt: 500 });
  });

  it('낙하 후 가능한 경로가 없으면 도구 소모나 콤보 손실 없이 섞는다', () => {
    const dead = Array.from({ length: SIZE ** 2 }, (_, index) => index % 5);
    expect(findHint(dead)).toEqual([]);
    const turn = playPath({ ...start, board: [0, 0, 0, ...dead.slice(3)], seed: 0 }, [0, 1, 2], 0);
    expect(turn?.shuffled).toBe(true);
    expect(turn?.game.boosters.shuffle).toBe(1);
    expect(turn?.game.combo).toBe(1);
    expect(turn?.sources.filter((index) => index < 0)).toHaveLength(3);
    expect(findHint(turn?.game.board ?? []).length).toBeGreaterThanOrEqual(3);
  });
});

describe('60초 제한과 콤보', () => {
  it('행동 시각은 0부터 59999까지 정수만 받는다', () => {
    expect(LINK_MS).toBe(60_000);
    for (const at of [-1, 0.5, 60_000, 60_001, NaN, Infinity]) {
      expect(playPath(start, short, at)).toBeNull();
      expect(useBooster(start, 'shuffle', undefined, at)).toBeNull();
    }
    expect(playPath(start, short, 0)?.game.lastAt).toBe(0);
    expect(playPath(start, short, 59_999)?.game.lastAt).toBe(59_999);
  });

  it('첫 행동 이후에는 종류를 바꿔도 160ms 간격이 필요하다', () => {
    const first = playPath(start, short, 500)?.game;
    if (!first) throw new Error('첫 수확 실패');
    const next = findHint(first.board);
    for (const at of [0, 500, 659]) {
      expect(playPath(first, next, at)).toBeNull();
      expect(useBooster(first, 'hammer', 0, at)).toBeNull();
    }
    expect(playPath(first, next, 660)?.game.combo).toBe(2);
    expect(useBooster(first, 'hammer', 0, 660)?.game.combo).toBe(2);
  });

  it('3초 이내 연속 수확은 도구를 포함해 10점씩 보너스를 늘리되 40점에서 멈춘다', () => {
    const first = playPath(start, short, 0)?.game;
    if (!first) throw new Error('첫 수확 실패');
    const second = useBooster(first, 'hammer', 0, 3000)?.game;
    if (!second) throw new Error('도구 사용 실패');
    expect(second).toMatchObject({ score: 80, combo: 2, bestCombo: 2 });
    const sixth = [20, 30, 40, 40].reduce((game, bonus) => {
      const next = playPath(game, findHint(game.board).slice(0, 3), game.lastAt + 3000)?.game;
      if (!next) throw new Error('연속 수확 실패');
      expect(next.score - game.score).toBe(30 + bonus);
      return next;
    }, second);
    expect(sixth.combo).toBe(6);
    const reset = playPath(sixth, findHint(sixth.board).slice(0, 3), sixth.lastAt + 3001);
    expect(reset?.game).toMatchObject({ score: sixth.score + 30, combo: 1, bestCombo: 6 });
  });
});

describe('서버 점수 재현', () => {
  it('도구, 낙하와 콤보를 시드에서 그대로 재현하고 시드가 다른 경로를 거절한다', () => {
    const actions = [
      { at: 0, path: short },
      { at: 160, booster: 'hammer', index: 0 },
      { at: 1000, booster: 'shuffle' },
      { at: 1340, booster: 'rainbow', index: 24 },
      { at: 2020, path: [0, 8, 15, 22, 30, 31, 37, 43] },
    ] satisfies TLinkAction[];
    expect(replayLink(42, actions)).toBe(425);
    expect(replayLink(100, actions)).toBeNull();
    expect(replayLink(42, [])).toBe(0);
  });

  it('제한 시간을 꽉 채운 375회 행동의 결과가 클라이언트와 같다', () => {
    const actions: TLinkAction[] = [];
    const end = Array.from({ length: 375 }, (_, i) => i * 160).reduce((game, at) => {
      const path = findHint(game.board);
      const turn = playPath(game, path, at);
      if (!turn) throw new Error('가능한 경로 없음');
      actions.push({ at, path });
      return turn.game;
    }, start);
    expect(replayLink(42, actions)).toBe(end.score);
    expect(replayLink(42, [...actions, { at: 59_999, path: short }])).toBeNull();
  });

  it('유효하지 않은 시드, 경로, 시각, 도구, 조작된 점수나 중복 사용을 거절한다', () => {
    for (const seed of [-1, 0.1, NaN, 2 ** 32]) expect(replayLink(seed, [])).toBeNull();
    for (const invalid of [
      null,
      {},
      [null],
      Array(1),
      [{ path: short }],
      [{ at: 0 }],
      [{ at: 0, path: '23,24,25' }],
      [{ at: 0, path: [23, 24, { toString: null }] }],
      [{ at: 0, path: [23, 24, 23] }],
      [{ at: 0, path: [5, 6, 7] }],
      [{ at: 0, path: short, score: 1000 }],
      [{ at: 0, path: short, booster: 'shuffle' }],
      [{ at: 0, booster: 'unknown' }],
      [{ at: 0, booster: 'hammer' }],
      [{ at: 0, booster: 'hammer', index: '0' }],
      [{ at: 0, booster: 'shuffle', index: 24 }],
      [{ at: 0, booster: 'rainbow', index: 49 }],
      [{ at: '0', path: short }],
      [{ at: 60_000, path: short }],
      [
        { at: 0, path: short },
        { at: 159, booster: 'shuffle' },
      ],
      [
        { at: 0, booster: 'shuffle' },
        { at: 160, booster: 'shuffle' },
      ],
    ])
      expect(replayLink(42, invalid)).toBeNull();
  });
});
