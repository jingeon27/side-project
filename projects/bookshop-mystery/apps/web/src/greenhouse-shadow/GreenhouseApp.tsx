import { greenhouseShadowPath } from '../case-routes';
import { createComparisonCase } from '../create-comparison-case';
import { GREENHOUSE_SHADOW_ID, greenhouseShadow, greenhouseShadowCover } from './greenhouse-shadow';
import { GreenhousePlan, LampComparison, ShadowPhoto } from './GreenhouseEvidence';
import { GreenhouseEnding, greenhouseFormId, GreenhouseVerdict } from './GreenhouseVerdict';

import './greenhouse-shadow.css';

export const GreenhouseApp = createComparisonCase({
  id: GREENHOUSE_SHADOW_ID,
  path: greenhouseShadowPath,
  cover: greenhouseShadowCover,
  briefing: greenhouseShadow,
  clues: [
    { id: 'shadow-photo', label: '사진', action: '사진 보기', View: ShadowPhoto },
    { id: 'greenhouse-plan', label: '배치도', action: '배치도 보기', View: GreenhousePlan },
    { id: 'lamp-comparison', label: '그림자', action: '그림자 비교', View: LampComparison },
  ],
  formId: greenhouseFormId,
  Verdict: GreenhouseVerdict,
  Ending: GreenhouseEnding,
});
