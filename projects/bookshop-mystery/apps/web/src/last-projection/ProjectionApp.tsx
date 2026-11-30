import { lastProjectionPath } from '../case-routes';
import { createComparisonCase } from '../create-comparison-case';
import { LAST_PROJECTION_ID, lastProjection, lastProjectionCover } from './last-projection';
import { FilmComparison, FilmHolder, ProjectionLog } from './ProjectionEvidence';
import { ProjectionEnding, projectionFormId, ProjectionVerdict } from './ProjectionVerdict';

import './projection.css';

export const ProjectionApp = createComparisonCase({
  id: LAST_PROJECTION_ID,
  path: lastProjectionPath,
  cover: lastProjectionCover,
  briefing: lastProjection,
  clues: [
    { id: 'projection-log', label: '일지', action: '일지 보기', View: ProjectionLog },
    { id: 'film-holder', label: '끼우개', action: '끼우개 보기', View: FilmHolder },
    { id: 'film-comparison', label: '필름', action: '필름 비교', View: FilmComparison },
  ],
  formId: projectionFormId,
  Verdict: ProjectionVerdict,
  Ending: ProjectionEnding,
});
