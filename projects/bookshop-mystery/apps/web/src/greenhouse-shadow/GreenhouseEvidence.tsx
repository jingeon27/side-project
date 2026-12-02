import { useState } from 'react';

import { Button } from '@side/design-system';

import { trackEvent } from '../analytics';
import {
  GREENHOUSE_SHADOW_ID,
  greenhouseShadow,
  lampStands,
  readShadow,
  type TLampStand,
} from './greenhouse-shadow';

export function ShadowPhoto() {
  return (
    <section className="shadow-evidence" aria-labelledby="shadow-photo-title">
      <h1 id="shadow-photo-title">밤 11시 48분 사진</h1>
      <figure className="shadow-figure">
        <img src="/assets/greenhouse-shadow-photo.webp" width={960} height={570} alt="" />
        <figcaption>
          물방울 때문에 그림자 두 부분만 읽혀요. A봉 끝은 받침의 왼쪽에 있고, B봉 끝은 배수선에 닿아 있어요.
        </figcaption>
      </figure>
    </section>
  );
}

export function GreenhousePlan() {
  return (
    <section className="shadow-evidence" aria-labelledby="greenhouse-plan-title">
      <h1 id="greenhouse-plan-title">점검등을 걸 수 있는 네 자리</h1>
      <figure className="shadow-figure">
        <img src="/assets/greenhouse-shadow-floor.webp" width={960} height={570} alt="" />
        <figcaption>점검등은 한 개였어요. 받침대 네 곳의 높이는 같아요.</figcaption>
      </figure>
      <ol className="shadow-stand-list" aria-label="받침대 위치">
        {lampStands.map((stand) => (
          <li key={stand}>{greenhouseShadow.stands[stand].label}</li>
        ))}
      </ol>
    </section>
  );
}

export function LampComparison() {
  const [stand, setStand] = useState<TLampStand>('1');
  const shadow = readShadow(stand);
  const changeStand = (choice: TLampStand) => {
    if (stand === choice) return;
    setStand(choice);
    void trackEvent('case_lamp_position_selected', { stand_id: choice }, GREENHOUSE_SHADOW_ID);
  };

  return (
    <section className="shadow-evidence" aria-labelledby="lamp-comparison-title">
      <h1 id="lamp-comparison-title">점검등 위치 바꾸기</h1>
      <div className="shadow-choices" role="group" aria-label="점검등 받침대">
        {lampStands.map((choice) => (
          <Button
            key={choice}
            type="button"
            variant="secondary"
            aria-label={choice + '번 ' + greenhouseShadow.stands[choice].label}
            aria-pressed={stand === choice}
            onClick={() => changeStand(choice)}
          >
            {choice}번
          </Button>
        ))}
      </div>
      <figure className="shadow-figure shadow-result" aria-label="그림자 비교 결과">
        <img src={`/assets/greenhouse-shadow-stand-${stand}.webp`} width={960} height={570} alt="" />
        <figcaption aria-live="polite">
          <strong>A봉</strong> {shadow.aSide === 'left' ? '왼쪽' : '오른쪽'} <strong>B봉</strong>{' '}
          {shadow.bReachesDrain ? '배수선에 닿음' : '배수선 앞에서 끝남'}
        </figcaption>
      </figure>
      <p className="shadow-reference">사진에는 A봉이 왼쪽, B봉이 배수선까지 찍혔어요.</p>
    </section>
  );
}
