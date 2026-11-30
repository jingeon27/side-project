import { useState, type FormEvent } from 'react';

import { trackEvent } from '../analytics';
import {
  filmIds,
  isFilmId,
  LAST_PROJECTION_ID,
  lastProjection,
  lastProjectionCover,
  matchesProjection,
  matchingFilms,
  overlayFilms,
} from './last-projection';

export const projectionFormId = 'last-projection-verdict';

export function ProjectionVerdict({ onSolved }: { onSolved: () => void }) {
  const [feedback, setFeedback] = useState('');

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const choices = new FormData(event.currentTarget);
    const first = choices.get('first');
    const second = choices.get('second');
    if (!isFilmId(first) || !isFilmId(second)) return;
    if (first === second) {
      setFeedback('서로 다른 필름 두 장을 골라 주세요.');
      return;
    }

    void trackEvent('case_answer_submitted', {}, LAST_PROJECTION_ID);
    const light = overlayFilms(first, second);
    if (matchesProjection(light)) {
      onSolved();
      return;
    }

    const extra = light.find((cell) => !lastProjection.screen.includes(cell));
    const missing = lastProjection.screen.find((cell) => !light.includes(cell));
    setFeedback(
      extra
        ? extra + ' 칸에도 빛이 생겨요. 일지에서 그 칸이 밝았는지 확인해 보세요.'
        : missing + ' 칸이 어두워요. 그 칸에 두 필름 모두 구멍이 있는지 확인해 보세요.',
    );
  };

  return (
    <section className="projection-evidence" aria-labelledby="projection-verdict-title">
      <h1 id="projection-verdict-title">그날 사용한 필름은?</h1>
      <form id={projectionFormId} className="projection-verdict" onSubmit={handleSubmit}>
        <label>
          필름 하나
          <select name="first" defaultValue="" required>
            <option value="" disabled>
              필름 선택
            </option>
            {filmIds.map((film) => (
              <option key={film} value={film}>
                {film}번 필름
              </option>
            ))}
          </select>
        </label>
        <label>
          겹칠 필름
          <select name="second" defaultValue="" required>
            <option value="" disabled>
              필름 선택
            </option>
            {filmIds.map((film) => (
              <option key={film} value={film}>
                {film}번 필름
              </option>
            ))}
          </select>
        </label>
        {feedback && <p role="status">{feedback}</p>}
      </form>
    </section>
  );
}

export function ProjectionEnding() {
  return (
    <section className="projection-evidence" aria-labelledby="projection-ending-title">
      <h1 id="projection-ending-title">마지막 영사를 재현했어요</h1>
      <figure className="projection-document">
        <img src={lastProjectionCover} width={1536} height={1024} alt="" />
        <figcaption>
          <strong>{matchingFilms.map((film) => film + '번').join('과 ')} 필름</strong>을 겹치면{' '}
          {lastProjection.screen.join(', ')} 세 칸에서 빛이 보여요. 일지에 남은 세 점과 같은 자리예요.
        </figcaption>
      </figure>
    </section>
  );
}
