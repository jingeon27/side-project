import { track } from './analytics';
import type { TCatchAction } from './catch';
import type { TLinkAction } from './game';
import { keepBest } from './progress';
import { element } from './view';

export type TMode = 'link' | 'catch';
interface ITicket {
  name: string;
  seed: number;
  token: string;
}
interface IStanding {
  rank: number;
  name: string;
  score: number;
}
interface IBoard {
  entries: (IStanding & { mine: boolean })[];
  me: IStanding | null;
  total: number;
}

export interface ISubmission {
  mode: TMode;
  token: string;
  actions: TLinkAction[] | TCatchAction[];
}

async function send(path: string, data: object) {
  return fetch('/api/' + path, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(data),
    signal: AbortSignal.timeout(5500),
  });
}

export async function requestTicket(mode: TMode): Promise<ITicket | null> {
  if (location.protocol === 'file:') return null;
  try {
    const response = await send('start', { mode });
    if (!response.ok) return null;
    const ticket: ITicket = await response.json();
    if (Number.isInteger(ticket.seed) && ticket.token && ticket.name) return ticket;
  } catch {
    // Slow or disconnected devices can still play practice rounds.
  }
  return null;
}

const leaders = element<HTMLDialogElement>('leaders');
const status = element('rank-status');
const list = element('rank-list');
const reload = element('reload-rank');
const selected = { mode: 'link' as TMode, request: new AbortController() };

function entry(row: IStanding, mine: boolean) {
  const node = document.createElement('li');
  if (mine) node.classList.add('mine');
  const rank = document.createElement('b');
  rank.textContent = String(row.rank);
  const name = document.createElement('span');
  name.textContent = row.name + (mine ? ' (나)' : '');
  const points = document.createElement('strong');
  points.textContent = row.score.toLocaleString('ko-KR');
  node.append(rank, name, points);
  return node;
}

export async function openRanks(mode: TMode) {
  selected.mode = mode;
  selected.request.abort();
  const request = new AbortController();
  selected.request = request;
  const { signal } = request;
  element('rank-link').setAttribute('aria-pressed', String(mode === 'link'));
  element('rank-catch').setAttribute('aria-pressed', String(mode === 'catch'));
  reload.hidden = true;
  list.replaceChildren();
  status.textContent = '순위를 불러오는 중이에요.';
  if (!leaders.open) leaders.showModal();
  if (location.protocol === 'file:') {
    status.textContent = '온라인으로 접속하면 전체 랭킹을 볼 수 있어요.';
    return;
  }
  // Android WebView 103 lacks AbortSignal.any. A timeout should still offer a retry.
  const timeout = window.setTimeout(() => request.abort(), 6000);
  try {
    const response = await fetch('/api/ranking?mode=' + mode, {
      signal,
      cache: 'no-store',
    });
    if (!response.ok) throw new Error('ranking unavailable');
    const data: IBoard = await response.json();
    if (signal.aborted) return;
    status.textContent = data.total
      ? '상위 ' + data.entries.length + '명 / 총 ' + data.total.toLocaleString('ko-KR') + '명'
      : '첫 기록의 주인공이 되어 보세요!';
    if (data.me) {
      keepBest(mode, data.me.score);
      status.textContent = '내 순위 ' + data.me.rank + '위 / ' + data.total.toLocaleString('ko-KR') + '명';
    }
    const rows = data.entries.map((row) => entry(row, row.mine));
    if (data.me && !data.entries.some((row) => row.mine)) rows.push(entry(data.me, true));
    list.replaceChildren(...rows);
    list.scrollTop = 0;
    void track('game_ranking_viewed', mode, { entry_count: data.entries.length, has_rank: Boolean(data.me) });
  } catch {
    if (selected.request !== request || !leaders.open) return;
    status.textContent = '순위를 불러오지 못했어요.';
    reload.hidden = false;
  } finally {
    window.clearTimeout(timeout);
  }
}

for (const mode of ['link', 'catch'] as const) {
  element('rank-' + mode).addEventListener('click', () => {
    void track('game_control_clicked', mode, { control: 'switch_ranking' });
    void openRanks(mode);
  });
}
element('close-ranks').addEventListener('click', () => leaders.close());
leaders.addEventListener('close', () => {
  selected.request.abort();
  void track('game_control_clicked', selected.mode, { control: 'close_ranking' });
});
reload.addEventListener('click', () => {
  void track('game_control_clicked', selected.mode, { control: 'retry_ranking' });
  void openRanks(selected.mode);
});

const upload = { current: null as ISubmission | null };
const retry = element('upload-retry');
const report = element('place');
export function clearReport() {
  upload.current = null;
  retry.hidden = true;
  report.textContent = '';
}

export async function submit(score: ISubmission) {
  upload.current = score;
  report.textContent = '점수를 확인하는 중이에요.';
  retry.hidden = true;
  const { mode } = score;
  try {
    const res = await send('finish', { token: score.token, actions: score.actions });
    if (res.status === 410 || res.status === 400) {
      if (upload.current === score)
        report.textContent =
          res.status === 410 ? '등록 시간이 지났거나 쿠키가 차단됐어요.' : '플레이 기록을 확인할 수 없어요.';
      void track('game_score_failed', mode, { retryable: false });
      return;
    }
    if (!res.ok) throw new Error('score unavailable');
    const data: IStanding & { best: number } = await res.json();
    keepBest(mode, data.best);
    void track('game_score_saved', mode, { rank: data.rank, is_personal_best: data.score === data.best });
    if (upload.current !== score) return;
    report.textContent =
      data.name + '　' + data.rank + '위\n최고 ' + data.best.toLocaleString('ko-KR') + '점';
  } catch {
    void track('game_score_failed', mode, { retryable: true });
    if (upload.current !== score) return;
    report.textContent = '점수를 등록하지 못했어요.';
    retry.hidden = false;
  }
}
retry.addEventListener('click', () => {
  if (!upload.current) return;
  void track('game_control_clicked', upload.current.mode, { control: 'retry_upload' });
  void submit(upload.current);
});
