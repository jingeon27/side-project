import { spawnSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

import { describe, expect, it } from 'vitest';

import { failedChecks, isProductionRun, requiredChecks, selectServices } from './service-ci';

describe('service CI selection and release gate', () => {
  it.each([
    ['push', 'refs/heads/main', true],
    ['workflow_dispatch', 'refs/heads/main', true],
    ['push', 'refs/heads/develop', false],
    ['workflow_dispatch', 'refs/heads/develop', false],
    ['workflow_dispatch', 'refs/heads/feat/example', false],
    ['pull_request', 'refs/heads/main', false],
    ['pull_request', 'refs/pull/1/merge', false],
    ['push', 'refs/tags/main', false],
    ['schedule', 'refs/heads/main', false],
    [undefined, undefined, false],
  ])('%s · %s에서 운영 배포 허용 여부는 %s여야 한다', (eventName, ref, expected) => {
    expect(isProductionRun({ eventName, ref })).toBe(expected);
  });

  it.each([
    ['push', 'refs/heads/main', 'true'],
    ['push', 'refs/heads/develop', 'false'],
    ['pull_request', 'refs/heads/main', 'false'],
  ])('선택 CLI가 %s · %s의 운영 판정을 workflow output으로 전달해야 한다', (eventName, ref, production) => {
    const directory = mkdtempSync(join(tmpdir(), 'service-ci-'));
    const event = join(directory, 'event.json');
    const output = join(directory, 'output');
    writeFileSync(event, '{}');
    try {
      const result = spawnSync(
        process.execPath,
        [new URL('./service-ci.ts', import.meta.url).pathname, 'select'],
        {
          encoding: 'utf8',
          env: {
            ...process.env,
            GITHUB_EVENT_NAME: eventName,
            GITHUB_REF: ref,
            GITHUB_EVENT_PATH: event,
            GITHUB_OUTPUT: output,
          },
        },
      );
      expect(result.status, result.stderr).toBe(0);
      expect(readFileSync(output, 'utf8')).toContain(`production=${production}\n`);
    } finally {
      rmSync(directory, { recursive: true, force: true });
    }
  });

  it.each([
    ['projects/game-feedback/apps/web/src/page.tsx', true, false, false, false, false, false, false],
    ['projects/photo-contest/apps/api/src/post.ts', false, true, false, false, false, false, false],
    ['packages/design-system/src/button.tsx', true, true, true, true, true, true, true],
    ['deploy/shared-instance/scripts/service.sh', true, true, true, true, true, true, true],
    ['.github/workflows/services.yml', true, true, true, true, true, true, true],
    ['yarn.lock', true, true, true, true, true, true, true],
    ['projects/blog/package.json', false, false, false, false, false, false, false],
    ['README.md', false, false, false, false, false, false, false],
    ['projects/story-studio/.env.example', false, false, true, false, false, false, false],
    ['projects/bookshop-mystery/apps/web/index.html', false, false, false, true, false, false, false],
    ['projects/deokdam/apps/web/.env.example', false, false, false, false, true, false, false],
    ['projects/fruit-tide/apps/web/src/worker.ts', false, false, false, false, false, true, false],
    ['projects/new-year/apps/web/src/card.ts', false, false, false, false, false, false, true],
  ])(
    '%s selects only affected services',
    (file, gameFeedback, photoContest, storyStudio, bookshopMystery, deokdam, fruitTide, newYear) => {
      expect(selectServices({ files: [file] })).toEqual({
        gameFeedback,
        photoContest,
        storyStudio,
        bookshopMystery,
        deokdam,
        fruitTide,
        newYear,
      });
    },
  );

  it('a move between projects selects both the deleted and added paths', () => {
    expect(
      selectServices({ files: ['projects/game-feedback/old.ts', 'projects/photo-contest/new.ts'] }),
    ).toEqual({
      gameFeedback: true,
      photoContest: true,
      storyStudio: false,
      bookshopMystery: false,
      deokdam: false,
      fruitTide: false,
      newYear: false,
    });
  });

  it('an unknown base or manual run selects every service', () => {
    expect(selectServices({ files: [], forceAll: true })).toEqual({
      gameFeedback: true,
      photoContest: true,
      storyStudio: true,
      bookshopMystery: true,
      deokdam: true,
      fruitTide: true,
      newYear: true,
    });
  });

  it('a selected failure, cancellation, skip or missing result blocks publication', () => {
    const selection = {
      gameFeedback: true,
      photoContest: true,
      storyStudio: false,
      bookshopMystery: false,
      deokdam: false,
      fruitTide: false,
      newYear: false,
    };
    const success = Object.fromEntries(requiredChecks(selection).map((name) => [name, 'success']));
    expect(failedChecks({ selection, results: success })).toEqual([]);
    for (const result of ['failure', 'cancelled', 'skipped', 'undefined']) {
      expect(failedChecks({ selection, results: { ...success, 'pc-containers': result } })).toEqual([
        'pc-containers',
      ]);
    }
    expect(failedChecks({ selection, results: {} })).toContain('selection');
  });

  it('unaffected service checks may be skipped but shared image verification is required', () => {
    const selection = {
      gameFeedback: true,
      photoContest: false,
      storyStudio: false,
      bookshopMystery: false,
      deokdam: false,
      fruitTide: false,
      newYear: false,
    };
    const results = Object.fromEntries(requiredChecks(selection).map((name) => [name, 'success']));
    expect(failedChecks({ selection, results: { ...results, 'pc-verify': 'skipped' } })).toEqual([]);
    expect(failedChecks({ selection, results: { ...results, 'shared-contract': 'skipped' } })).toEqual([
      'shared-contract',
    ]);
  });
  it('선택 결과가 없으면 빈 검사 목록을 성공으로 처리하지 않아야 한다', () => {
    const result = spawnSync(
      process.execPath,
      [new URL('./service-ci.ts', import.meta.url).pathname, 'verify'],
      {
        encoding: 'utf8',
        env: {
          ...process.env,
          CI_NEEDS: JSON.stringify({ selection: { result: 'success', outputs: {} } }),
          GITHUB_STEP_SUMMARY: '',
        },
      },
    );
    expect(result.status).not.toBe(0);
    expect(result.stderr).toContain('selection');
  });
  it('로컬 창작 스튜디오만 선택되면 해당 검사의 실패와 생략을 차단한다', () => {
    const selection = {
      gameFeedback: false,
      photoContest: false,
      storyStudio: true,
      bookshopMystery: false,
      deokdam: false,
      fruitTide: false,
      newYear: false,
    };
    expect(requiredChecks(selection)).toEqual(['selection', 'story-studio']);
    expect(failedChecks({ selection, results: { selection: 'success', 'story-studio': 'skipped' } })).toEqual(
      ['story-studio'],
    );
    expect(failedChecks({ selection, results: { selection: 'success', 'story-studio': 'success' } })).toEqual(
      [],
    );
  });
  it('새벽 기록실 웹 검사가 실패하거나 생략되면 Pages 배포를 차단한다', () => {
    const selection = {
      gameFeedback: false,
      photoContest: false,
      storyStudio: false,
      bookshopMystery: true,
      deokdam: false,
      fruitTide: false,
      newYear: false,
    };
    expect(requiredChecks(selection)).toEqual(['selection', 'bookshop-verify']);
    for (const result of ['failure', 'cancelled', 'skipped']) {
      expect(
        failedChecks({ selection, results: { selection: 'success', 'bookshop-verify': result } }),
      ).toEqual(['bookshop-verify']);
    }
  });
  it('덕담집이 선택되면 Linux 이미지 검증 성공을 요구한다', () => {
    const selection = selectServices({ files: ['projects/deokdam/apps/web/Dockerfile'] });
    expect(requiredChecks(selection)).toEqual(['selection', 'deokdam-verify']);
    expect(
      failedChecks({ selection, results: { selection: 'success', 'deokdam-verify': 'skipped' } }),
    ).toEqual(['deokdam-verify']);
  });
  it('과일섬만 변경하면 게임과 랭킹 검사가 성공해야 통과한다', () => {
    const selection = selectServices({ files: ['projects/fruit-tide/apps/web/drizzle/0001.sql'] });
    expect(requiredChecks(selection)).toEqual(['selection', 'fruit-tide-verify']);
    const results = { selection: 'success' };
    expect(failedChecks({ selection, results })).toEqual(['fruit-tide-verify']);
    for (const result of ['failure', 'cancelled', 'skipped', 'success']) {
      expect(failedChecks({ selection, results: { ...results, 'fruit-tide-verify': result } })).toEqual(
        result === 'success' ? [] : ['fruit-tide-verify'],
      );
    }
  });
  it('새해우체국만 변경하면 카드 검사가 성공해야 통과한다', () => {
    const selection = selectServices({ files: ['projects/new-year/apps/web/src/card.ts'] });
    expect(requiredChecks(selection)).toEqual(['selection', 'new-year-verify']);
    for (const result of ['failure', 'cancelled', 'skipped', 'success']) {
      expect(
        failedChecks({ selection, results: { selection: 'success', 'new-year-verify': result } }),
      ).toEqual(result === 'success' ? [] : ['new-year-verify']);
    }
  });
});
