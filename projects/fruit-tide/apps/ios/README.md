# 포포의 과일섬 · iPhone 및 iPad

이 프로젝트는 iOS 및 iPadOS 17 이상을 대상으로 한다. SwiftUI가 전체 화면과 앱 수명 주기를 담당하고, WebKit이 번들 속 두 게임을 실행한다. 가로·세로 화면을 모두 지원한다.

## 실행

**게임 파일이 포함된 ZIP**을 받았다면 압축을 풀고 `Popo.xcodeproj`를 Xcode에서 연다. Popo 스킴과 iPhone 또는 iPad 시뮬레이터를 선택해 실행한다. 설치용으로 서명된 IPA는 별도로 만들어야 한다.

**저장소에서 실행**할 때는 Node.js 24, Yarn 4.17.0으로 게임 파일을 먼저 만든다. 게임 코드나 에셋을 수정한 뒤에도 `./prepare.sh`를 다시 실행한다. 파일을 생성할 때 Amplitude 키는 비운다. 생성한 HTML은 Git에서 제외한다.

```sh
# 저장소 루트에서 시작한다.
yarn install --immutable
cd projects/fruit-tide/apps/ios
./prepare.sh
./verify.sh --online
open Popo.xcodeproj
```

`./verify.sh`는 macOS의 Swift와 WebKit에서 게임 본체를 확인한다. 시뮬레이터 없이 실행되며 화면 표시 상태를 모의한 뒤 연습 모드에서 득점, 네이티브 콜백, 일시 정지와 게임 전환을 검사한다. `--online`은 게임 시작 전에 두 모드의 공개 랭킹을 조회하는 옵션이다. 테스트에서는 서버에 점수를 보내지 않는다.

Xcode와 iOS SDK가 설치돼 있으면 다음 명령으로 앱 컴파일과 리소스 포함 여부를 확인한다.

```sh
xcodebuild -project Popo.xcodeproj -scheme Popo -configuration Debug \
  -destination 'generic/platform=iOS Simulator' -derivedDataPath .data/DerivedData \
  CODE_SIGNING_ALLOWED=NO build
test -s .data/DerivedData/Build/Products/Debug-iphonesimulator/Popo.app/popo-island.html
```

## 앱 동작

- 게임 실행에 필요한 그림, 글꼴, 소리를 모두 번들에서 읽는다. [웹 버전](https://popos-fruit-island.observantsun5.chatgpt.site/)과 같은 HTTPS 주소를 문서의 기준 URL로 사용해 경기 시작, 검증, 순위표 요청을 보낸다. 웹을 배포해도 앱의 게임 파일은 바뀌지 않는다.
- 랭킹 서버는 웹·Android와 공유한다. 앱의 쿠키와 기기 최고점은 Safari나 다른 앱과 분리된다. 네트워크 연결이 없으면 연습 모드로 진입한다.
- 지원 기기에서 득점 시 가벼운 햅틱 피드백을 제공한다. 별도 WebKit 스크립트 환경에서 점수 증가만 감지하고 숫자나 식별자를 네이티브 메시지에 포함하지 않는다. 앱이 비활성화되면 기존 게임의 일시 정지 버튼을 호출한다.
- 사용자 행동은 웹의 기존 이벤트 목록을 사용한다. 일시 정지 및 재개는 기존 `game_control_clicked`의 `control`, 게임 시작은 `game_started`의 `ranked`, 서버 저장 성공은 `game_score_saved`로 구분한다. 앱에서는 분석 키를 비워 전송을 생략한다.

## TestFlight와 출시

1. [Apple Developer Program](https://developer.apple.com/programs/enroll/) 멤버십을 확인한다. Xcode의 Signing & Capabilities에서 Team을 선택한다. 초기 번들 ID는 `com.jingeon.fruitisland`이며, App Store Connect 등록 전에 사용 가능 여부와 소유자를 확인한다. 서명 인증서와 키는 Git에 저장하지 않는다.
2. [스토어 등록 초안](store/ko-KR.md)을 검토한다. 개인정보처리방침을 게시하고 앱 내 링크와 지원 URL을 추가한다. [심사 지침](https://developer.apple.com/app-store/review/guidelines/)에 따라 실제 게임 동작, 데이터 수집·이용, 접근성 및 연령 등급을 확인한다.
3. [제출 시점의 SDK 요건](https://developer.apple.com/kr/news/upcoming-requirements/)을 충족하는 Xcode에서 실제 기기로 두 모드, 음향·진동, 화면 회전, 앱 전환, 오프라인 시작, 네트워크 복구를 확인한다. 실제 출시 화면으로 스크린샷을 만든다.
4. App Store Connect에서 같은 번들 ID로 앱을 만들고 Xcode의 Product → Archive → Distribute App → App Store Connect로 업로드한다. 첫 빌드는 1.0.0(1)이고 다음 업로드 전에 빌드 번호를 올린다. [TestFlight](https://developer.apple.com/kr/testflight/) 검증 후 심사에 제출한다.
