import { SIZE, type IGame, type ITurn, type TBooster } from './game';

export function element<T extends Element = HTMLElement>(id: string) {
  const target = document.querySelector<T>('#' + id);
  if (!target) throw new Error('Missing element ' + id);
  return target;
}

const fruits = [
  ['/art/berry.webp', '딸기', '#ff4c52'],
  ['/art/lemon.webp', '레몬', '#ffe33d'],
  ['/art/apple.webp', '풋사과', '#a4fa39'],
  ['/art/grapes.webp', '포도', '#ef68ff'],
  ['/art/blue.webp', '블루베리', '#62baff'],
] as const;
const reduce = window.matchMedia('(prefers-reduced-motion: reduce)');
export const boosters = ['hammer', 'shuffle', 'rainbow'] as const satisfies ReadonlyArray<TBooster>;
export const board = element('board');
const effects = element('effects');
const tip = element('tip');
const popo = element('popo');
const line = element<SVGPolylineElement>('line');
const aura = element<SVGPolylineElement>('aura');

const fruitFor = (id: number) => fruits[id] ?? fruits[0];
const icon = (fruit: number) => fruitFor(fruit)[0];
const cells = Array.from({ length: SIZE * SIZE }, (_, index) => {
  const cell = document.createElement('button');
  const sprite = new Image();
  sprite.alt = '';
  sprite.draggable = false;
  cell.dataset.index = String(index);
  cell.tabIndex = index === 0 ? 0 : -1;
  cell.append(sprite);
  board.append(cell);
  return { cell, sprite };
});
function updateFruits(game: IGame) {
  game.board.forEach((fruit, index) => {
    const tile = cells[index];
    if (!tile || tile.cell.dataset.fruit === String(fruit)) return;
    tile.cell.dataset.fruit = String(fruit);
    tile.cell.setAttribute(
      'aria-label',
      `${Math.floor(index / SIZE) + 1}행 ${(index % SIZE) + 1}열 ${fruitFor(fruit)[1]}`,
    );
    tile.sprite.src = icon(fruit);
  });
}

function updateHeader(game: IGame) {
  for (const booster of boosters) {
    const button = element<HTMLButtonElement>(booster);
    button.disabled = !game.boosters[booster];
    const count = button.querySelector('b');
    if (count) count.textContent = String(game.boosters[booster]);
  }
}

export function resetView(game: IGame) {
  updateHeader(game);
  updateFruits(game);
  effects.replaceChildren();
  if (!reduce.matches) {
    cells.forEach(({ sprite }, index) =>
      sprite.animate(
        [
          { transform: 'scale(.55)', opacity: 0.5 },
          { transform: 'scale(1.09)', offset: 0.72 },
          { transform: 'none', opacity: 1 },
        ],
        { duration: 250, delay: (Math.floor(index / SIZE) + (index % SIZE)) * 18, fill: 'backwards' },
      ),
    );
  }
}

export function showPath(path: number[], selected: TBooster | null, preview: number[] = []) {
  for (const [index, { cell }] of cells.entries()) {
    const on = path.includes(index);
    cell.classList.toggle('selected', on);
    cell.classList.toggle('target', preview.includes(index) && !on);
    if (cell.getAttribute('aria-pressed') !== String(on)) cell.setAttribute('aria-pressed', String(on));
  }
  const points = path
    .map((index) => `${(index % SIZE) * 100 + 50},${Math.floor(index / SIZE) * 100 + 50}`)
    .join(' ');
  line.setAttribute('points', points);
  aura.setAttribute('points', points);
  for (const booster of ['hammer', 'rainbow'])
    element(booster).setAttribute('aria-pressed', String(selected === booster));
  if (selected === 'hammer') return message('터뜨릴 곳을 눌러 보세요!');
  if (selected === 'rainbow') return message('모을 과일을 하나 고르세요!');
  if (path.length >= 6) return message(path.length + '개 연결! 주변까지 펑!');
  if (path.length >= 3) return message(path.length + '개 연결! 손을 떼면 수확해요.');
  if (path.length) message('옆이나 대각선으로 이어 보세요!');
}

export function idleMessage(game: IGame) {
  if (!game.score) return message('같은 과일을 3개 이상 이어 보세요!');
  if (game.combo <= 1) return message('3초 안에 또 이으면 콤보!');
  message('6개를 이으면 주변까지 펑!');
}

export function message(text: string) {
  if (tip.textContent !== text) tip.textContent = text;
}

export function hint(path: number[]) {
  for (const { cell } of cells) cell.classList.remove('hint');
  path.forEach((index, step) => {
    const target = cells[index];
    if (!target) return;
    target.cell.style.setProperty('--delay', step * 0.15 + 's');
    target.cell.classList.add('hint');
  });
}

function animateParticle(index: number, fruit: number, order: number) {
  const spark = document.createElement('i');
  const angle = order * 2.4 + index;
  const distance = 6 + Math.random() * 7;
  const x = Math.sin(angle) * distance;
  const y = Math.cos(angle) * distance;
  spark.className = 'spark';
  spark.style.left = (((index % SIZE) + 0.5) / SIZE) * 100 + '%';
  spark.style.top = ((Math.floor(index / SIZE) + 0.5) / SIZE) * 100 + '%';
  spark.style.background = order % 2 === 0 ? fruitFor(fruit)[2] : '#ffffab';
  effects.append(spark);
  const animation = spark.animate(
    [
      { transform: 'scale(.5)', opacity: 1 },
      {
        transform: `translate(${x * 0.7}cqw,${y * 0.7 - 3}cqw) rotate(75deg) scale(1.2)`,
        opacity: 1,
        offset: 0.43,
      },
      { transform: `translate(${x}cqw,${y + 4}cqw) rotate(160deg) scale(.2)`, opacity: 0 },
    ],
    { duration: 360 + order * 35, easing: 'ease-out' },
  );
  animation.onfinish = () => spark.remove();
}

function flyToScore(index: number, fruit: number) {
  const target = element('score');
  const sprite = cells[index]?.sprite;
  if (!target || !sprite) return;
  const start = sprite.getBoundingClientRect();
  const dest = target.getBoundingClientRect();
  const copy = new Image();
  copy.src = icon(fruit);
  copy.className = 'flying';
  copy.style.cssText = `width:${start.width}px;height:${start.height}px;left:${start.x}px;top:${start.y}px`;
  document.body.append(copy);
  const x = dest.x + dest.width / 2 - start.x - start.width / 2;
  const y = dest.y + dest.height / 2 - start.y - start.height / 2;
  const animation = copy.animate(
    [
      { transform: 'scale(1)', opacity: 1 },
      { transform: `translate(${x * 0.44 - 18}px,${y * 0.58}px) scale(.82)`, opacity: 1, offset: 0.5 },
      { transform: `translate(${x}px,${y}px) scale(.54)`, opacity: 0.4 },
    ],
    { duration: 386, easing: 'cubic-bezier(.36,0,.42,1)' },
  );
  animation.onfinish = () => copy.remove();
}

function floatScore(index: number, points: number) {
  const score = document.createElement('strong');
  score.className = 'gain';
  score.textContent = '+' + points;
  score.style.left = Math.min(87, Math.max(13, (((index % SIZE) + 0.5) * 100) / SIZE)) + '%';
  score.style.top = ((Math.floor(index / SIZE) + 0.5) * 100) / SIZE + '%';
  effects.append(score);
  const animation = score.animate(
    [
      { transform: 'translate(-50%,0) scale(.45)', opacity: 0 },
      { transform: 'translate(-50%,-80%) scale(1.22)', opacity: 1, offset: 0.24 },
      { transform: 'translate(-50%,-110%) scale(1)', opacity: 1, offset: 0.68 },
      { transform: 'translate(-50%,-165%) scale(.85)', opacity: 0 },
    ],
    { duration: 750, easing: 'ease-out' },
  );
  animation.onfinish = () => score.remove();
}

export async function resolveTurn(before: IGame, turn: ITurn, anchor: number, isCurrent: () => boolean) {
  if (reduce.matches) {
    updateHeader(turn.game);
    updateFruits(turn.game);
    return;
  }
  const cellSize = board.getBoundingClientRect().width / SIZE;
  const cleared = turn.cleared;
  if (cleared.length) {
    cleared.slice(0, 3).forEach((index) => flyToScore(index, before.board[index] ?? 0));
    floatScore(anchor, turn.game.score - before.score);
    for (const index of cleared) {
      for (const order of [0, 1, 2, 3, 4]) animateParticle(index, before.board[index] ?? 0, order);
    }
    await Promise.all(
      cleared.map(
        (index) =>
          cells[index]?.sprite.animate(
            [
              { transform: 'scale(1.15)' },
              { transform: 'scale(1.28)', offset: 0.32 },
              { transform: 'scale(0)', opacity: 0 },
            ],
            { duration: 105, easing: 'ease-in' },
          ).finished,
      ),
    );
    if (!isCurrent()) return;
    popo.animate(
      [{ transform: 'rotate(-4deg)' }, { transform: 'translateY(-9%) rotate(4deg)' }, { transform: 'none' }],
      { duration: 345 },
    );
  }
  updateFruits(turn.game);
  updateHeader(turn.game);
  const falls = turn.sources.map((source, index) => {
    if (source === index) return;
    const x = (((source + SIZE * SIZE) % SIZE) - (index % SIZE)) * cellSize;
    const y = (Math.floor(source / SIZE) - Math.floor(index / SIZE)) * cellSize;
    return cells[index]?.sprite.animate(
      [
        { transform: `translate(${x}px,${y}px)`, easing: 'cubic-bezier(.44,0,.8,.38)' },
        { transform: 'translateY(4%) scale(1.05,.92)', offset: 0.77 },
        { transform: 'translateY(-3%) scale(.98,1.03)', offset: 0.9 },
        { transform: 'none' },
      ],
      { duration: turn.shuffled ? 300 : 178 + Math.min(65, Math.abs(y / cellSize) * 22), fill: 'backwards' },
    ).finished;
  });
  await Promise.all(falls);
}

export function celebrate() {
  if (reduce.matches) return;
  const dialog = element<HTMLDialogElement>('result');
  for (const i of Array.from({ length: 44 }, (_, i) => i)) {
    const confetti = document.createElement('i');
    confetti.className = 'confetti';
    confetti.style.background = fruitFor(i % fruits.length)[2];
    dialog.append(confetti);
    const x = (Math.random() - 0.5) * 95;
    const height = Math.random() * -50 - 14;
    const animation = confetti.animate(
      [
        { transform: 'translate(0,0)' },
        { transform: `translate(${x * 0.7}vw,${height}vh) rotate(260deg)`, offset: 0.4, opacity: 1 },
        { transform: `translate(${x}vw,55vh) rotate(760deg)`, opacity: 0 },
      ],
      { duration: 1450, delay: Math.random() * 250, fill: 'backwards' },
    );
    animation.onfinish = () => confetti.remove();
  }
}
