import './style.css';

import { match } from 'ts-pattern';

import { track } from './analytics';
import { CATCH_MS } from './catch';
import { CatchView } from './catch-view';
import {
  createGame,
  extendPath,
  findHint,
  LINK_MS,
  playPath,
  SIZE,
  targets,
  useBooster,
  type ITurn,
  type TBooster,
  type TLinkAction,
} from './game';
import { keepBest, readBest } from './progress';
import { clearReport, openRanks, requestTicket, submit, type TMode } from './ranking';
import { GameSound } from './sound';
import {
  board,
  boosters,
  celebrate,
  element,
  hint,
  idleMessage,
  message,
  resetView,
  resolveTurn,
  showPath,
} from './view';

const sound = new GameSound();
const menu = element<HTMLDialogElement>('menu');
const result = element<HTMLDialogElement>('result');
const canvas = element<HTMLCanvasElement>('catch-game');
const sea = new CatchView(canvas, (effect, size) => sound.play(effect, size), element('pad'));
const stage = document.querySelector('main')!;
const controls = [
  'help',
  'start',
  'pause',
  'resume',
  'quit',
  'home',
  'retry',
  'ranking',
  'result-ranking',
] as const;
const session = {
  mode: 'link' as TMode,
  phase: 'ready' as 'ready' | 'starting' | 'playing' | 'paused' | 'result',
  game: createGame(0),
  token: '',
  actions: [] as TLinkAction[],
  since: 0,
  spent: 0,
  frame: 0,
  deadline: 0,
  path: [] as number[],
  tool: null as TBooster | null,
  pointer: null as { id: number; x: number; y: number; bounds: DOMRect } | null,
  busy: false,
  hintTimer: 0,
};
const score = element('score');
const seconds = element('seconds');
const counter = element('counter');
const combo = element('combo');
const best = element('points');
const thumb = element('thumb');
const display = (value: number) => value.toLocaleString('ko-KR');
const duration = () => (session.mode === 'link' ? LINK_MS : CATCH_MS);
const elapsed = () => Math.floor(session.spent + performance.now() - session.since);
function changePhase(phase: typeof session.phase) {
  session.phase = phase;
  stage.dataset.phase = phase;
  const selecting = phase === 'ready' || phase === 'starting';
  const starting = phase === 'starting';
  const link = session.mode === 'link';
  for (const id of ['launch', 'modes', 'help']) element(id).hidden = !selecting;
  for (const id of ['ticket', 'counter', 'pause']) element(id).hidden = selecting;
  for (const id of ['start', 'ranking', 'mode-link', 'mode-catch', 'help'])
    element<HTMLButtonElement>(id).disabled = starting;
  element('start-label').textContent = starting ? '준비 중…' : '게임 시작';
  element('items').hidden = selecting || !link;
  element('pad').hidden = selecting || link;
  element('practice').hidden = selecting || !!session.token;
  board.inert = phase !== 'playing';
  canvas.inert = phase !== 'playing';
  sea.setActive(phase === 'playing' && !link);
}
function scheduleHint() {
  window.clearTimeout(session.hintTimer);
  hint([]);
  if (!canPlay() || session.tool || document.hidden) return;
  session.hintTimer = window.setTimeout(
    () => {
      if (session.path.length || session.pointer || !canPlay()) return;
      hint(findHint(session.game.board));
      session.hintTimer = window.setTimeout(scheduleHint, 3000);
    },
    session.game.score ? 5000 : 1900,
  );
}
function resetSelection() {
  session.pointer = null;
  session.path = [];
  session.tool = null;
  showPath([], null);
  if (session.mode === 'link') idleMessage(session.game);
  scheduleHint();
}
function showScore(points: number, chain: number) {
  const label = display(points);
  if (score.textContent !== label) score.textContent = label;
  const active = chain >= 2;
  if (combo.hidden === active) {
    combo.hidden = !active;
    best.hidden = active;
  }
  if (active && combo.textContent !== chain + ' 콤보') combo.textContent = chain + ' 콤보';
}
async function applyTurn(turn: ITurn, action: TBooster | 'link', anchor: number) {
  const before = session.game;
  const length = action === 'link' ? session.path.length : 0;
  const current = () => session.game === turn.game;
  session.busy = true;
  board.setAttribute('aria-busy', 'true');
  session.game = turn.game;
  resetSelection();
  showScore(turn.game.score, turn.game.combo);
  void track('game_turn_completed', 'link', {
    action,
    length,
    cleared: turn.cleared.length,
    combo: turn.game.combo,
    shuffled: turn.shuffled,
  });
  if (turn.shuffled) {
    sound.play('shuffle');
    message('과일을 골고루 섞었어요!');
  }
  if (!turn.shuffled) {
    const large = turn.cleared.length >= 6;
    sound.play(large ? 'burst' : 'clear', turn.cleared.length);
    if (large) message('한 번에 ' + turn.cleared.length + '개 수확!');
  }
  try {
    await resolveTurn(before, turn, anchor, current);
  } finally {
    if (current()) {
      session.busy = false;
      board.setAttribute('aria-busy', 'false');
      idleMessage(turn.game);
      scheduleHint();
    }
  }
}
function commit() {
  if (!canPlay()) return resetSelection();
  const last = session.path.at(-1);
  const tool = session.tool;
  const at = elapsed();
  const turn = tool ? useBooster(session.game, tool, last, at) : playPath(session.game, session.path, at);
  if (turn) {
    session.actions.push(tool ? { at, booster: tool, index: last } : { at, path: session.path });
    return void applyTurn(turn, tool ?? 'link', last ?? Math.floor((SIZE * SIZE) / 2));
  }
  resetSelection();
  if (last !== undefined) {
    message('손을 떼지 말고 3개를 이어 보세요!');
    hint(findHint(session.game.board));
  }
}
function select(index: number) {
  const next = session.tool ? [index] : extendPath(session.game.board, session.path, index);
  if (next === session.path || next.at(-1) === session.path.at(-1)) return;
  const last = next.at(-1);
  const burst = next.length >= 6 ? 'hammer' : null;
  const preview = session.tool ?? burst;
  const affected = preview && last !== undefined ? targets(session.game.board, preview, last) : [];
  session.path = next;
  sound.play('pick', next.length);
  showPath(next, session.tool, affected);
}

function canPlay() {
  return session.phase === 'playing' && session.mode === 'link' && !session.busy && elapsed() < LINK_MS;
}

function movePointer(event: PointerEvent) {
  const start = session.pointer;
  if (!start || event.pointerId !== start.id) return;
  const unit = start.bounds.width / SIZE;
  const dx = event.clientX - start.x;
  const dy = event.clientY - start.y;
  const steps = Math.min(32, Math.max(1, Math.ceil((Math.hypot(dx, dy) / unit) * 4)));
  // Sample between touch events so a fast swipe cannot jump across a fruit.
  for (const i of Array.from({ length: steps }, (_, index) => index + 1)) {
    const x = (start.x + (dx * i) / steps - start.bounds.left) / unit;
    const y = (start.y + (dy * i) / steps - start.bounds.top) / unit;
    if (x < 0 || y < 0 || x >= SIZE || y >= SIZE) continue;
    if (Math.hypot((x % 1) - 0.5, (y % 1) - 0.5) > 0.44) continue;
    select(Math.floor(x) + Math.floor(y) * SIZE);
  }
  start.x = event.clientX;
  start.y = event.clientY;
}

board.addEventListener('pointerdown', (event) => {
  if (!canPlay() || session.pointer || !event.isPrimary || event.button !== 0) return;
  const bounds = board.getBoundingClientRect();
  const col = Math.floor(((event.clientX - bounds.left) / bounds.width) * SIZE);
  const row = Math.floor(((event.clientY - bounds.top) / bounds.height) * SIZE);
  if (col < 0 || col >= SIZE || row < 0 || row >= SIZE) return;
  event.preventDefault();
  board.setPointerCapture(event.pointerId);
  sound.unlock();
  window.clearTimeout(session.hintTimer);
  hint([]);
  session.path = [];
  session.pointer = { id: event.pointerId, x: event.clientX, y: event.clientY, bounds };
  select(row * SIZE + col);
});
board.addEventListener('pointermove', movePointer);
board.addEventListener('pointerup', (event) => {
  if (event.pointerId !== session.pointer?.id) return;
  const bounds = session.pointer.bounds;
  if (
    session.tool &&
    (event.clientX < bounds.left ||
      event.clientX > bounds.right ||
      event.clientY < bounds.top ||
      event.clientY > bounds.bottom)
  )
    return resetSelection();
  movePointer(event);
  session.pointer = null;
  commit();
});
function cancelPointer(event: PointerEvent) {
  if (event.pointerId === session.pointer?.id) resetSelection();
}
board.addEventListener('lostpointercapture', cancelPointer);
board.addEventListener('pointercancel', cancelPointer);
board.addEventListener('contextmenu', (event) => event.preventDefault());

const directions: Record<string, number> = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -SIZE, ArrowDown: SIZE };
board.addEventListener('keydown', (event) => {
  if (!canPlay() || session.pointer || !(event.target instanceof HTMLButtonElement)) return;
  const index = Number(event.target.dataset.index);
  const delta = directions[event.key];
  if (delta) {
    event.preventDefault();
    const target = index + delta;
    if (Math.abs((target % SIZE) - (index % SIZE)) > 1) return;
    const cell = board.querySelector<HTMLButtonElement>('[data-index="' + target + '"]');
    if (!cell) return;
    event.target.tabIndex = -1;
    cell.tabIndex = 0;
    cell.focus();
    return;
  }
  if (event.key === 'Escape') return resetSelection();
  if (![' ', 'Enter', 'Backspace'].includes(event.key)) return;
  event.preventDefault();
  if (event.repeat) return;
  if (event.key === 'Backspace') {
    session.path = session.path.slice(0, -1);
    showPath(session.path, session.tool);
    if (!session.path.length) {
      idleMessage(session.game);
      scheduleHint();
    }
    return;
  }
  sound.unlock();
  hint([]);
  if (event.key === 'Enter' && !session.tool) return commit();
  select(index);
  if (session.tool) commit();
});

for (const booster of boosters) {
  element(booster).addEventListener('click', () => {
    if (!canPlay() || session.pointer) return;
    const active = session.tool !== booster;
    void track('booster_clicked', session.mode, { booster, selected: active });
    sound.unlock();
    resetSelection();
    if (!active) return;
    session.tool = booster;
    if (booster === 'shuffle') return commit();
    sound.play('tap');
    showPath([], booster);
  });
}

function refreshSound() {
  const button = element('sound');
  button.setAttribute('aria-pressed', String(sound.enabled));
  button.setAttribute('aria-label', sound.enabled ? '소리 끄기' : '소리 켜기');
}
element('sound').addEventListener('click', () => {
  sound.toggle();
  sound.play('tap');
  refreshSound();
  void track('game_sound_changed', session.mode, { enabled: sound.enabled });
});

function stopClock() {
  window.cancelAnimationFrame(session.frame);
  window.clearTimeout(session.deadline);
}
function finish(points: number, bestCombo: number) {
  stopClock();
  changePhase('result');
  resetSelection();
  const { mode, token } = session;
  const actions = mode === 'link' ? session.actions : sea.actions.slice();
  const personalRecord = points > readBest(mode);
  keepBest(mode, points);
  void track('game_finished', mode, { score: points, best_combo: bestCombo, ranked: Boolean(token) });
  element('result-title').textContent = personalRecord ? '새로운 최고 기록!' : '시간 종료!';
  element('final-score').textContent = display(points) + '점';
  element('summary').textContent = '최대 ' + bestCombo + '콤보　기기 최고 ' + display(readBest(mode)) + '점';
  clearReport();
  if (token && points > 0 && actions.length) void submit({ mode, token, actions });
  if (!token) element('place').textContent = '연습 기록은 이 기기에만 남아요.';
  if (token && (!points || !actions.length)) element('place').textContent = '점수를 얻으면 랭킹에 올라가요.';
  sound.play(points ? 'win' : 'tap');
  result.showModal();
  if (personalRecord) celebrate();
}
function tick() {
  if (session.phase !== 'playing') return;
  const at = Math.min(duration(), elapsed());
  const remaining = Math.ceil((duration() - at) / 1000);
  if (seconds.textContent !== String(remaining)) {
    seconds.textContent = String(remaining);
    counter.classList.toggle('urgent', remaining <= 10);
  }
  const state = session.mode === 'link' ? session.game : sea.frame(at);
  if ('basketX' in state) thumb.style.left = state.basketX / 10 + '%';
  const expired = 'lastAt' in state && at - state.lastAt > 3000;
  showScore(state.score, expired ? 0 : state.combo);
  if (!remaining) return finish(state.score, state.bestCombo);
  session.frame = window.requestAnimationFrame(tick);
}
function run() {
  changePhase('playing');
  session.since = performance.now();
  session.deadline = window.setTimeout(
    () => {
      window.cancelAnimationFrame(session.frame);
      tick();
    },
    Math.ceil(duration() - session.spent),
  );
  tick();
  if (document.hidden) return pause();
  scheduleHint();
}
function setupBoard(seed: number) {
  session.game = createGame(seed);
  session.busy = false;
  board.setAttribute('aria-busy', 'false');
  const link = session.mode === 'link';
  board.hidden = !link;
  element<SVGSVGElement>('trail').toggleAttribute('hidden', !link);
  canvas.hidden = link;
  element('best').textContent = display(readBest(session.mode));
  element('game-name').textContent = link ? '과일 잇기' : '바다 캐치';
  resetSelection();
  showScore(0, 0);
  if (link) return resetView(session.game);
  sea.prepare(seed);
  message('과일과 별은 받고, 성게는 피해요!');
}
function home() {
  menu.close();
  result.close();
  stopClock();
  clearReport();
  changePhase('ready');
  sound.setPaused(document.hidden);
  stage.dataset.mode = session.mode;
  for (const mode of ['link', 'catch'])
    element('mode-' + mode).setAttribute('aria-pressed', String(mode === session.mode));
  setupBoard(0);
}
async function start() {
  if (session.phase !== 'ready' && session.phase !== 'result') return;
  sound.unlock();
  sound.play('tap');
  result.close();
  clearReport();
  changePhase('starting');
  const ticket = await requestTicket(session.mode);
  session.token = ticket?.token ?? '';
  session.actions = [];
  session.spent = 0;
  setupBoard(ticket?.seed ?? Math.floor(Math.random() * 0x7fffffff));
  void track('game_started', session.mode, { ranked: !!ticket });
  run();
}
function showMenu(paused: boolean) {
  element('link-rules').hidden = session.mode !== 'link';
  element('catch-rules').hidden = session.mode !== 'catch';
  element('menu-title').textContent = paused ? '잠깐 쉬기' : '게임 방법';
  element('resume').textContent = paused ? '계속하기' : '알겠어요';
  element('quit').hidden = !paused;
  element('alias-note').hidden = paused;
  menu.showModal();
}
function pause() {
  if (session.phase !== 'playing') return;
  if (elapsed() >= duration()) return tick();
  session.spent += performance.now() - session.since;
  stopClock();
  changePhase('paused');
  resetSelection();
  sound.setPaused(true);
  showMenu(true);
}
function resume() {
  menu.close();
  sound.setPaused(document.hidden);
  if (session.phase === 'paused') run();
}
for (const mode of ['link', 'catch'] as const) {
  element('mode-' + mode).addEventListener('click', () => {
    if (session.phase !== 'ready' || session.mode === mode) return;
    void track('game_mode_selected', mode, { from_mode: session.mode });
    session.mode = mode;
    home();
  });
}
for (const id of controls) {
  element(id).addEventListener('click', () => {
    const control = match(id)
      .with('result-ranking', () => 'ranking' as const)
      .with('resume', () => (session.phase === 'ready' ? ('close_help' as const) : ('resume' as const)))
      .otherwise((value) => value);
    void track('game_control_clicked', session.mode, { control });
    match(id)
      .with('help', () => showMenu(false))
      .with('start', 'retry', () => void start())
      .with('quit', 'home', home)
      .with('pause', pause)
      .with('resume', resume)
      .with('ranking', 'result-ranking', () => void openRanks(session.mode))
      .exhaustive();
  });
}
element('leaders').addEventListener('close', () => {
  element('best').textContent = display(readBest(session.mode));
});
menu.addEventListener('cancel', (event) => {
  event.preventDefault();
  resume();
});
result.addEventListener('cancel', (event) => event.preventDefault());
document.addEventListener('visibilitychange', () => {
  if (document.hidden) pause();
  sound.setPaused(document.hidden || session.phase === 'paused');
});
window.addEventListener('pagehide', (event) => {
  if (event.persisted) return pause();
  sea.dispose();
  sound.dispose();
  stopClock();
  window.clearTimeout(session.hintTimer);
});
window.addEventListener('resize', () => {
  if (session.pointer) resetSelection();
});
for (const i of Array.from({ length: 22 }, (_, i) => i)) {
  const sparkle = document.createElement('i');
  sparkle.style.cssText = `left:${(i * 37 + 5) % 98}%;top:${46 + ((i * 13) % 23)}%;animation-delay:-${i * 0.437}s`;
  element('shore').append(sparkle);
}
refreshSound();
home();
void track('game_opened', session.mode, { offline: location.protocol === 'file:' });
