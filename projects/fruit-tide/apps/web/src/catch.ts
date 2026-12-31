export const CATCH_MS = 45_000;
export const INPUT_MS = 40;
const STEP_MS = 10;
const fruit = ['berry', 'apple', 'lemon', 'grapes', 'blue'] as const;

export type TCatchAction = { at: number; x: number };

export interface IDrop {
  kind: (typeof fruit)[number] | 'urchin' | 'star';
  at: number;
  x: number;
  travel: number;
  drift: number;
}

export interface ICatchEvent {
  drop: IDrop;
  caught: boolean;
  points: number;
}

function sample(seed: number, offset: number) {
  const n = Math.imul(seed + offset, 0x9e3779b1);
  const mixed = Math.imul(n ^ (n >>> 16), 0x85ebca6b);
  return ((mixed ^ (mixed >>> 13)) >>> 0) / 2 ** 32;
}

function makeRain(seed: number) {
  const drops: IDrop[] = [];
  const opening = [500, 190, 798, 375, 665];
  // Each entry gives the exact time and location where an object crosses the basket rim.
  while (true) {
    const last = drops.at(-1);
    const progress = (last?.at ?? 0) / CATCH_MS;
    const at = last ? last.at + STEP_MS * Math.round(62 - 34 * progress) : 800;
    if (at >= CATCH_MS) return drops;
    const i = drops.length;
    const random = (channel: number) => sample(seed, 4 * i + channel);
    const star = i % 11 === 3;
    // Randomize which fruit and which side, but keep the same scoring ceiling for every player.
    const wave = Math.floor(i / 11);
    const index = i % 11;
    const hazardSlot = (slot: number) => slot + Math.floor(sample(seed, 1000 + wave * 11 + slot) * 2);
    const hazard =
      (wave >= 3 && index === hazardSlot(1)) || index === hazardSlot(5) || index === hazardSlot(8);
    const bonus = star ? 'star' : 'urchin';
    const ordinary = fruit[Math.floor(random(1) * fruit.length)] ?? 'berry';
    const lane = Math.round(112 + random(2) * 776);
    const adjacent = last && Math.abs(last.x - lane) < 152;
    const separated = adjacent ? ((lane + 276) % 776) + 112 : lane;
    drops.push({
      at,
      kind: star || hazard ? bonus : ordinary,
      x: hazard && last && random(0) < 0.48 ? last.x : (opening[i] ?? separated),
      travel: Math.round(3100 - 2000 * Math.sqrt(progress)),
      drift: Math.round((random(3) - 0.5) * (75 + 235 * progress)),
    });
  }
}

export class CatchRound {
  readonly drops: IDrop[];
  x = 500;
  velocity = 0;
  score = 0;
  combo = 0;
  bestCombo = 0;
  private target = 500;
  private elapsed = 0;
  private inputIndex = 0;
  private dropIndex = 0;

  constructor(seed: number) {
    this.drops = makeRain(seed);
  }

  // Frames can arrive late or be skipped. Only this fixed step advances the basket
  // and scores a crossing, so the same gesture log is portable to the ranking server.
  advance(elapsedMs: number, actions: readonly TCatchAction[], onEvent?: (event: ICatchEvent) => void) {
    const end = Math.min(elapsedMs, CATCH_MS);
    while (this.elapsed + STEP_MS <= end) {
      const next = actions[this.inputIndex];
      if (next && next.at <= this.elapsed) {
        this.target = Math.max(116, Math.min(884, next.x));
        this.inputIndex += 1;
      }
      const acceleration = (this.target - this.x) * 0.13;
      this.velocity = Math.max(-32, Math.min(32, Math.round(this.velocity * 0.5 + acceleration)));
      this.x = Math.max(116, Math.min(884, this.x + this.velocity));
      this.elapsed += STEP_MS;
      const drop = this.drops[this.dropIndex];
      if (!drop || drop.at !== this.elapsed) continue;
      this.dropIndex += 1;
      const hazard = drop.kind === 'urchin';
      const caught = this.inputIndex > 0 && Math.abs(drop.x - this.x) <= (hazard ? 87 : 117);
      const before = this.score;
      if (hazard && caught) this.score = Math.max(0, this.score - 60);
      if ((hazard && caught) || (!hazard && !caught)) this.combo = 0;
      if (!hazard && caught) {
        this.score += (drop.kind === 'star' ? 100 : 20) + Math.min(this.combo, 10) * 5;
        this.combo += 1;
        this.bestCombo = Math.max(this.combo, this.bestCombo);
      }
      onEvent?.({ drop, caught, points: this.score - before });
    }
  }
}

function validAction(action: unknown): action is TCatchAction {
  if (!action || typeof action !== 'object' || !('at' in action) || !('x' in action)) return false;
  return (
    Object.keys(action).length === 2 &&
    typeof action.at === 'number' &&
    Number.isInteger(action.at) &&
    action.at >= 0 &&
    action.at < CATCH_MS &&
    typeof action.x === 'number' &&
    Number.isInteger(action.x) &&
    action.x >= 0 &&
    action.x <= 1000
  );
}

export function replayCatch(seed: number, actions: unknown): number | null {
  if (!Number.isInteger(seed) || seed < 0 || seed > 0xffffffff) return null;
  if (!Array.isArray(actions) || actions.length > Math.ceil(CATCH_MS / INPUT_MS)) return null;
  const log: TCatchAction[] = [];
  for (const action of actions) {
    if (!validAction(action)) return null;
    const previous = log.at(-1);
    if (previous && action.at - previous.at < INPUT_MS) return null;
    log.push(action);
  }
  const round = new CatchRound(seed);
  round.advance(CATCH_MS, log);
  return round.score;
}
