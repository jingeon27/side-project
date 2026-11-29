# 덕담집

취업, 대입, 자녀의 결과를 기다리는 사람이 사주를 읽고 그날 해본 일을 한 줄 남기는 모바일 웹이다. 받을 사람에게 건넬 맞춤 덕담을 작성하고, 일상에서 서로를 돕는 모습을 그린 쇼츠툰도 볼 수 있다.

## 실행

```sh
yarn workspace @side/deokdam dev
```

로컬 웹은 [127.0.0.1:3460](http://127.0.0.1:3460)에서 열린다. 운영 웹은 [덕담집](https://deokdam.bambyul.com)에서 이용할 수 있다.

| 화면       | 할 수 있는 일                                                                                      |
| ---------- | -------------------------------------------------------------------------------------------------- |
| `/stories` | 창작 상황극과 공개 쇼츠 재생목록을 본다. 회차별 덕은 `/cards/<회차 슬러그>`에서 확인한다.          |
| `/reading` | 취업 준비, 자녀 응원, 대입 준비 중 하나를 골라 네 기둥과 오늘 해볼 일을 읽는다.                    |
| `/cards`   | 받을 사람과 상황을 적어 맞춤 덕담을 만들고, 내 말투로 고친 뒤 복사하거나 PNG 엽서로 저장·공유한다. |
| `/journal` | 로그인해 받은 풀이, 만든 덕담, 실천을 다시 본다.                                                   |
| `/shop`    | 선택한 고민에 맞춘 7일 리포트를 살펴본다.                                                          |

한국 음력은 `korean-lunar-calendar`로 양력에 대응시키고, 만세력은 `lunar-typescript`로 계산한다. 절기를 따지는 년주와 월주는 서울 현지 시각으로 비교한다. 출생 시각을 입력하지 않으면 시주를 미상으로 표시하고 절기 경계에 걸리는 년주나 월주도 미상으로 표시한다. 달력 입력은 한국 표준시(UTC+9)를 기준으로 해석한다. [한국천문연구원 월력 자료](https://astro.kasi.re.kr/kor/life/post/calendarData?year=2024)

## 서비스 연동

`apps/web/.env.example`에 환경변수 이름이 있다. 실제 키는 실행 환경의 비밀 저장소나 `.env.local`에서 제공한다.

| 기능             | 동작                                                                                                                                                                                                                                                                                                                                                                                       |
| ---------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| 개인 풀이        | 공용 EC2의 내부 모델이 일간 오행, 고민, 선택 경험의 주제로 오늘 해볼 실천을 고른다. Mac에서는 `DEOKDAM_AI_MODEL`과 `DEOKDAM_AI_LOCAL_PORT`로 루프백 모델을 연결한다. 모델이 없거나 응답하지 않으면 입력을 유지한 채 다시 시도하거나 기본 풀이를 열 수 있다.                                                                                                                                |
| 맞춤 덕담        | 같은 내부 Qwen이 받을 사람과 상황을 읽고 새 초안을 쓴다. 생성 오류가 나면 적어 둔 내용을 유지하고 다시 시도하거나 직접 문구를 편집할 수 있다.                                                                                                                                                                                                                                              |
| 보상형 광고      | `DEOKDAM_REWARDED_AD_UNIT`에 Google Ad Manager의 웹 보상형 동영상 단위를 둔다. 본인 풀이에서 성인으로 계산된 이용자가 선택하면 광고 SDK를 로드한다. GPT의 보상 이벤트를 받으면 추가 풀이를 열고 해당 탭에서 풀이를 다시 볼 수 있다. 보상은 그 브라우저의 추가 콘텐츠 열람으로 제공한다. [Google 보상형 광고 예제](https://developers.google.com/publisher-tag/samples/display-rewarded-ad) |
| 7일 리포트       | 포트원 상점, 카드 채널, API 비밀키, 고객 문의 이메일, 공개 origin, 전용 SQLite 절대 경로를 설정해야 결제가 활성화된다. 카드 상품 한 편은 4,900원이다. 서버가 포트원에서 결제를 조회해 상점, 주문 번호, 금액과 통화가 맞고 승인된 경우 리포트를 발급한다. [포트원 인증 결제](https://developers.portone.io/opi/ko/integration/start/v2/checkout)                                            |
| 구매 복구와 환불 | 구매 내역에서 결제 완료와 취소 상태를 재확인할 수 있다. 환불 요청은 주문에 접수하며 담당자가 포트원 관리자에서 처리한다. 다른 기기에서도 같은 제공자와 계정으로 로그인해 구매 내역을 연다. 리포트 발급 상태를 담은 DB는 가맹점별 영구 볼륨에 둔다.                                                                                                                                         |
| Amplitude        | 덕담집 키가 설정된 경우에만 이벤트를 보낸다. 공개 회차, 이용 유형, 충분한 나이인지 여부, 상품 키를 기준으로 첫 풀이, 실제 기록, 광고 보상, 결제 확인, 리포트 발급을 관찰한다. 브라우저 클릭과 포트원 조회 후 서버 승인을 구분한다.                                                                                                                                                         |

운영과 같은 Qwen3.5 0.8B 모델을 Mac에서 확인하려면 [llama.cpp 릴리스](https://github.com/ggml-org/llama.cpp/releases/tag/b12774)의 `llama-server`를 사용한다. 모델을 받은 뒤 두 터미널에서 각각 실행한다. 모델 이름은 서버의 별칭과 맞춘다.

```sh
bash projects/deokdam/deploy/shared-instance/fetch-model.sh projects/deokdam/.data/inference
llama-server --host 127.0.0.1 --port 3467 --alias deokdam-saju \
  --model projects/deokdam/.data/inference/Qwen3.5-0.8B-Q4_0.gguf \
  --n-gpu-layers 0 --threads 1 --threads-batch 1 --threads-http 2 --ctx-size 2048 \
  --batch-size 128 --ubatch-size 128 --parallel 1 --cache-ram 0 \
  --reasoning off --sleep-idle-seconds 120 --no-webui
```

```sh
DEOKDAM_AI_MODEL=deokdam-saju DEOKDAM_AI_LOCAL_PORT=3467 yarn workspace @side/deokdam dev
```

운영 웹은 전용 Docker 네트워크에서 Qwen을 호출하고, 로컬 웹은 루프백 3467번 포트로 호출한다. 사주는 검수한 실천 후보 중 하나를 고른다. 맞춤 덕담은 입력한 관계와 상황을 바탕으로 새 문구를 작성한다. 받을 사람과 상황은 내부 모델에 전달하는 일회성 입력이며 데이터베이스, 분석, 공유 URL에 남지 않는다.

## 사주 자료 검색

브라우저가 계산한 일간 오행과 선택한 고민으로 SQLite의 `sqlite-vec`에서 고전 자료 한 건과 실천 후보 세 건을 찾는다. 로컬 모델은 고전 자료와 고민, 경험 주제를 보고 후보 중 하나를 고른다. 화면은 오행의 풀이와 선택된 실천의 한국어 문장을 보여준다. 전체 원국과 과거 경험 원문은 브라우저에 둔다. 출생 정보는 서버에 보내지 않는다.

[자료 원고](apps/web/src/features/reading/knowledge/corpus.ts)에는 오행 다섯 건과 일곱 가지 고민의 실천 자료 21건이 있다. 오행은 『서경』 「홍범」을 참고해 요약했고, 실천 자료는 덕담집에서 작성했다. [『서경』 「홍범」](https://ctext.org/shang-shu/great-plan/zh) · [한국민족문화대백과사전 사주](https://encykorea.aks.ac.kr/Article/E0025957)

AI 풀이를 처음 요청하면 자료, 이용 선택지 조합 35개, 경험 주제 7개의 벡터를 `apps/web/.data/reading-knowledge.sqlite`에 설치한다. 웹 프로세스에 쓰기 권한이 있는 전용 볼륨을 지정하려면 `DEOKDAM_READING_DB`에 SQLite 파일의 절대 경로를 둔다. 주문 DB와 분리하고 출생 정보와 경험 원문은 브라우저에 둔다. 임베딩은 `multilingual-e5-small`로 미리 계산한다. [모델 카드](https://huggingface.co/intfloat/multilingual-e5-small)

검색할 자료의 제목·본문이나 고민 선택지를 편집한 뒤에 임베딩 파일을 다시 만든다. 화면에 보여주는 조언 문구는 그대로 편집할 수 있다. PyTorch, Transformers와 Hugging Face Hub가 설치된 Python을 `PYTHON`에 지정한다. 첫 생성은 모델을 덕담집의 `.data/embedding-models`에 받는다. 완성한 스냅샷을 원고와 함께 저장하면 웹 실행 중에는 별도 임베딩 서버가 필요 없다.

```sh
yarn workspace @deokdam/web reading:embed
```

## 쇼츠툰

[덕담집 쇼츠 제작 스킬](.agents/skills/deokdam-shorts/SKILL.md)에 집필, 원화, 움직이는 컷, 한국어 음성, 자막과 검수 방법이 있다. 〈38번, 또 만들었어?〉는 오늘 운세를 보고 메일함만 다시 열던 수빈이 친구와 그날의 주문표를 떠올리며 자기소개서 첫 줄을 고치는 이야기다. [회차 카드](https://deokdam.bambyul.com/cards/jumunpyo-38)

매일 오전 9시와 오후 9시(KST)에 서로 다른 60초 쇼츠툰을 한 편씩 준비한다. 대본과 카드 문구를 맞추고, 원화와 로컬 Wan 움직임, 한국어 목소리를 편집해 1080×1920 세로 영상으로 만든다. 60초·1800프레임과 말풍선·한국어 대사·SRT·웹 카드 내용을 확인한 뒤 비공개 제작을 마친다. YouTube에 올릴 때는 채널, 공개 범위, 생성형 AI 사용 공개 항목과 프로필의 회차 주소를 확인한다. 채널 프로필 주소는 `/cards/<회차 슬러그>?utm_source=youtube` 형식이다. [쇼츠 링크 안내](https://support.google.com/youtube/answer/13748639?hl=ko)

코드, 원화와 컷 편집표가 준비되면 저장소 루트에서 웹을 실행하고 아래 순서로 다시 제작할 수 있다. `PYTHON`은 [Story Studio 로컬 영상 환경](../story-studio/apps/engine/README.md)의 가상환경 Python을 가리킨다. 기존 모델 폴더는 `STORY_STUDIO_DATA_DIR`로 지정한다.

```sh
episode=jumunpyo-38
export STORY_STUDIO_DATA_DIR="$PWD/projects/deokdam/.data/studio-runtime"
export SHORTS_HOME="$PWD/projects/deokdam/.data/shorts"
mkdir -p "$SHORTS_HOME"
take=$(mktemp -d "$SHORTS_HOME/render.XXXXXXXX")
"$PYTHON" projects/deokdam/shorts/animate.py "$episode" --output "$take/motion"
"$PYTHON" projects/deokdam/shorts/prepare.py "$episode" --site http://127.0.0.1:3460 \
  --motion-dir "$take/motion" --output "$take/input"
projects/story-studio/shorts render-story "$take/input" "$take/export"
projects/story-studio/shorts verify "$take/export/short.mp4" --seconds 60
```

검수를 마친 `short.mp4`, `cover.jpg`, `captions.srt`, `publish.md`는 한국 날짜와 제작 시간에 따라 `projects/deokdam/.data/shorts/daily/YYYY-MM-DD/0900/` 또는 `2100/`에 모은다. 네 파일이 준비된 뒤 `complete.json`에 날짜, 시간대, 제작 시각, 회차, 파일 경로와 `"format": "webtoon"`, `"durationSeconds": 60`을 기록한다. 같은 날짜와 시각의 완료본은 재사용한다. 오전 완료 여부와 저녁 제작 여부는 각각 확인한다.

[덕담집 사주극장](https://www.youtube.com/@deokdam-saju)의 [공개 쇼츠 재생목록](https://www.youtube.com/playlist?list=PLdR732KbVakE)을 이야기 페이지에 연결했다. YouTube Studio에서 같은 목록에 쇼츠를 추가하면 웹 플레이어에도 나타난다. 다른 목록을 사용하려면 실행 환경의 `DEOKDAM_SHORTS_PLAYLIST_ID`를 지정한다. 개별 카드에 그 회차만 연결하려면 [회차 목록](apps/web/src/shared/episodes.json)에 `youtubeVideoId`를 추가한다. 영상의 공개 범위와 삽입 허용 여부를 확인한다. 플레이어는 열기 버튼을 눌렀을 때 YouTube의 개인정보 보호 강화 주소를 불러온다. [YouTube 동영상·재생목록 삽입](https://support.google.com/youtube/answer/171780?hl=ko)

결제 채널 등록에는 상품 제목, 4,900원 가격, 첫날 샘플, 일곱 장의 제공 방식, 구매 복구·환불 절차를 제시한다. 포트원 심사와 카드 채널 연동을 확인한 뒤 상용 환경에 값을 등록한다. [포트원 사주·운세 업종 안내](https://help.portone.io/content/high-risk-industry)

초기 관찰 목표는 첫 무료 풀이를 본 성인 100명 중 20명이 7일 동안 서로 다른 3일에 기록하고, 성인으로 확인하고 결제 안내를 본 사람 100명 중 3명이 구매하는 것이다. 목표치는 검증 가설이다. 같은 참가자의 첫 노출일부터 7일 동안을 집계한다. 조회는 많은데 카드로 들어오는 수가 적으면 영상의 CTA를, 카드를 본 뒤 기록이 적으면 행동 문구를 점검한다.

## 운영 배포

피식이 실행 중인 공용 EC2에서 Node 24 웹 컨테이너와 llama.cpp 모델 컨테이너를 운영한다. 웹 프로세스가 SQLite 자료를 조회하고 Docker 내부 네트워크로 모델을 호출한다. `Services`는 Linux amd64에서 단위·브라우저 테스트, SQLite 확장, 실제 로컬 추론, Caddy 설정을 검사한다. 운영 설치와 복구는 [덕담집 공용 EC2 배포](deploy/shared-instance/README.md)를 따른다.

## 검증

```sh
yarn workspace @side/deokdam check
yarn workspace @side/deokdam test:e2e
yarn workspace @side/deokdam build
```

E2E는 전용 포트에서 Chromium 모바일·데스크톱 화면을 연다. 공개 카드, 당일 기록 보존, 기본 풀이 복구, 가벼운 요청 본문, 광고 보상 이벤트 전후를 확인한다. 결제는 테스트 가맹점 설정과 격리 DB로 로그인 복귀, 계정 분리와 주문 가격을 확인한다. 승인·취소 응답은 내부 주문과 대조하는 테스트로 검증한다.

[사주 통합 테스트](apps/web/src/features/reading/ai.integration.spec.ts)는 로컬 모델을 연결한 격리 웹 서버에 취업, 자녀 응원, 대입 풀이와 맞춤 덕담을 요청한다. CI는 운영 Compose의 웹 포트만 루프백에 임시로 연결해 같은 테스트를 실행한다. [공개 페이지 통합 테스트](apps/web/src/app/public-pages.integration.spec.ts)는 운영 빌드의 캐시 적중, 주제별 콘텐츠, 추적 쿼리와 쿠키 공유, 결제가 비활성화된 미리보기와 비공개 응답 헤더를 확인한다.

```sh
DEOKDAM_TEST_ORIGIN=http://127.0.0.1:3469 yarn workspace @deokdam/web test:integration
```

## 로그인과 기록장

Google 웹 OAuth 클라이언트와 카카오 REST API 키 각각에 `/api/auth/google/callback`, `/api/auth/kakao/callback`을 등록한다. 운영 기준 주소는 `https://deokdam.bambyul.com`, 로컬은 `http://127.0.0.1:3460` 또는 `http://localhost:3460`이다. 각 제공자의 client ID와 secret은 웹 앱의 런타임 환경 설정에 둔다. 카카오는 로그인 활성화와 클라이언트 시크릿을 사용한다.

비회원이 남긴 풀이와 실천, 기록 버튼을 누르거나 복사·저장·공유에 성공한 최종 덕담 문구는 기기에 보관한다. 로그인하면 그 계정의 기록장으로 이어진다. 계정·세션·기록은 `DEOKDAM_ACCOUNT_DB`에 저장한다. 로컬 기본값은 `.data/accounts.sqlite`, EC2는 영구 볼륨의 `/var/lib/deokdam/orders/accounts.sqlite`다. [구현 계획과 검증 기준](docs/account-and-reading-plan.md)에 사용자 흐름과 상태 관리 기준을 정리했다.

로컬 개발 서버에서 `apps/web/.env.local`에 `DEOKDAM_LOCAL_LOGIN=1`을 설정하면 `POST /api/auth/local-login`이 계정 A·B의 실제 세션 쿠키를 발급한다. 다음 요청으로 화면을 열지 않고 기록장 접근을 확인할 수 있다.

```sh
origin=http://127.0.0.1:3460
jar=$(mktemp)
curl -sS -o /dev/null -w '%{http_code}\n' -c "$jar" -H "Origin: $origin" \
  --data 'account=A' "$origin/api/auth/local-login"   # 303
curl -sS -o /dev/null -w '%{http_code}\n' -b "$jar" "$origin/api/journal"  # 200
curl -sS -o /dev/null -w '%{http_code}\n' -b "$jar" -c "$jar" -H "Origin: $origin" \
  -X POST "$origin/api/auth/logout"                  # 303
curl -sS -o /dev/null -w '%{http_code}\n' -b "$jar" "$origin/api/journal"  # 401
rm -f "$jar"
```

Playwright는 3461번 포트와 전용 DB를 사용한다. 같은 브라우저 컨텍스트의 `request.post`로 세션을 열면 해당 컨텍스트의 페이지에도 쿠키가 적용된다. 운영 빌드는 테스트 로그인 요청에 404로 응답한다.
