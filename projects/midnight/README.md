# Midnight

은하수에 떠 있는 천문 시계로 한국 시간 기준 새해까지 남은 시간을 보여 준다. 화면을 누르면 그 자리에서 불꽃이 피어난다.

## 실행

Node.js 24와 Yarn 4.17.0을 사용한다. 저장소 루트에서 `yarn install --immutable` 후 `yarn workspace @side/midnight dev`를 실행하고 [로컬 화면](http://127.0.0.1:5179)을 연다. 로컬 주소는 같은 기기에서만 열린다.

- `yarn workspace @side/midnight build`로 만든 `apps/web/dist`는 도메인 루트에서 제공하는 정적 사이트다. 별도 API나 DB가 필요 없다.
- `yarn workspace @side/midnight check`는 ESLint, 타입 검사, Vitest, 프로덕션 빌드, Playwright를 순서대로 실행한다. 브라우저 검사는 Chromium과 전용 포트 4179를 사용한다.
- 컴퓨터의 시계에서 UTC+9 기준 현재 시각을 구한다. 표준시 서버와의 시차 보정은 지원하지 않는다. 기기 시간대와 관계없이 같은 순간에 새해가 되며, 대기 상태에서 돌아오면 시계에서 다시 계산한다.

## 카운트다운

초가 바뀔 때마다 바깥 눈금의 빛이 한 칸씩 움직인다. 새해까지 하루가 채 남지 않으면 시와 분, 초만 표시한다. 마지막 10초는 한 숫자씩 크게 표시한다. 자정부터 1분간 새해 인사와 불꽃놀이가 이어지고 00시 01분에 다음 해로 넘어간다. 미리보기는 10초와 축하 화면 6초로 구성된다. 종료 버튼이나 Escape로 돌아올 수 있다. 실제 마지막 10초가 되면 실시간 표시가 우선한다.

Three.js와 WebGL 2로 시계를 감싸는 별가루 궤도, 테두리의 반사광, 별똥별, 불꽃의 비행과 잔광을 그린다. 마지막 10초에는 숫자 주위로 빛이 돌고 자정이 되면 금빛 연도와 함께 하트 폭죽과 색종이가 나타난다. 그래픽 모듈을 가져오지 못하거나 WebGL 2를 사용할 수 없을 때는 Canvas 2D로 불꽃을 표시한다. 화면 시계와 음향은 같은 타임라인을 유지한다.

화면을 누르거나 폭죽 버튼에 키보드로 초점을 둔 뒤 Space 또는 Enter를 누르면 불꽃이 피어난다. 소리는 기본으로 꺼져 있다. 동작 줄이기 설정을 사용하면 불꽃은 정지된 모습으로 표시된다. 전체 화면 버튼은 해당 기능을 제공하는 브라우저에서만 보인다.

## 측정

`apps/web/.env.example`의 선택 항목인 `VITE_MIDNIGHT_AMPLITUDE_API_KEY`가 비어 있으면 SDK를 로드하지 않는다. [이벤트 목록](apps/web/src/analytics.ts)에 정의된 속성과 공통값 `service=midnight`, `timezone=Asia/Seoul`만 앱에서 전달한다. 자동 수집을 끄고 공유할 때 주소의 쿼리와 해시를 제외한다.

| 이벤트                                | 속성               |
| ------------------------------------- | ------------------ |
| `countdown_viewed`, `preview_started` | `year`             |
| `preview_ended`                       | `reason`           |
| `firework_launched`                   | `preview`          |
| `celebration_viewed`                  | `year`, `preview`  |
| `sound_toggled`, `fullscreen_toggled` | `enabled`          |
| `share_clicked`                       | `method`           |
| `share_result`                        | `method`, `result` |

공유 결과는 브라우저의 공유 또는 복사 요청이 끝난 상태를 나타낸다. 수신자의 확인을 뜻하지 않는다.

## 디자인

- [Minimal Full Timer](https://apps.apple.com/us/app/minimal-full-timer-desk-clock/id6746961798)의 큰 숫자 중심 구성을 참고해 소리와 전체 화면 조작을 모서리에 두었다. App Store 버전 기록에서 2025년 6월 9일 출시와 2025년 12월, 2026년 8월 업데이트를 확인했다.
- 연도와 마지막 10초에는 직접 그린 열 개의 숫자 윤곽을 조합한다. 시계 눈금과 빛의 위치는 화면 크기에 맞춰 조절한다.
- [배경과 생성 프롬프트](docs/backgrounds.md)에 화면 비율별 제작 내역이 있다.
