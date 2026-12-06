import { useState } from 'react';

import { Button } from '@side/design-system';

import { trackEvent } from '../analytics';
import {
  scalePhaseLabels,
  scalePhases,
  scaleRecords,
  scaleTiltLabels,
  scaleTrial,
  WORKSHOP_SCALE_ID,
  workshopScale,
  type TScalePhase,
  type TScaleRecord,
} from './workshop-scale';

const hookOffsets = [-4, -3, -2, -1, 1, 2, 3, 4];

export function ScalePhotos() {
  return (
    <section className="scale-evidence" aria-labelledby="scale-photos-title">
      <h1 id="scale-photos-title">저울 사진 두 장</h1>
      <figure className="scale-document">
        <img src="/assets/workshop-scale-photos.webp" width={960} height={570} alt="" />
        <figcaption>
          처음에는 막대가 수평이었어요. 두 번째 사진에는 왼쪽의 상자 쪽이 내려갔어요. 막대만 찍혀 있어 어느
          고리를 썼는지는 메모를 봐야 해요.
        </figcaption>
      </figure>
    </section>
  );
}

export function ScaleNotes() {
  return (
    <section className="scale-evidence" aria-labelledby="scale-notes-title">
      <h1 id="scale-notes-title">섞인 작업 메모</h1>
      <p>
        오른쪽에는 {workshopScale.reference.grams}g 기준추를 중심에서 {workshopScale.reference.slot}칸 떨어진
        고리에 걸었어요. 두 번째 사진은 상자와 추를 둘 다 중심 쪽으로 한 칸 옮긴 뒤 찍었어요.
      </p>
      <table className="scale-notes">
        <caption className="sr-only">작업 메모의 상자 무게와 처음 위치</caption>
        <thead>
          <tr>
            <th scope="col">작업 메모</th>
            <th scope="col">상자 무게</th>
            <th scope="col">처음 위치</th>
          </tr>
        </thead>
        <tbody>
          {scaleRecords.map((record) => (
            <tr key={record}>
              <th scope="row">{record}번</th>
              <td>{workshopScale.records[record].grams}g</td>
              <td>중심에서 {workshopScale.records[record].slot}칸</td>
            </tr>
          ))}
        </tbody>
      </table>
      <p>같은 무게를 중심에서 멀리 걸수록 저울이 더 기울어요.</p>
    </section>
  );
}

export function ScaleComparison() {
  const [record, setRecord] = useState<TScaleRecord>('1');
  const [phase, setPhase] = useState<TScalePhase>('first');
  const trial = scaleTrial(record, phase);

  const handleRecord = (choice: TScaleRecord) => {
    if (choice === record) return;
    setRecord(choice);
    void trackEvent('case_scale_record_selected', { record_id: choice }, WORKSHOP_SCALE_ID);
  };

  const handlePhase = (choice: TScalePhase) => {
    if (choice === phase) return;
    setPhase(choice);
    void trackEvent('case_scale_trial_changed', { phase: choice }, WORKSHOP_SCALE_ID);
  };

  return (
    <section className="scale-evidence" aria-labelledby="scale-trial-title">
      <h1 id="scale-trial-title">메모대로 저울에 걸기</h1>
      <div className="scale-options scale-record-options" role="group" aria-label="작업 메모 선택">
        {scaleRecords.map((choice) => (
          <Button
            key={choice}
            type="button"
            variant="secondary"
            aria-pressed={choice === record}
            onClick={() => handleRecord(choice)}
          >
            {choice}번
          </Button>
        ))}
      </div>
      <div className="scale-options scale-phase-options" role="group" aria-label="사진 속 위치">
        {scalePhases.map((choice) => (
          <Button
            key={choice}
            type="button"
            variant="secondary"
            aria-pressed={choice === phase}
            onClick={() => handlePhase(choice)}
          >
            {scalePhaseLabels[choice]}
          </Button>
        ))}
      </div>
      <figure className="scale-result" aria-label="저울 재현 결과">
        <div className="scale-diagram" data-tilt={trial.tilt} aria-hidden="true">
          <div className="scale-fulcrum" />
          <div className="scale-beam">
            {hookOffsets.map((offset) => (
              <i key={offset} style={{ left: 50 + offset * 10 + '%' }} />
            ))}
            <span className="scale-box-tag" style={{ left: 50 - trial.boxSlot * 10 + '%' }}>
              상자
            </span>
            <span className="scale-reference-tag" style={{ left: 50 + trial.referenceSlot * 10 + '%' }}>
              기준추
            </span>
          </div>
        </div>
        <figcaption aria-live="polite">
          <strong>{scaleTiltLabels[trial.tilt]}</strong>
          <span>
            상자 {trial.box.grams}g, {trial.boxSlot}칸 / 기준추 {trial.reference.grams}g,{' '}
            {trial.referenceSlot}칸
          </span>
        </figcaption>
      </figure>
      <p className="scale-observation">사진은 처음 수평, 한 칸 뒤에는 상자 쪽이 내려갔어요.</p>
    </section>
  );
}
