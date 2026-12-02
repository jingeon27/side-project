import { useState, type FormEvent } from 'react';

import { trackEvent } from '../analytics';
import {
  GREENHOUSE_SHADOW_ID,
  greenhouseShadow,
  isLampStand,
  lampStands,
  readShadow,
  shadowMatchesPhoto,
} from './greenhouse-shadow';

export const greenhouseFormId = 'greenhouse-shadow-verdict';

export function GreenhouseVerdict({ onSolved }: { onSolved: () => void }) {
  const [feedback, setFeedback] = useState('');

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const stand = new FormData(event.currentTarget).get('stand');
    if (!isLampStand(stand)) return;

    void trackEvent('case_answer_submitted', {}, GREENHOUSE_SHADOW_ID);
    if (shadowMatchesPhoto(stand)) {
      onSolved();
      return;
    }

    const shadow = readShadow(stand);
    setFeedback(
      shadow.aSide !== greenhouseShadow.photo.aSide
        ? 'A봉 끝이 받침의 어느 쪽에 찍혔는지 다시 확인해 보세요.'
        : 'B봉 끝이 사진과 같은 배수선에 닿는지 확인해 보세요.',
    );
  };

  return (
    <section className="shadow-evidence" aria-labelledby="greenhouse-verdict-title">
      <h1 id="greenhouse-verdict-title">점검등은 어디에 있었을까요?</h1>
      <form id={greenhouseFormId} className="shadow-verdict" onSubmit={handleSubmit}>
        <label>
          받침대
          <select name="stand" defaultValue="" required>
            <option value="" disabled>
              받침대 선택
            </option>
            {lampStands.map((stand) => (
              <option key={stand} value={stand}>
                {stand}번 {greenhouseShadow.stands[stand].label}
              </option>
            ))}
          </select>
        </label>
        {feedback && <p role="status">{feedback}</p>}
      </form>
    </section>
  );
}

export function GreenhouseEnding() {
  const stand = lampStands.find(shadowMatchesPhoto);
  return (
    <section className="shadow-evidence" aria-labelledby="greenhouse-ending-title">
      <h1 id="greenhouse-ending-title">두 그림자의 자리를 찾았어요</h1>
      {stand && (
        <figure className="shadow-figure">
          <img src={`/assets/greenhouse-shadow-stand-${stand}.webp`} width={960} height={570} alt="" />
          <figcaption>
            경비는{' '}
            <strong>
              {stand}번 {greenhouseShadow.stands[stand].label}
            </strong>
            에서 온실 온도를 확인했어요. 그 자리에 등불을 걸면 A봉 끝이 왼쪽으로 뻗고 B봉 끝은 배수선까지
            닿아요.
          </figcaption>
        </figure>
      )}
    </section>
  );
}
