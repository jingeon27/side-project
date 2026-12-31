# 사이드 프로젝트

밤별에서 운영하는 웹 서비스와 직접 만든 게임, 창작 도구를 모은 저장소입니다. 서비스 이름을 누르면 공개 사이트가 열립니다.

## 서비스

| 공개 웹                                                                | 할 수 있는 일                                          | 개발 문서                                                |
| ---------------------------------------------------------------------- | ------------------------------------------------------ | -------------------------------------------------------- |
| [Game Mate](https://game.bambyul.com/ko)                               | 같이 게임할 사람을 찾고 플레이에 대한 조언 받기        | [웹·API·앱](projects/game-feedback/README.md)            |
| [피식](https://contest.bambyul.com)                                    | 그룹에서 사진과 영상을 나누고 사진 대회 열기           | [웹·API·앱](projects/photo-contest/README.md)            |
| [덕담집](https://deokdam.bambyul.com)                                  | 사주 풀이 읽기, 맞춤 덕담을 엽서로 보내기, 쇼츠툰 보기 | [웹·로컬 모델·쇼츠](projects/deokdam/README.md)          |
| [새해우체국](https://saehae-post.observantsun5.chatgpt.site/)          | 새해 편지를 보내고 함께할 미션 뽑기                    | [카드와 공유](projects/new-year/README.md)               |
| [새벽 기록실](https://dawn.bambyul.com/)                               | 쇼츠 속 사건을 골라 단서를 조사하고 추리하기           | [웹·3D 조사대·쇼츠](projects/bookshop-mystery/README.md) |
| [포포의 과일섬](https://popos-fruit-island.observantsun5.chatgpt.site) | 과일 잇기와 바다 캐치에 도전하고 순위 확인하기         | [게임과 랭킹](projects/fruit-tide/README.md)             |
| [밤별 블로그](https://blog.bambyul.com/ko)                             | 서비스 개발 과정과 기술 선택을 한국어와 영어로 읽기    | [글 작성과 배포](projects/blog/README.md)                |

컴퓨터에서 직접 실행하는 프로젝트는 [Midnight](#midnight), [Earth B](#earth-b), [장면](#장면), [Crown Bot](#crown-bot)입니다. 개발 환경을 준비하려면 [빠른 시작](#빠른-시작)을 참고하세요.

Game Mate와 피식 화면의 계정과 게시물은 예시 데이터입니다.

### Game Mate

한국어, 영어, 일본어로 함께 게임할 사람을 찾고 플레이에 대한 조언과 코칭을 구하는 글로벌 게임 서비스입니다. 게시글로 상대를 찾고, 1:1 채팅으로 대화를 이어 갑니다.

- 피드백, 친추판매, 전투 모집, 게임코치, 자유게시판
- 게시글 검색과 유형, 답변 상태 필터
- 이미지와 동영상 첨부, 대화 이력이 남는 1:1 채팅
- 공개 프로필, 팔로우와 알림

[서비스 열기](https://game.bambyul.com/ko) | [기능 안내](projects/game-feedback/docs/features.md) | [실행과 개발](projects/game-feedback/README.md)

|                                                       게시판                                                        |                                                  글쓰기                                                   |
| :-----------------------------------------------------------------------------------------------------------------: | :-------------------------------------------------------------------------------------------------------: |
| <img src="docs/media/game-mate-feed.png" width="300" alt="Game Mate 모바일 친추판매 게시판과 글쓰기 플로팅 버튼" /> | <img src="docs/media/game-mate-write.png" width="300" alt="제목과 내용을 입력한 Game Mate 글쓰기 화면" /> |

<details>
<summary>글을 작성하고 등록하는 흐름 보기 (약 10초)</summary>

<img src="docs/media/game-mate-write.gif" width="360" alt="Game Mate에서 글쓰기 버튼을 눌러 제목과 내용을 작성하고 게시글을 등록하는 흐름" />

</details>

<details>
<summary>데스크톱 화면 보기</summary>

![사이드바와 게시물 목록이 나란히 보이는 Game Mate 데스크톱 화면](docs/media/game-mate-desktop.png)

</details>

### 피식

사진과 영상, 링크를 그룹 안에서 나누는 커뮤니티입니다. 그룹은 계속 이용하는 공간으로 두고, 그 안에서 별도의 사진 대회를 열어 투표하고 결과를 돌아볼 수 있습니다.

- 공개 그룹 참여와 비공개 그룹 가입 승인
- 사진, 영상, 링크 게시물과 댓글, 좋아요
- 가입한 그룹의 통합 최신 피드와 이달의 인기 게시물
- 그룹 대회, 투표와 종료 후 순위

[서비스 열기](https://contest.bambyul.com) | [서비스 소개](https://contest.bambyul.com/about) | [기능 안내](projects/photo-contest/docs/features.md) | [실행과 개발](projects/photo-contest/README.md)

|                                                  그룹 탐색                                                   |                                                  그룹 게시물                                                   |
| :----------------------------------------------------------------------------------------------------------: | :------------------------------------------------------------------------------------------------------------: |
| <img src="docs/media/pisik-explore.png" width="300" alt="공개 그룹을 찾아보는 피식 모바일 그룹 탐색 화면" /> | <img src="docs/media/pisik-group.png" width="300" alt="그룹 안에서 사진과 이야기를 나누는 피식 게시물 화면" /> |

<details>
<summary>그룹을 둘러보고 댓글을 남기는 흐름 보기 (약 7초)</summary>

<img src="docs/media/pisik-group-comments.gif" width="360" alt="피식 그룹 탐색에서 그룹을 선택하고 닫기 버튼 없는 댓글 시트를 열어 댓글을 등록하는 흐름" />

</details>

<details>
<summary>데스크톱 화면 보기</summary>

![메뉴와 참여 그룹, 피드가 보이는 피식 데스크톱 화면](docs/media/pisik-desktop.png)

</details>

두 서비스의 모바일 앱은 Expo WebView로 웹 화면을 공유합니다. 웹 배포와 앱스토어 배포는 각각 진행합니다.

### 덕담집

덕담집은 오늘 해볼 일을 사주 풀이에서 찾아보고, 맞춤 덕담을 엽서로 나누는 모바일 웹입니다. 비회원도 풀이를 읽고 덕담을 만들 수 있습니다. 기록장을 열거나, 결제가 활성화된 환경에서 7일 리포트를 구매하려면 로그인합니다.

[서비스 열기](https://deokdam.bambyul.com) | [이야기와 회차 카드](https://deokdam.bambyul.com/stories) | [공개 쇼츠 재생목록](https://www.youtube.com/playlist?list=PLdR732KbVakE) | [덕담집 로컬 실행](projects/deokdam/README.md#실행)

### 새해우체국

그림 카드 다섯 장 중 하나를 골라 새해 덕담을 적고, 카카오톡으로 보내거나 링크를 복사할 수 있습니다. 완성한 카드는 PNG로 저장할 수도 있습니다. 받은 사람은 로그인 없이 봉투를 열어 편지를 읽고, 새해 복을 뽑아 보낸 사람과 함께할 미션을 확인합니다.

[서비스 열기](https://saehae-post.observantsun5.chatgpt.site/) | [실행과 개발](projects/new-year/README.md)

### 새벽 기록실

쇼츠에서 본 사건을 브라우저에서 이어서 조사합니다. 3D 조사대에서 영수증을 살펴보거나 봉투의 표식과 야간 일지를 대조해 보세요. 확인한 자료는 증거 수첩에 모입니다. 답안을 쓰는 중에도 수첩을 다시 펼치거나 힌트를 한 단계씩 볼 수 있습니다.

[사건 고르기](https://dawn.bambyul.com/) | [조사 화면과 로컬 실행](projects/bookshop-mystery/README.md#로컬-실행)

### 포포의 과일섬

**과일 잇기**에서는 60초 동안 같은 과일을 세 개 이상 연결합니다. **바다 캐치**에서는 45초 동안 바구니를 움직여 떨어지는 과일과 별을 받습니다. 로그인 없이 플레이할 수 있고, 두 게임의 최고 점수와 순위는 따로 집계합니다.

[게임 시작](https://popos-fruit-island.observantsun5.chatgpt.site) | [익명 랭킹과 저장 방식](projects/fruit-tide/README.md#익명-랭킹과-저장) | [오프라인 빌드](projects/fruit-tide/README.md#로컬-실행과-검증)

### 개발 블로그

서비스를 만들면서 겪은 문제와 선택한 이유를 한국어와 영어로 정리합니다. 글은 Git 기반 MDX로 관리하고, 별도 API나 데이터베이스 없이 Vercel에 배포합니다.

[글 읽기](https://blog.bambyul.com/ko) | [English](https://blog.bambyul.com/en) | [콘텐츠 작성과 개발](projects/blog/README.md)

![한국어와 영어로 개발 기록을 읽을 수 있는 밤별 블로그 홈](docs/media/blog-home.png)

## 로컬에서 실행하는 프로젝트

### Midnight

한국 시간으로 새해까지 남은 시간을 천문 시계로 보여 줍니다. 화면을 누르면 그 자리에 불꽃이 피어납니다. 자정이 지나도 미리보기로 마지막 10초와 축하 장면을 다시 볼 수 있습니다.

[실행과 정적 빌드](projects/midnight/README.md#실행) | [카운트다운과 불꽃 조작법](projects/midnight/README.md#카운트다운)

### Earth B

사람이 살기 전의 지구에서 시작하는 3D 시뮬레이션입니다. 지구본에서 숲과 강으로 내려가 동물을 따라가거나, 비를 내리고 나무를 심어 첫 마을이 어디에 자리 잡는지 지켜볼 수 있습니다. 혼자 플레이하거나 최대 8명이 같은 지구에서 음성으로 대화하며 함께 키울 수 있습니다.

|                                                  궤도에서 본 지구                                                  |                                           호숫가의 노루 가족                                           |
| :----------------------------------------------------------------------------------------------------------------: | :----------------------------------------------------------------------------------------------------: |
| <img src="projects/earth-b/docs/media/orbit.png" width="360" alt="Earth B에서 구름 아래 동아시아가 보이는 지구" /> | <img src="projects/earth-b/docs/media/deer.png" width="360" alt="Earth B 지상 시점에서 바라본 노루" /> |

[플레이와 조작법](projects/earth-b/README.md#바로-플레이하기) | [함께 키우기](projects/earth-b/README.md#함께-키우기와-음성-대화) | [소스 실행과 데스크톱 패키지 만들기](projects/earth-b/README.md#소스에서-실행하기)

### 장면

한국어 원고를 쓰고 장면 이미지와 목소리를 더해 웹툰이나 영상으로 편집하는 로컬 창작 스튜디오입니다. [작업실](http://127.0.0.1:3400/studio)은 개발 서버를 실행한 뒤 열 수 있습니다. 로컬 생성 모델은 별도로 설치하며, 전체 모델을 준비하기 전에 [Mac 사양과 디스크 요구량](projects/story-studio/README.md#실행)을 확인하세요.

### Crown Bot

카드와 전투 규칙을 바탕으로 자가대국을 실행하고 학습 결과를 평가하는 로컬 도구입니다. 실전 화면 캡처와 입력 어댑터는 저장소 밖에서 관리합니다.

[설치](projects/clash-bot/README.md#설치) | [자가대국과 평가](projects/clash-bot/README.md#자가대국과-빠른-정책)

## 빠른 시작

웹과 Node.js 도구는 저장소 루트에서 Node.js 24와 Yarn 4.17.0을 준비합니다. Earth B는 `projects/earth-b`에서 .NET 10 SDK와 Godot 4.5.1 .NET을 사용합니다.

```sh
nvm use
npm install --global @yarnpkg/cli-dist@4.17.0 --force
yarn install --immutable
```

Game Mate와 피식의 환경 파일과 DB를 준비한 뒤 다음 명령을 실행하면 두 서비스의 웹과 API, 블로그가 함께 시작됩니다.

```sh
yarn dev
```

한 프로젝트만 개발할 때는 아래에서 필요한 명령 하나를 실행합니다.

| 프로젝트      | 개발 서버 실행                                           | 로컬 주소                                     | 환경 준비                                                   |
| ------------- | -------------------------------------------------------- | --------------------------------------------- | ----------------------------------------------------------- |
| Game Mate     | `yarn workspace @side/game-feedback dev`                 | [localhost:3300/ko](http://localhost:3300/ko) | [설정 안내](projects/game-feedback/README.md#빠른-시작)     |
| 피식          | `yarn workspace @side/photo-contest dev`                 | [localhost:3200](http://localhost:3200)       | [설정 안내](projects/photo-contest/README.md#빠른-시작)     |
| 덕담집        | `yarn workspace @side/deokdam dev`                       | [127.0.0.1:3460](http://127.0.0.1:3460)       | [설정 안내](projects/deokdam/README.md#실행)                |
| 새해우체국    | `yarn workspace @side/new-year dev`                      | [127.0.0.1:43972](http://127.0.0.1:43972)     | [설정 안내](projects/new-year/README.md#실행)               |
| Midnight      | `yarn workspace @side/midnight dev`                      | [127.0.0.1:5179](http://127.0.0.1:5179)       | [설정 안내](projects/midnight/README.md#실행)               |
| 블로그        | `yarn workspace @side/blog dev`                          | [localhost:3100/ko](http://localhost:3100/ko) | [설정 안내](projects/blog/README.md#빠른-시작)              |
| 포포의 과일섬 | `yarn workspace @side/fruit-tide dev`                    | [127.0.0.1:43862](http://127.0.0.1:43862)     | [설정 안내](projects/fruit-tide/README.md#로컬-실행과-검증) |
| 새벽 기록실   | `yarn workspace @side/bookshop-mystery dev --port 43719` | [127.0.0.1:43719](http://127.0.0.1:43719)     | [설정 안내](projects/bookshop-mystery/README.md#로컬-실행)  |
| 장면          | `yarn workspace @side/story-studio dev`                  | [127.0.0.1:3400](http://127.0.0.1:3400)       | [설정 안내](projects/story-studio/README.md#실행)           |

`yarn dev`는 일반 개발 모드를 사용합니다. Game Mate의 테스트 인증과 예시 콘텐츠가 필요하면 별도로 `yarn workspace @side/game-feedback dev:test`를 실행합니다. 피식은 개발 DB와 마이그레이션 준비가 필요하며, 두 서비스의 미디어 업로드는 로컬에서도 실제 AWS S3를 사용합니다. `yarn dev`를 Ctrl+C로 멈추면 함께 시작한 서버도 종료됩니다. DB는 각 프로젝트 안내에 따라 별도로 중지합니다.

### 개발 서버와 브라우저 테스트 포트

| 프로젝트         | 개발 웹 / API | 브라우저 테스트 웹 / API | 로컬 데이터                               |
| ---------------- | ------------- | ------------------------ | ----------------------------------------- |
| game-feedback    | 3300 / 4300   | 3301 / 4301              | PostgreSQL 개발 55442, 테스트 55444       |
| photo-contest    | 3200 / 4200   | 3320 / 4320              | PostgreSQL 개발 55432, 테스트 55434       |
| blog             | 3100          | 3101                     | MDX 파일                                  |
| deokdam          | 3460          | 3461                     | SQLite 파일                               |
| new-year         | 43972         | 43973                    | 별도 DB 없음                              |
| midnight         | 5179          | 4179                     | 별도 DB 없음                              |
| bookshop-mystery | 43719         | 43738                    | 브라우저에 조사 진행 상태 저장            |
| fruit-tide       | 43862         | 43864                    | 메모리 SQLite, 서버 재시작 시 순위 초기화 |
| story-studio     | 3400          | 3411                     | 로컬 작업 파일                            |

프로젝트별로 환경변수, DB, 생성된 Prisma client와 스토리지 경로를 분리합니다. 테스트에는 실행 중인 개발 서버와 DB를 재사용하지 않습니다.

## 저장소 구조

```text
projects/
  game-feedback/        # Game Mate: Next.js, NestJS REST, Expo
  photo-contest/        # 피식: Next.js, NestJS GraphQL, Expo
  deokdam/              # 덕담집: Next.js, SQLite, 로컬 Qwen, 쇼츠
  new-year/             # 새해우체국: Vite, React
  midnight/             # Midnight: Vite, Three.js, Canvas 2D
  bookshop-mystery/     # 새벽 기록실: Vite, WebGL, Unity, 쇼츠
  fruit-tide/           # 포포의 과일섬: Vite, Worker, D1
  earth-b/              # Earth B: C#, .NET, Godot, Unity
  story-studio/         # 장면: Next.js, 로컬 생성 모델, 쇼츠
  clash-bot/            # Crown Bot 학습 코어: Node.js, Python
  blog/                 # 개발 기록: Next.js, 다국어 MDX
packages/
  design-system/        # 공통 UI, 토큰, Storybook
  config/               # ESLint, TypeScript, tsc7
  toolkit/              # 공통 푸시 전송과 migration/Sentry 검사
scripts/                # Git hook, worktree, 저장소 검사
deploy/shared-instance/ # 공용 EC2, 프록시, DB, Terraform
```

Yarn 프로젝트의 앱은 `projects/<name>/apps/*`, 해당 프로젝트 안에서 공유하는 코드는 `projects/<name>/packages/*`에 둡니다. 여러 프로젝트가 실제로 함께 쓰는 코드만 루트 `packages/*`로 올립니다.

## 검증과 배포

각 프로젝트 README에 있는 검사 명령을 사용합니다. 공통 도구와 테스트 격리 규칙은 [개발 가이드](docs/development.md), 작업 지침은 [AGENTS.md](AGENTS.md)에 있습니다.

1. `origin/develop`에서 기능 브랜치를 만들고 변경한 앱의 검사를 실행합니다.
2. 기능 PR은 `develop`으로, 릴리스 PR은 `develop`에서 `main`으로 보냅니다. 둘 다 최신 커밋의 `knip`, `Service verification`, `Blog verification`이 통과한 뒤 merge commit으로 병합합니다.
3. 운영 배포 기준은 `main`입니다. 아래 경로에서 배포 결과와 실제 서비스 응답을 확인합니다.

| 대상             | 운영 반영 방법                                                                                                                                               |
| ---------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Game Mate · 피식 | 배포가 활성화된 서비스별로 Services가 [공용 EC2](deploy/shared-instance/README.md)에 배포합니다.                                                             |
| 덕담집           | Services가 검증한 웹 이미지를 발행합니다. [공용 EC2에서 계정과 주문을 백업하고 이미지를 교체](projects/deokdam/deploy/shared-instance/README.md)합니다.      |
| 새벽 기록실      | Services가 검증한 정적 파일을 [Cloudflare Pages](projects/bookshop-mystery/README.md#cloudflare-pages-배포)에 배포합니다.                                    |
| 새해우체국       | [정적 빌드 결과를 ChatGPT Sites에 게시](projects/new-year/README.md#검증과-게시)합니다.                                                                      |
| Midnight         | `yarn workspace @side/midnight build`로 만든 `projects/midnight/apps/web/dist`를 [도메인 루트에서 정적 파일로 제공](projects/midnight/README.md#실행)합니다. |
| 포포의 과일섬    | [웹 빌드와 랭킹 서버](projects/fruit-tide/README.md#로컬-실행과-검증)를 함께 준비합니다. 온라인 랭킹에는 Worker와 마이그레이션을 적용한 D1이 필요합니다.     |
| 밤별 블로그      | [Vercel Git 연동](projects/blog/docs/deployment.md)으로 배포합니다.                                                                                          |

Game Mate와 피식은 EC2의 Caddy와 PostgreSQL 18을 공유하되 DB role과 네트워크를 분리합니다. 덕담집은 같은 Caddy 뒤에서 자체 SQLite 볼륨을 사용합니다. 미디어는 비공개 S3의 서비스별 prefix에, DB 백업은 별도 버킷에 저장합니다. 배포와 복구 절차는 [EC2 운영 안내](deploy/shared-instance/README.md)를 따릅니다.

## 관련 문서

- [공통 설치, 포맷, hook, worktree와 검사](docs/development.md)
- [코드 감사 후속 과제와 완료 기준](docs/code-quality-followups.md)
- [Game Mate 제품 범위](projects/game-feedback/docs/product.md)
- [피식 기능과 이용 흐름](projects/photo-contest/docs/features.md)
- [공유 UI와 디자인 시스템](packages/design-system/README.md), [UI 디자인 기준](.agents/skills/ui-design/SKILL.md)
- [블로그 콘텐츠 작성](projects/blog/README.md#콘텐츠-작성)과 [배포 설정](projects/blog/docs/deployment.md)
- [EC2 운영과 복구](deploy/shared-instance/README.md), [Terraform](deploy/shared-instance/terraform/README.md)

현재 실행과 배포 방법은 각 README와 배포 가이드에, 이전 결정과 검증 결과는 프로젝트의 `docs/implementation.md`에 남깁니다.

밤별(Bambyul)은 제 이름의 ‘별 진’과 ‘하늘 건’에서 따온 이름입니다.
