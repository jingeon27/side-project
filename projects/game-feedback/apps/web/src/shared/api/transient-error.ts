import { ApiError } from '@game-feedback/sdk';

/**
 * 연결·서버·요청 제한처럼 잠시 뒤 다시 조회하면 풀리는 오류. 이미 보여 준 데이터와 작성 중인 초안은 그대로 둔다.
 * 인증·권한·요청·응답 계약 오류는 화면을 유지할 근거가 없으므로 포함하지 않는다.
 */
export function isTransientError(error: unknown) {
  return (
    error instanceof ApiError &&
    ((error.status === 0 && error.errorCode === 'NETWORK_ERROR') ||
      [408, 429].includes(error.status) ||
      (error.status >= 500 && error.status < 600))
  );
}
