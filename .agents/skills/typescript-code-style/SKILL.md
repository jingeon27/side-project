---
name: typescript-code-style
description: 이 모노레포의 TypeScript와 React 코드를 작성하거나 리뷰할 때 공통 명명, 분기, 콜백, 비동기 처리와 구독 수명 규칙을 적용한다. 프로젝트별 상태 관리와 제품 정책은 해당 프로젝트 지침을 따른다.
---

# TypeScript와 React 공통 규칙

생성 코드는 고치지 않는다. 설치된 타입, 실행기와 기존 lint 설정을 확인하며 프로젝트별 IO·상태 관리 방식은 바꾸지 않는다. 블로그 문체에는 적용하지 않는다.

## 타입과 계산

- `const`와 순수 반환값을 사용한다. `side/no-let`이 함수 안의 `let`을 막고 모듈 수준 store 상태와 테스트 준비값은 허용한다. `let`을 없애려고 임시 객체 속성을 재할당하거나 ref·class로 가변 상태를 숨기지 않는다. 함수가 소유한 연결 대상처럼 규칙이 구분하지 못하는 상태는 이유를 적은 줄 단위 disable로 둔다.
- 날짜 생성·파싱·계산·비교는 `dayjs`를 쓰고, `side/no-native-date`가 테스트를 포함해 native `Date` 생성·파싱을 막는다. Prisma·Intl·외부 라이브러리처럼 native Date가 필요한 경계에서는 `.toDate()`로 변환한다. dayjs는 시간대 없는 문자열을 기기 시간으로 읽고 없는 월을 다음 해로 보정한다. 그래서 GraphQL `DateTime`, 커서, `datetime-local`처럼 외부 문자열을 엄격히 검증하는 경계만 이유를 적고 `Date.parse`를 쓰며, 날짜만 쓴 리터럴은 `'2026-01-01T00:00:00Z'`처럼 UTC를 명시한다. TTL처럼 경과 시간을 계산할 때는 초·시간 단위로 기존 밀리초 의미를 보존하고, 달력 날짜·UTC·표시 시간대 정책을 바꾸지 않는다. 성능 측정용 단조 시계 `performance.now()`와 생성 코드·외부 계약의 Date 타입은 기계적으로 치환하지 않는다.
- `else` 대신 가드·조기 반환을 쓴다. `interface I*`, `type T*`, named export와 필요한 이름의 명시적 re-export를 사용한다. 프레임워크가 요구하는 default export와 프로젝트가 정한 테스트의 타입 예외는 유지한다. 일반 구현에 any·non-null assertion·enum을 새로 추가하지 않는다.
- 설정·조회표는 `satisfies`로 모양을 검사하고 리터럴이 필요할 때만 `as const satisfies T`를 쓴다. 유니온 키 표는 Record/Partial로 누락·추가를 검사한다. 프레임워크 export·의도적으로 넓은 사전·인라인 인자 타입을 기계적으로 좁히지 않는다.
- 같은 판별 값의 3갈래 이상 분기·중첩 삼항·닫힌 switch는 `ts-pattern`의 exhaustive match로 쓴다. 열린 오류 문자열만 otherwise로 처리한다. 단순 이항 조건·가드·뜨거운 반복문은 일반 코드로 둔다. **피식 mobile·bridge는 ts-pattern을 추가하지 않고 판별 유니온·satisfies 표를 쓴다.**
- 중복 제거·집계·정렬은 설치된 `es-toolkit`을 우선 검토하되 단순 네이티브 연산을 억지로 바꾸지 않는다.
- 이미 객체로 접근할 수 있는 값을 다시 구조분해하거나 별칭 변수로 재선언하지 않는다. `const { contest } = context` 대신 `context.contest.phase`처럼 원본 경로를 쓴다. props 구조분해, 훅 결과의 첫 이름(`const { data } = useReadQuery(ref)`), effect 의존성이나 타입 좁히기에 필요한 지역 변수는 유지한다.
- 생성자 인자를 그대로 저장하면 parameter property를 검토한다. 접근 수준·readonly·인자/초기화/super 순서를 보존하며 변환·자원 생성을 기본 인자로 노출하지 않는다. `node file.ts`의 strip-only 실행 경로에는 지원하지 않는 parameter property를 넣지 않는다.

## 함수와 비동기 흐름

- 컴포넌트는 PascalCase 파일의 named function, 다른 파일은 kebab-case로 둔다. 추출한 로컬 이벤트는 `const handle* = …`, prop은 `on*`로 쓴다. 피식·블로그는 한 번 쓰는 핸들러를 인라인으로, Game Mate는 명명한 로컬 핸들러를 우선하는 기존 차이를 유지한다.
- 단순 전달은 기존 함수 참조를 직접 넘긴다. 인자 차단·변환, receiver, 지연 평가, 반환값·cleanup·함수 identity가 다르면 래퍼를 유지한다. typed arrow·단일 return 함수도 같은 기준으로 판단하며 이름만 맞추는 별칭을 만들지 않는다.
- JSX `on*`에 React setter를 연결할 때는 `onOpenChange={(value) => setOpen(value)}`처럼 새 값 하나만 전달하는 어댑터를 유지한다. 일반 API·props·Server Action에 일괄 적용하지 않고 안정적인 DOM ref도 인라인 래퍼로 바꾸지 않는다.
- Promise 체인보다 async/await와 필요한 try/catch/finally를 쓴다. 병렬 시작·race·순서·취소·늦은 응답 무시·잠금 해제·실패 후 재시도와 오류 전파/흡수 범위를 보존한다. fire-and-forget catch나 Zod catch를 바꾸기 위한 추상화는 만들지 않는다.
- 오류를 흡수하거나 캐시를 유지하는 분기는 복구 가능한 오류에 한정한다. 계약·프로그래밍 오류를 성공이나 정상 대기로 바꾸지 않고, 별도 실패 영역의 오류도 기존 표시·관측 경계에 남긴다.
- 명명은 기존 `react/jsx-handler-names` 설정과 리뷰로 지킨다. local/inline 검사를 끈 옵션이 실제로 검사한다고 주장하거나 명명 전용 커스텀 규칙·disable·전달 래퍼를 추가하지 않는다.

## React 경계와 수명

- 서버 응답은 프로젝트의 서버 캐시, 폼 초안은 RHF/Zod, 선택·필터는 URL이 소유한다. 이를 useState/ref에 복제하지 않는다. 상태·오류·재시도 값은 해당 라이브러리의 결과를 사용한다.
- 짧은 복사·저장·삭제·결제 결과는 공용 Toaster 하나와 `toast.success/info/error`를 쓴다. 메시지 전용 `useState`와 빈 라이브 영역을 두지 않는다. 필드 검증은 폼에, 재시도·다음 행동이 필요한 실패는 해당 화면에 남긴다. 성공 알림은 서버나 브라우저 API가 작업을 확인한 뒤 띄운다.
- `useState`·`useRef`·`useEffect`를 추가하기 전 폼 필드와 제출 상태는 RHF, 서버 데이터와 변경 상태는 프로젝트 조회 라이브러리, 선택은 URL 또는 기존 UI primitive로 표현할 수 있는지 본다. 특히 조회를 effect에서 호출하고 data/error/loading을 개별 상태에 복제하지 않는다. 고유한 열린 상태, 외부 자원의 생성·폐기처럼 수명 주인이 필요한 경우에는 해당 훅을 유지한다.
- `useState`는 열림·복사 차단처럼 다른 출처가 없는 값에만 남긴다. 처음 한 번 정하고 바꾸지 않는 값은 setter 없이 `const [fortune] = useState(drawFortune)`으로 둔다. 외부 SDK의 준비·실패는 SDK를 소유한 모듈이 상태와 구독 함수를 제공하고 화면은 `useSyncExternalStore`로 읽는다. effect에서 초기화 결과를 받아 `useState`에 옮기지 않는다.
- 외부 SDK나 지속 구독이 같은 함수 참조를 요구하면서 최신 핸들러를 읽어야 하면 라이브러리의 `useCallbackRef`를 우선한다. Radix 버전은 안정적인 **함수**를 반환한다. DOM 노드에는 React의 callback ref, 동기 중복 호출 잠금이나 AbortController에는 실제 수명에 맞는 참조를 쓴다. 단순 클릭과 값 저장을 위해 빈 콜백을 감싸지 않는다.
- 진행 상태는 mutation·폼 제출·`loading.tsx`·링크 상태처럼 라이브러리와 프레임워크가 주는 값을 쓰고 `useTransition`으로 다시 만들지 않는다. `useTransition`은 Suspense 조회의 refetch·fetchMore가 fallback으로 바뀌지 않게 할 때, loading 경계가 없는 라우터 이동, action prop이나 이미지 저장 버튼처럼 다른 pending 출처가 없는 동작에만 쓴다. pending을 읽지 않으면 `useTransition`을 두지 않는다.
- 페이지 전용 조회·폼·탐색 조합과 하위 검증·테스트는 소유 화면에 둔다. 재사용 도메인 IO·표시와 여러 페이지의 조합을 구분하며 사용처 하나를 위해 범용 모드·훅·템플릿을 만들지 않는다.
- 추상화는 컴포넌트 수준까지만 한다. 커스텀 훅은 되도록 새로 만들지 않고, 여러 화면의 폼·업로드·제출 흐름이 비슷해도 상태와 핸들러를 객체로 묶어 반환하는 훅으로 합치지 않는다. 글쓰기와 수정처럼 화면마다 폼 생성·mutation·제출·pending을 따로 소유하고, 공통 입력 컴포넌트와 순수 변환 함수·기본값만 공유한다.
- 공통 탐색 셸 아래의 작성 행동·필터·목록은 각 화면이 한 벌로 조립한다. 서로 다른 화면을 판별 prop과 조건문으로 한 컴포넌트에 몰아넣지 않는다. 카드는 메타 정보·본문·작성자·도메인 요약처럼 읽을 수 있는 책임으로 나누고, 실제 여러 사용처에서 같은 역할을 하는 부분만 공유한다. 이름만 바꾼 전달 컴포넌트나 모든 차이를 받는 범용 템플릿은 만들지 않는다.
- boolean·판별 prop 하나가 제목·설명·행동·조회처럼 여러 곳을 함께 바꾸면 상태마다 컴포넌트를 한 벌씩 만든다. 조건은 최상위(라우트·페이지 진입)가 관리해 둘 중 하나를 렌더하고, `mode ? A : B` 분기를 컴포넌트 안 여러 곳에 반복하지 않는다. 두 컴포넌트에서 실제로 겹치는 부분만 공유 컴포넌트로 추상화하고, 그 공유 부분에 모드 prop을 다시 넘기지 않는다.
- 컴포넌트 안에 `screen()`·`renderAction()`처럼 JSX를 반환하는 함수를 만들지 않고 컴포넌트로 뺀다. `map` 콜백과 라이브러리가 요구하는 render prop은 그대로 둔다. 화면 선택은 고르는 일만 하는 컴포넌트가 맡고, 키가 정해진 선택은 `satisfies Record<TStep, ComponentType<…>>` 표로 쓴다. 헤더처럼 화면마다 달라지는 영역도 각 화면이 조립해 같은 조건을 상위에서 다시 계산하지 않는다. 예: 새해우체국 `PostOffice.tsx`.
- URL이 가리키는 단계에 필요한 값이 없으면 그 자리에 다른 단계의 화면을 대신 렌더하지 않고 URL을 맞는 단계로 replace한다. 대신 렌더하면 폼 상태가 바뀌어 다시 렌더될 때 사용자가 제출하지 않아도 다음 화면으로 넘어간다.
- 표시 부품의 이름·배지·행동 같은 영역은 `authorName`·`actions` 같은 ReactNode prop으로 받지 않고 children과 부품 컴포넌트로 조립한다. 부품들이 같은 데이터를 쓰면 root가 context로 제공하고 부품마다 같은 prop을 반복해 넘기지 않는다. 조회 결과에 따라 고르는 fallback(Suspense·빈 안내)은 prop으로 둘 수 있다. 이 규칙 이전 코드에는 `actions`·`authorName` 같은 ReactNode prop이 남아 있고(피식 web `TopAppBar`·`PostCardFrame`, GF `PostPage` 등) lint로 검사하지 않는다. 기존 사용처를 언제 어디까지 옮길지는 아직 정하지 않았다.
- 한 폴더에 비슷한 역할의 파일이 여럿 놓이면 하위 폴더로 한 번 더 묶는다. compound component의 부품은 `ui/card/`처럼 한 폴더에 부품별 파일로 두고, 페이지 진입·조립 파일만 상위에 남긴다. 화면이 여럿인 앱은 `gallery/`·`write/`처럼 화면별 폴더로 나누고, 편지·저장·공유·수신 화면처럼 역할이 다른 컴포넌트를 한 파일에 모으지 않는다.
- 아이콘은 `lucide-react`에서 먼저 찾는다. 직접 그린 SVG는 JSX에 풀어 쓰지 않고 `.svg` 파일로 두어 SVGR 컴포넌트로 불러온다. 색을 물려받을 도형은 `currentColor`로 두고 `aria-hidden`·크기는 사용처에서 준다. 값에 따라 도형이 달라지는 그래프는 제외한다. Vite 앱은 `vite-plugin-svgr`의 `*.svg?react`와 tsconfig `types`의 `vite-plugin-svgr/client`를 쓴다(예: 새해우체국 `src/icons`). Next 앱에는 아직 SVGR 설정이 없고 블로그와 피식 `BrandIcon`에 인라인 SVG가 남아 있다. 이 사용처를 언제 옮길지는 정하지 않았다.
- 여러 입력과 조합 제약을 함께 검사하는 경계는 의미 있는 객체 스키마로 한 번 검증하고, 이후에는 검증된 값을 사용한다. 같은 URL 계약을 읽는 서버·웹·앱은 기존 계약 소유자의 스키마를 공유한다. 단순 가드까지 범용 검증 helper로 감싸거나 느슨한 필터 기본값과 엄격한 404 검증을 합치지 않는다. 잘못된 입력은 외부 조회 전에 거부한다.
- 역할에 따라 훅·요청·수명이 다를 때만 로컬 컴포넌트를 나눈다. 비동기 실패 영역은 필터·탭·다른 상세와 초안을 unmount하지 않는 경계로 제한하고 해당 자원의 ID·조회 조건으로 초기화한다. 정적 글에 불필요한 조회 경계를 추가하지 않는다.
- URL은 필드별 검증으로 유효한 형제 값을 보존한다. 쓰기는 원본 URL의 소유 키만 바꾸어 다른 query·중복 키·hash를 보존한다. 권한·ID·404 가드는 엄격하게 유지한다.
- DOM 연결에만 의존하는 listener·observer·미디어 정리는 안정적인 callback ref와 반환 cleanup으로 노드 교체·StrictMode·제거를 처리한다. RHF/ref 조합의 연결·해제를 보존하고 파일·요청·전역 구독을 억지로 DOM 수명으로 옮기지 않는다.
- effect 구독에서 최신 props/상태만 읽는 콜백은 `useEffectEvent`로 분리한다. 실제 구독 대상·활성 조건은 reactive dependency에 남긴다. Effect Event를 JSX·callback ref·네이티브 채널·일반 API로 넘기거나 의존성 우회에 쓰지 않는다.
- 외부 상태 표시는 `useSyncExternalStore`, 사용자 조작은 일반 핸들러를 쓴다. QueryClient·채널처럼 수명이 고정된 자원의 lazy useState는 허용한다. ref는 포커스·취소 등 실제 imperative 자원에 필요한 경우만 쓴다.
- outside-click·포커스 복귀/트랩·Escape·ARIA·키보드 탐색은 기존 UI primitive에 맡긴다. 앱은 도메인 동작·history·portal·브리지만 조합한다. DOM primitive를 네이티브 OS 기능의 대체재로 쓰지 않는다.
- 수명 변경은 콜백 교체·StrictMode 재연결·unmount 뒤 응답·실패 초안 보존을 동작으로 검증한다. 문구·구현을 그대로 복사하는 테스트를 추가하지 않는다.

## 변경분 리뷰

- 정적 검사 도구가 앱 설정을 실행하다 실패하면 해당 도구의 플러그인 설정 로딩 범위에서 처리한다. 루트 검사 명령의 `NODE_ENV`·서비스 환경을 강제로 바꾸어 우회하지 않는다. 설정 파일의 정적 분석은 유지하고, 자동 탐지를 끄면서 빠지는 문자열·네이티브 의존성은 실제 용도를 확인해 해당 워크스페이스에만 명시한다.
- 추가·수정한 제품 코드가 운영 진입점에서 호출되는 경로와 삭제한 코드의 남은 사용처를 확인한다. 테스트·예제 참조를 구분하고 공개 API와 동적 등록도 확인한다.
- 변경한 `useState`·`useRef`·동기화 effect가 폼이나 쿼리가 이미 관리하는 기본값, 입력값, 조회 결과, 진행 상태를 다시 보관하는지 확인한다.
- 테스트 하네스·fixture 페이지·설정·helper를 새로 만들거나 다른 프로젝트의 구조를 옮겨 오기 전에, 받는 워크스페이스에 같은 역할을 하는 도구(Storybook 스토리, 기존 하네스·fixture, 공용 패키지)가 있는지 확인하고 그것을 쓴다. 옮겨 올 구조가 원래 프로젝트에 그 도구가 없어서 생긴 것인지 먼저 구분한다. 예: photo-contest는 Storybook이 없어 `test/browser`에 Vite 테스트 페이지를 두지만, design-system은 이미 있는 스토리를 브라우저 테스트 재료로 쓴다.
