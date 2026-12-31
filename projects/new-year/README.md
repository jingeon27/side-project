# 새해우체국

[새해우체국 열기](https://saehae-post.observantsun5.chatgpt.site/)

로그인 없이 새해 덕담을 적어 보내는 카드 서비스입니다. Vite와 React로 만든 웹 앱으로, 브라우저에서 카드를 만들고 열어 봅니다.

## 카드 보내기와 받기

1. 그림 카드 다섯 장 중 하나를 고릅니다. **새해 복 뽑기**에서 나온 덕담으로 시작해도 됩니다.
2. 덕담을 직접 쓰거나 친구, 가족, 직장, 연인 등 상대에 맞는 추천 문구를 골라 고칩니다. 받는 사람과 보내는 사람의 이름은 비워도 됩니다.
3. 미리보기에서 **카카오톡으로 보내기**를 눌러 공유할 친구나 대화방을 선택합니다. 링크를 복사하거나 기기 공유 메뉴로 다른 앱에 보낼 수도 있습니다. **이미지 저장**을 누르면 그림과 편지를 한 장의 PNG로 내려받습니다.
4. 링크를 받은 사람은 봉투를 열고 편지를 읽습니다. **새해 복 뽑기**를 누르면 덕담과 함께 작은 미션이 나옵니다. 카드를 보낸 사람과 함께 해 보세요.

이름은 각각 한 줄에 12자까지, 덕담은 120자까지 쓸 수 있습니다. 직접 줄을 바꿀 때는 빈 줄을 포함해 8줄까지 쓸 수 있습니다. 글자 수는 UTF-16 코드 단위로 세므로 이모지 하나가 여러 자로 계산될 수 있습니다.

## 공유 링크와 개인정보

브라우저는 그림 번호와 각 필드의 길이, UTF-16BE로 변환한 이름과 덕담을 Base64URL로 인코딩해 공유 링크의 `#card=2.` 뒤에 담습니다. 이 형식은 한글 120자를 모두 채운 카드도 카카오톡 공유 메시지의 크기 제한에 맞추기 위한 것입니다. 기존 `#card=1.` 링크도 열 수 있습니다. 브라우저는 이 부분을 페이지 요청에 포함하지 않습니다. 카드 내용을 저장하는 서버나 데이터베이스는 없습니다.

**링크를 가진 사람은 누구나 편지를 읽을 수 있습니다.** 링크 자체에 암호화나 접근 제한이 없으니 민감한 정보는 적지 마세요. 링크를 복사할 때는 `#` 뒤의 내용까지 포함해야 합니다.

## 카카오톡 공유

공유 주소는 그림별로 `/c/<design>/` 경로를 사용합니다. 카카오톡 미리보기에는 해당 카드의 1200×630 그림과 안내 문구만 노출합니다. 카카오톡에 공유할 때는 카드 본문이 담긴 **전체 링크**가 카카오에 전달됩니다.

- [카카오디벨로퍼스의 새해우체국 전용 앱](https://developers.kakao.com/console/app/1718668)에서 [JavaScript SDK 도메인](https://developers.kakao.com/console/app/1718668/config/platform-key)과 [제품 링크의 웹 도메인](https://developers.kakao.com/console/app/1718668/config/product-link)에 모두 `https://saehae-post.observantsun5.chatgpt.site`를 등록했습니다. 배포 주소가 변경되면 [두 설정](https://developers.kakao.com/docs/ko/kakaotalk-share/faq)과 `apps/web/index.html`의 `og:image`를 함께 갱신합니다.
- 웹 앱의 `.env.local` 또는 빌드 환경에 공개용 `VITE_KAKAO_JAVASCRIPT_KEY`를 설정하고 다시 빌드합니다. 운영 비밀 키와 REST API 키는 넣지 않습니다.
- HTTPS에서 [카카오 JavaScript SDK](https://developers.kakao.com/docs/ko/javascript/download)가 초기화되면 카카오톡 버튼이 [기본 피드 공유](https://developers.kakao.com/docs/ko/kakaotalk-share/js-link)를 요청합니다. 키가 없거나 스크립트를 불러오지 못하면 기기 공유 메뉴에서 카카오톡을 선택하거나 링크를 복사해 대화방에 붙여 넣을 수 있습니다.
- 카카오톡 공유 요청은 `postcard_action_clicked`에 `method=kakao`로 기록합니다. 친구 선택창을 여는 요청만으로 메시지 전달을 확인할 수 없어 카카오톡 발송 완료 이벤트는 보내지 않습니다.

## 실행

저장소 루트에서 Node.js 24와 Yarn 4.17.0을 사용합니다. 별도 환경변수 없이 [로컬 웹](http://127.0.0.1:43972)을 실행할 수 있습니다.

```sh
yarn install --immutable
yarn workspace @side/new-year dev
```

## 검증과 게시

| 명령                                     | 실행 내용                                                                |
| ---------------------------------------- | ------------------------------------------------------------------------ |
| `yarn workspace @side/new-year check`    | ESLint, 타입 검사, Vitest 단위 테스트                                    |
| `yarn workspace @side/new-year test:e2e` | Amplitude와 카카오 키를 비우고 빌드한 뒤 Playwright 브라우저 테스트 실행 |
| `yarn workspace @side/new-year build`    | `projects/new-year/apps/web/dist`에 정적 파일 생성                       |

브라우저 테스트는 키를 비우고 별도 `.e2e-build` 폴더를 사용합니다. 배포할 때는 카카오 JavaScript 키를 설정한 상태에서 `yarn workspace @side/new-year build`를 실행하고 `dist`를 ChatGPT Sites에 게시합니다. 이 프로젝트에는 별도 자동 배포 워크플로가 없습니다.

## Amplitude 설정 (선택)

`apps/web/.env.local` 또는 빌드 환경에서 `VITE_AMPLITUDE_API_KEY`를 설정하면 사용 흐름을 측정합니다. 키가 비어 있으면 SDK를 초기화하거나 이벤트를 전송하지 않습니다. `VITE_AMPLITUDE_STAGE`가 `production`이면 운영으로, 그 외에는 `preview`로 기록합니다.

[이벤트 목록](apps/web/src/analytics.ts)의 공통 속성은 `surface`(new-year)와 `stage`입니다. 필요한 경우에만 그림 종류 `design`, 행동 `action`, 공유 방식 `method`를 추가합니다. 자동 수집은 끄고 이름, 덕담, 복 뽑기 결과, URL은 이벤트 속성에 넣지 않습니다.

| 이벤트                                                             | 시점                                                                              |
| ------------------------------------------------------------------ | --------------------------------------------------------------------------------- |
| `cards_opened`, `card_template_selected`, `message_create_clicked` | 카드 목록 진입, 그림 선택, 카드 만들기 클릭                                       |
| `new_year_card_received`, `new_year_invalid_link_opened`           | 수신 링크를 열고 카드 형식 검증에 성공하거나 실패했을 때                          |
| `new_year_action_clicked`                                          | 문구 선택, 봉투 열기, 복 뽑기 등 화면 안에서의 행동                               |
| `postcard_action_clicked`, `postcard_exported`                     | 링크 복사, 기기 공유, PNG 저장을 선택한 시점과 브라우저가 해당 작업을 처리한 시점 |

`postcard_exported`는 상대방의 수신이나 파일의 디스크 저장 완료를 보장하지 않습니다.

## 디자인 참고와 글꼴

[Adobe Express 새해 카드](https://www.adobe.com/express/create/card/new-year)에서 그림을 고르고 문구를 바꾼 뒤 PNG로 저장하는 순서를 참고했습니다. Adobe는 [2021년 12월 13일 출시](https://blog.adobe.com/en/publish/2021/12/13/introducing-creative-cloud-express)와 [2026년 9월, 11월, 12월 웹 업데이트](https://helpx.adobe.com/express/web/whats-new/whats-new.html)를 공개했습니다.

[고운바탕(Gowun Batang)](https://github.com/yangheeryu/Gowun-Batang)은 The Gowun Batang Project Authors가 제작한 글꼴로 [SIL Open Font License 1.1](apps/web/public/fonts/OFL-Gowun-Batang.txt)에 따라 배포합니다.
