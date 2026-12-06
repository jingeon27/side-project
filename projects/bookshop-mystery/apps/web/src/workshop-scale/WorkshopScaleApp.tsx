import { workshopScalePath } from '../case-routes';
import { createComparisonCase } from '../create-comparison-case';
import { ScaleComparison, ScaleNotes, ScalePhotos } from './ScaleEvidence';
import { ScaleEnding, ScaleVerdict, workshopScaleFormId } from './ScaleVerdict';
import { WORKSHOP_SCALE_ID, workshopScale, workshopScaleCover } from './workshop-scale';

import './workshop-scale.css';

export const WorkshopScaleApp = createComparisonCase({
  id: WORKSHOP_SCALE_ID,
  path: workshopScalePath,
  cover: workshopScaleCover,
  briefing: workshopScale,
  clues: [
    { id: 'scale-photos', label: '사진', action: '사진 보기', View: ScalePhotos },
    { id: 'scale-notes', label: '메모', action: '메모 보기', View: ScaleNotes },
    { id: 'scale-trial', label: '저울', action: '저울 시험', View: ScaleComparison },
  ],
  formId: workshopScaleFormId,
  Verdict: ScaleVerdict,
  Ending: ScaleEnding,
});
