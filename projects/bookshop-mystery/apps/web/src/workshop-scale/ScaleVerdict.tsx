import { useState, type FormEvent } from 'react';

import { trackEvent } from '../analytics';
import { firstMismatchedPhoto, isScaleRecord, scaleRecords, WORKSHOP_SCALE_ID } from './workshop-scale';

export const workshopScaleFormId = 'workshop-scale-verdict';

export function ScaleVerdict({ onSolved }: { onSolved: () => void }) {
  const [feedback, setFeedback] = useState('');

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const record = new FormData(event.currentTarget).get('record');
    if (!isScaleRecord(record)) return;
    void trackEvent('case_answer_submitted', {}, WORKSHOP_SCALE_ID);
    const mismatch = firstMismatchedPhoto(record);
    if (!mismatch) {
      onSolved();
      return;
    }
    setFeedback(
      mismatch === 'first'
        ? '처음 위치에서 막대가 수평이었는지 먼저 확인해 보세요.'
        : '둘 다 한 칸 옮기면, 사진처럼 상자 쪽이 내려가는지 확인해 보세요.',
    );
  };

  return (
    <section className="scale-evidence" aria-labelledby="scale-verdict-title">
      <h1 id="scale-verdict-title">사진과 맞는 메모는?</h1>
      <form id={workshopScaleFormId} className="scale-verdict" onSubmit={handleSubmit}>
        <label>
          작업 메모
          <select name="record" defaultValue="" required>
            <option value="" disabled>
              메모 선택
            </option>
            {scaleRecords.map((record) => (
              <option key={record} value={record}>
                {record}번
              </option>
            ))}
          </select>
        </label>
        {feedback && <p role="status">{feedback}</p>}
      </form>
    </section>
  );
}

export function ScaleEnding() {
  const match = scaleRecords.find((record) => !firstMismatchedPhoto(record));
  return (
    <section className="scale-evidence" aria-labelledby="scale-ending-title">
      <h1 id="scale-ending-title">마지막 시험을 재현했어요</h1>
      <figure className="scale-document">
        <img src="/assets/workshop-scale-solution.webp" width={960} height={570} alt="" />
        <figcaption>
          <strong>{match}번 메모</strong>대로 걸면 처음에는 수평이에요. 둘 다 한 칸 옮길 때 가벼운 상자가
          막대를 기울이는 효과는 기준추보다 적게 줄어서 상자 쪽이 내려갔어요.
        </figcaption>
      </figure>
    </section>
  );
}
