import { Fragment, useState } from 'react';

import { Button } from '@side/design-system';

import { trackEvent } from '../analytics';
import { filmIds, LAST_PROJECTION_ID, lastProjection, overlayFilms, type TFilmId } from './last-projection';

export function ProjectionLog() {
  return (
    <section className="projection-evidence" aria-labelledby="projection-log-title">
      <h1 id="projection-log-title">마지막 시험 영사</h1>
      <figure className="projection-document">
        <img src="/assets/last-projection-log.webp" width={960} height={640} alt="" />
        <figcaption>
          빛이 보인 칸은 <strong>{lastProjection.screen.join(', ')}</strong>이에요. 일지는 필름을 끼우는
          방향에 맞춰 그려져 있어요.
        </figcaption>
      </figure>
    </section>
  );
}

export function FilmHolder() {
  return (
    <section className="projection-evidence" aria-labelledby="film-holder-title">
      <h1 id="film-holder-title">필름 끼우개</h1>
      <figure className="projection-document">
        <img src="/assets/last-projection-holder.webp" width={960} height={640} alt="" />
        <figcaption>
          오른쪽 위 홈을 맞춰 필름 두 장을 겹쳐요. 같은 칸에 <strong>두 장 모두 구멍</strong>이 있을 때 그
          칸이 스크린에서 밝아져요.
        </figcaption>
      </figure>
    </section>
  );
}

function ProjectionBoard({ title, cells }: { title: string; cells: readonly string[] }) {
  return (
    <figure className="projection-board" aria-label={title}>
      <figcaption>{title}</figcaption>
      <div className="projection-grid" aria-hidden="true">
        <span />
        {lastProjection.columns.map((column) => (
          <span key={column}>{column}</span>
        ))}
        {lastProjection.rows.map((row) => (
          <Fragment key={row}>
            <span>{row}</span>
            {lastProjection.columns.map((column) => (
              <span
                key={column}
                className="projection-cell"
                data-lit={cells.includes(column + row) || undefined}
              />
            ))}
          </Fragment>
        ))}
      </div>
      <p>{cells.length ? cells.join(', ') : '빛이 들어온 칸 없음'}</p>
    </figure>
  );
}

export function FilmComparison() {
  const [selected, setSelected] = useState<TFilmId[]>([]);
  const first = selected[0];
  const second = selected[1];
  const projected =
    first && second ? overlayFilms(first, second) : selected.flatMap((film) => lastProjection.films[film]);

  const handleFilmSelection = (id: TFilmId) => {
    const isSelected = selected.includes(id);
    const next = isSelected ? selected.filter((film) => film !== id) : [...selected.slice(0, 1), id];
    setSelected(next);
    void trackEvent(
      'case_film_selection_changed',
      { film_id: id, selected: !isSelected, selected_count: next.length },
      LAST_PROJECTION_ID,
    );
  };

  return (
    <section className="projection-evidence" aria-labelledby="film-comparison-title">
      <h1 id="film-comparison-title">필름 두 장 겹치기</h1>
      <p className="projection-instruction">
        두 장을 골라 기록과 대조하세요. 다른 필름을 누르면 두 번째 필름을 바꿔요.
      </p>
      <div className="projection-choices" role="group" aria-label="필름 선택">
        {filmIds.map((film) => (
          <Button
            key={film}
            type="button"
            size="md"
            variant={selected.includes(film) ? 'secondary' : 'ghost'}
            aria-label={film + '번 필름'}
            aria-pressed={selected.includes(film)}
            onClick={() => handleFilmSelection(film)}
          >
            {film}번
          </Button>
        ))}
      </div>
      <div className="projection-comparison">
        <ProjectionBoard title="영사 일지" cells={lastProjection.screen} />
        <div aria-live="polite" aria-atomic="true">
          <ProjectionBoard title={second ? '겹친 결과' : '필름 미리보기'} cells={projected} />
        </div>
      </div>
    </section>
  );
}
