import { describe, expect, it } from 'vitest';

import { CATCH_MS, CatchRound, INPUT_MS, replayCatch, type TCatchAction } from './catch';

function plan(round: CatchRound): TCatchAction[] {
  return round.drops.map(({ at, kind, x }) => {
    const safe = x < 500 ? 820 : 180;
    return { at: at - 264, x: kind === 'urchin' ? safe : x };
  });
}

describe('바다 캐치', () => {
  it('중앙에서 시작해 가속으로 움직이고, 손가락이 끝으로 가도 바구니가 화면 안에 남는다', () => {
    const round = new CatchRound(0);
    const actions = [
      { at: 0, x: 1000 },
      { at: 1000, x: 0 },
    ];
    round.advance(10, actions);
    expect(round.x).toBeGreaterThan(500);
    expect(round.x).toBeLessThan(540);
    round.advance(1000, actions);
    expect(round.x).toBeGreaterThan(860);
    expect(round.x).toBeLessThanOrEqual(884);
    round.advance(1800, actions);
    expect(round.x).toBeLessThan(140);
    expect(round.x).toBeGreaterThanOrEqual(116);
  });

  it('과일과 별은 연속 보너스를 받고 놓치면 콤보가 초기화된다', () => {
    const round = new CatchRound(0);
    const input = plan(round).slice(0, 4);
    round.advance(799, input);
    expect(round.score).toBe(0);
    round.advance(800, input);
    expect(round.score).toBe(20);
    round.advance(2620, input);
    expect(round.score).toBe(20 + 25 + 30 + 115);
    expect(round.combo).toBe(4);
    round.advance(3220, input);
    expect(round.combo).toBe(0);
    expect(round.bestCombo).toBe(4);
  });

  it('성게를 받으면 60점만큼 잃으며 점수는 0 아래로 내려가지 않는다', () => {
    const round = new CatchRound(0);
    const input = plan(round).slice(0, 5);
    input.push({ at: 3500, x: 419 });
    round.advance(3810, input);
    const before = round.score;
    expect(before).toBeGreaterThan(60);
    round.advance(3820, input);
    expect(round.combo).toBe(0);
    expect(round.score).toBe(before - 60);
    const missed = new CatchRound(0);
    missed.advance(3820, [
      { at: 0, x: 0 },
      { at: 3500, x: 419 },
    ]);
    expect(missed.score).toBe(0);
  });

  it('입력하기 전까지는 자동으로 받은 과일이 점수에 반영되지 않는다', () => {
    expect(replayCatch(0, [])).toBe(0);
    expect(replayCatch(0, [{ at: CATCH_MS - 1, x: 500 }])).toBe(0);
    const round = new CatchRound(0);
    round.advance(800, [{ at: 100, x: 500 }]);
    expect(round.score).toBe(20);
  });

  it('과일 순서와 위치가 달라도 최고점은 같고 낙하 시간이 짧아진다', () => {
    const baseline = new CatchRound(0);
    for (const seed of [1, 3, 82, 0xffffffff]) {
      const round = new CatchRound(seed);
      expect(round.drops).not.toEqual(baseline.drops);
      expect(round.drops.at(-1)?.travel).toBeLessThan(round.drops[0]?.travel ?? 0);
      expect(replayCatch(seed, plan(round))).toBe(6055);
    }
  });

  it('실시간 입력과 서버 재생의 점수가 같고 마지막 프레임을 두 번 처리하지 않는다', () => {
    const seed = 927;
    const round = new CatchRound(seed);
    const input: TCatchAction[] = [];
    const events: number[] = [];
    for (const i of Array.from({ length: Math.ceil(CATCH_MS / INPUT_MS) }, (_, i) => i)) {
      const at = i * INPUT_MS;
      const x = Math.round(500 + 430 * Math.sin(i / 6));
      input.push({ at, x });
      round.advance(at + 17, input, ({ drop }) => events.push(drop.at));
    }
    round.advance(CATCH_MS, input, ({ drop }) => events.push(drop.at));
    const score = round.score;
    round.advance(CATCH_MS * 2, input, ({ drop }) => events.push(drop.at));
    expect(score).toBeGreaterThan(0);
    expect(round.score).toBe(score);
    expect(events).toEqual(round.drops.map((d) => d.at));
    expect(replayCatch(seed, JSON.parse(JSON.stringify(input)))).toBe(score);
  });

  it('간격, 범위, 형식, 길이가 잘못된 입력은 재생 전에 거절한다', () => {
    for (const value of [
      null,
      42,
      {},
      [null],
      [{ at: -1, x: 2 }],
      [{ at: 0, x: -1 }],
      [{ at: 2, x: 1001 }],
      [{ at: 1.5, x: 15 }],
      [{ at: 200, x: 1.5 }],
      [{ at: 20, x: NaN }],
      [{ at: 0, x: 0, score: 10 }],
      [{ at: CATCH_MS, x: 1 }],
      [
        { at: 7, x: 0 },
        { at: 46, x: 2 },
      ],
      [
        { at: 40, x: 0 },
        { at: 0, x: 0 },
      ],
      Array.from({ length: 1126 }, (_, i) => ({ at: i * INPUT_MS, x: 0 })),
    ]) {
      expect(replayCatch(0, value)).toBeNull();
    }
    expect(replayCatch(-1, [])).toBeNull();
    expect(replayCatch(2 ** 32, [])).toBeNull();
  });
});
