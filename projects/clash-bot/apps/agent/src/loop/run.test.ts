import { mkdir, mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

import dayjs from 'dayjs';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';

import { arenaControl } from '../arena/process.ts';
import { superviseUntilStopped } from './run.ts';
import { loopControl, readLoopState, saveLoopState, startedState } from './state.ts';

// 점검은 상태를 그대로 둔다. 자가대국을 실제로 띄우지 않고 시작과 정지만 확인한다.
vi.mock('./supervisor.ts', () => ({ tick: async (_dataDir: string, state: unknown) => state }));

const dataDir = { path: '' };
beforeEach(async () => {
  dataDir.path = await mkdtemp(join(tmpdir(), 'clash-loop-run-'));
  // 앞선 감독이 띄운 자가대국 대신, 살아 있는 것이 확실한 이 프로세스를 소유자로 둔다.
  await mkdir(arenaControl(dataDir.path), { recursive: true });
  await writeFile(
    join(arenaControl(dataDir.path), 'lock.json'),
    JSON.stringify({ pid: process.pid, id: 'arena-run' }),
  );
});
afterEach(async () => rm(dataDir.path, { recursive: true, force: true }));

async function runUntilSignal(signal: 'SIGINT' | 'SIGHUP') {
  const before = new Set(process.listeners(signal));
  const finished = superviseUntilStopped(dataDir.path, { keepAwake: false });
  await vi.waitFor(async () =>
    expect(JSON.parse(await readFile(join(loopControl(dataDir.path), 'status.json'), 'utf8')).phase).toBe(
      'running',
    ),
  );
  const added = process.listeners(signal).filter((listener) => !before.has(listener));
  expect(added).toHaveLength(1);
  for (const listener of added) listener(signal);
  await finished;
}
const arenaStop = () => readFile(join(arenaControl(dataDir.path), 'stop.json'), 'utf8');

it('keeps the self-play an earlier supervisor left running and stops it together', async () => {
  const stored = startedState(null, dayjs().toISOString(), process.pid);
  await saveLoopState(dataDir.path, stored);
  await runUntilSignal('SIGINT');
  expect((await readLoopState(dataDir.path))?.arena.startedPid).toBe(process.pid);
  expect(JSON.parse(await arenaStop())).toMatchObject({ id: 'arena-run' });
});

it('leaves self-play started by someone else alone', async () => {
  await runUntilSignal('SIGINT');
  await expect(arenaStop()).rejects.toMatchObject({ code: 'ENOENT' });
});

it('stops in order when the terminal closes', async () => {
  await saveLoopState(dataDir.path, startedState(null, dayjs().toISOString(), process.pid));
  await runUntilSignal('SIGHUP');
  const status = JSON.parse(await readFile(join(loopControl(dataDir.path), 'status.json'), 'utf8'));
  expect(status.phase).toBe('stopped');
  expect(JSON.parse(await arenaStop())).toMatchObject({ id: 'arena-run' });
});
