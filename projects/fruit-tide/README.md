# 포포의 과일섬

[포포의 과일섬 플레이](https://popos-fruit-island.observantsun5.chatgpt.site)에서 로그인 없이 **과일 잇기**나 **바다 캐치**를 고르고 **게임 시작**을 누른다. 두 게임은 제한 시간 안에 얻은 점수로 각각 순위를 매긴다.

앱 빌드와 스토어 출시 절차는 [iPhone·iPad 배포 가이드](apps/ios/README.md)와 [Android 배포 가이드](apps/android/README.md)에 정리했다. 게임 화면과 조작 코드는 웹과 두 앱이 공유한다.

## 과일 잇기 (60초)

같은 과일 3개 이상을 가로, 세로, 대각선으로 잇고 손을 뗀다. 직전 칸으로 돌아가면 한 칸씩 취소된다. 처음에는 가운데 딸기 3개를 가로로 이어 보자.

- 지운 과일마다 10점, 직접 이은 길이에 따라 `5 × (길이 − 3)²`점을 더한다. 6개 이상 이으면 마지막 칸을 중심으로 주변 8칸까지 터진다.
- 3초 안에 다시 수확하면 콤보 보너스가 10점씩 늘어 한 번에 최대 40점을 더 받는다.
- 망치는 선택한 칸과 그 주변을, 무지개는 선택한 종류 전체를 지운다. 섞기는 자리만 바꾸고 콤보를 초기화한다. 각 도구는 한 판에 한 번씩 쓸 수 있다.
- 키보드로는 방향키로 이동하고 Space로 잇는다. Backspace로 한 칸 되돌리고 Enter로 수확한다. Esc로 선택을 취소한다.

## 바다 캐치 (45초)

게임판이나 아래 막대를 좌우로 밀어 바구니를 움직인다. 마우스로 끌거나 좌우 방향키를 써도 된다. 첫 조작부터 과일과 별을 받을 수 있다.

- 과일은 20점, 별은 100점이다. 연속으로 받으면 다음 수확의 보너스가 5점씩 늘어 최대 50점까지 붙는다.
- 과일이나 별을 놓치면 콤보가 끊긴다. 성게를 받으면 콤보가 끊기고 60점을 잃는다. 점수는 0점 아래로 내려가지 않는다.

## 익명 랭킹과 저장

**랭킹**에서 게임별 상위 20명과 내 순위를 본다. 브라우저마다 자동으로 별명이 정해진다. 한 게임에서 같은 플레이어의 최고점만 남기며, 동점이면 먼저 달성한 기록이 앞선다. 0점은 순위에 올리지 않는다.

- 운영 서버는 임의 식별자를 담은 `__Host-popo` 쿠키를 설정한다. `HttpOnly`, `Secure`, `SameSite=Lax`를 적용하며 마지막 발급부터 1년간 유효하다. 쿠키를 지우거나 다른 브라우저를 쓰면 새 플레이어로 시작한다. 기존 순위는 서버에 남는다.
- 서버는 게임을 시작할 때마다 토큰과 난수 시드를 발급한다. 한 플레이어가 두 게임을 합쳐 1분에 12판까지 랭킹에 도전할 수 있다. 종료 시 서버가 시드와 조작 기록으로 점수를 다시 계산한다. 일시 정지 시간을 포함해 발급 후 15분까지 제출할 수 있다. 전송이 일시적으로 실패하면 결과 화면에서 **점수 다시 등록**을 누른다. 같은 판은 한 번만 반영된다.
- Cloudflare D1의 `game_runs`에는 식별자 해시, 게임 종류, 토큰, 시드, 시각과 판정 점수를 둔다. 만료된 판은 다음 게임 시작 때마다 최대 24건씩 정리한다. `player_bests`에는 게임별 식별자 해시와 최고점, 달성 시각을 유지한다. 조작 기록 원본은 DB에 저장하지 않는다.
- 게임별 기기 최고점과 소리 설정은 브라우저의 로컬 저장소에 둔다. 사이트 데이터를 지우면 기기 기록도 사라진다. 단일 HTML 파일을 열거나 서버에서 시작 토큰을 받지 못하면 연습 모드로 플레이한다. 연습 점수는 공개 랭킹에 등록되지 않는다.

## 로컬 실행과 검증

저장소 루트에서 Node 24와 Yarn 4.17.0으로 실행한다.

```sh
yarn workspace @side/fruit-tide dev
yarn workspace @side/fruit-tide check
yarn workspace @side/fruit-tide test:e2e
yarn workspace @side/fruit-tide build
yarn workspace @fruit-tide/web build:offline
yarn knip
```

- 개발 서버는 43862, Playwright의 빌드 미리보기는 43864 포트를 쓴다. 둘 다 메모리 SQLite에 [마이그레이션](apps/web/drizzle)을 적용하며 서버를 재시작하면 로컬 순위가 초기화된다. `check`는 ESLint, 타입, 단위 및 DB 통합 테스트를 실행한다.
- 일반 빌드는 `apps/web/dist/client`에 정적 파일을, `apps/web/dist/server/index.js`에 Worker를 만든다. 운영에서는 마이그레이션을 적용한 D1을 `DB`에 연결하고 정적 파일은 `ASSETS` 또는 호스팅 서비스로 제공한다. [스키마](apps/web/db/schema.ts)를 바꾸면 `yarn workspace @fruit-tide/web db:generate`로 새 마이그레이션을 생성하고 SQL과 메타데이터를 함께 반영한다.
- 오프라인 빌드는 그림, 사운드, 글꼴과 라이선스를 포함한 `apps/web/.data/popo-island.html`을 만든다. 이 파일에서는 온라인 랭킹을 불러올 수 없다.

루트의 `knip.ts`는 서버 빌드가 직접 읽는 `src/worker.ts`를 이 앱의 진입점으로 등록한다. 새 워크스페이스와 랭킹 DB 도구의 의존성은 루트 `yarn.lock`에서 관리한다.

## Amplitude

[이벤트 목록](apps/web/src/analytics.ts)의 공통 속성은 `game_id=fruit-tide`, `mode`(`link` 또는 `catch`), `stage`다. `VITE_AMPLITUDE_STAGE=production`일 때만 운영으로 집계한다. `VITE_AMPLITUDE_API_KEY`가 비어 있으면 SDK를 시작하지 않는다. 브라우저 테스트와 오프라인 빌드는 키를 비운다.

| 이벤트               | 속성                                     | 시점                                                                                             |
| -------------------- | ---------------------------------------- | ------------------------------------------------------------------------------------------------ |
| game_opened          | offline                                  | 첫 진입                                                                                          |
| game_mode_selected   | from_mode                                | 플레이할 게임 변경                                                                               |
| game_control_clicked | control                                  | 시작, 일시 정지, 재도전, 도움말, 랭킹 열기와 탭 전환(`switch_ranking`), 등록 재시도 등 버튼 입력 |
| game_started         | ranked                                   | 한 판 시작                                                                                       |
| game_sound_changed   | enabled                                  | 소리 설정 변경                                                                                   |
| booster_clicked      | booster, selected                        | 도구 선택 또는 해제                                                                              |
| game_turn_completed  | action, length, cleared, combo, shuffled | 과일 잇기의 수확이나 도구 사용 확정                                                              |
| game_finished        | score, best_combo, ranked                | 제한 시간 종료                                                                                   |
| game_score_saved     | rank, is_personal_best                   | 서버가 점수 등록 결과를 반환한 뒤                                                                |
| game_score_failed    | retryable                                | 점수 등록 실패                                                                                   |
| game_ranking_viewed  | entry_count, has_rank                    | 순위 조회 성공                                                                                   |

자동 수집과 SDK 식별자 저장은 끈다. 별명, 쿠키, 게임 시작 토큰, 조작 기록, 주소, 검색어, 초대 토큰은 분석 이벤트에 넣지 않는다.

## 제작 자료

[원화 파일과 생성 프롬프트](ART.md)를 별도로 기록했다. 배경음은 Sound로 제작한 오리지널 연주곡의 40초 루프다. 효과음은 Web Audio로 합성한다. Jua와 Nunito의 OFL 라이선스는 [글꼴 폴더](apps/web/public/fonts)에 있다.

모바일 화면에서 게임판 가까이에 도구를 배치할 때 Lily’s Garden의 부스터 구성을 참고했다. [제작사 연혁](https://tactilegames.com/company/)에 2019년 출시가 기록돼 있고 [App Store 버전 기록](https://apps.apple.com/us/app/lilys-garden-match-design/id1437783446?platform=ipad)에서 2026년 11월과 12월의 연속 업데이트를 확인했다.
