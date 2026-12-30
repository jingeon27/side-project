# 포포의 과일섬 Android 배포 가이드

Android 8.0 이상에서 실행하며 대상 API는 36이다. 기기의 Android System WebView를 최신 버전으로 업데이트한다. 세로와 가로를 모두 지원한다.

## 빌드

저장소의 Node.js 24와 Yarn 4.17.0, JDK 17, Android SDK Platform 36과 Build Tools 35.0.0이 필요하다. Android Studio에서 SDK를 설치하고 `ANDROID_HOME` 또는 이 디렉터리의 `local.properties`에 SDK 경로를 설정한다. Gradle에서 `yarn`을 실행할 수 있어야 한다.

```sh
# 저장소 루트에서 시작한다.
yarn install --immutable
yarn workspace @side/fruit-tide check
cd projects/fruit-tide/apps/android
./gradlew :app:assembleDebug :app:bundleRelease :app:lintRelease
adb install -r app/build/outputs/apk/debug/app-debug.apk
```

- 디버그 APK는 `com.jingeon.fruitisland.debug`로 설치된다. 출시 앱과 데이터를 공유하지 않는다.
- `app/build/outputs/bundle/release/app-release.aab`는 서명 전 번들이다. 첫 출시 후보의 앱 ID는 `com.jingeon.fruitisland`, 버전은 1.0.0(1)이다. 최초 등록 전에 ID를 확정하고 다음 업데이트부터 `versionCode`를 올린다.
- Gradle의 `buildGame` 작업은 웹 앱을 Android 모드로 빌드해 게임 코드, 이미지, 폰트, 소리를 앱 안에 넣는다. 웹의 배포용 출력과 분리돼 있다. 웹 배포 후 앱에 화면 변경을 반영하려면 새 앱을 빌드해 배포한다.

## 연결과 저장

앱은 로컬 파일 접근과 외부 페이지 이동을 차단한다. [공개 게임](https://popos-fruit-island.observantsun5.chatgpt.site)의 HTTPS 주소에서 시작·종료·랭킹 API만 네트워크를 사용한다. 주소를 변경할 때는 [GameActivity](app/src/main/java/com/jingeon/fruitisland/GameActivity.java)의 호스트, 쿠키와 기존 앱의 연결도 검토한다.

랭킹은 웹과 같은 서버에서 계산한다. WebView의 쿠키는 브라우저와 분리되므로 같은 기기에서도 별명과 개인 기록이 다를 수 있다. 뒤로 가기와 앱 전환은 웹 게임의 일시 정지·닫기 처리를 재사용한다. 조작 이벤트와 서버 응답 후 기록 이벤트는 [기존 이벤트 목록](../web/src/analytics.ts)을 사용한다. 앱 빌드는 분석 키를 비우고 Amplitude로 전송하지 않는다.

## 출시 순서

1. [한국어 등록정보와 데이터 보안 검토](store/ko-KR.md)를 실제 서비스에 맞게 확정한다. 공개 지원 연락처와 개인정보처리방침을 준비하고 앱에도 방침을 표시한다. [아이콘](store/icon.png)과 [그래픽 이미지](store/feature.png), 출시할 버전에서 직접 캡처한 화면을 사용한다.
2. Android Studio에서 이 디렉터리를 열고 **Build → Generate Signed Bundle / APK → Android App Bundle**을 선택한다. 개발자가 관리하는 업로드 키로 release 빌드에 서명한다. 키와 비밀번호는 저장소에 두지 않는다. [Google Play 앱 서명 안내](https://developer.android.com/studio/publish/app-signing?hl=ko)
3. [Play Console](https://play.google.com/console/)에서 앱을 만들고 서명한 번들을 내부 테스트에 올린다. 기기 크기별로 홈, 두 게임의 터치 조작, 화면 회전, 뒤로 가기, 백그라운드 전환, 오프라인 연습, 랭킹 조회를 점검한다. 테스트 버전도 공개 랭킹에 연결되므로 임의의 점수는 올리지 않는다. 점수 검증·중복 제출·재시도 자동 테스트는 웹 앱의 격리된 로컬 DB를 사용한다.
4. [계정별 비공개 테스트 요건](https://support.google.com/googleplay/android-developer/answer/14151465?hl=ko)을 충족한 뒤 프로덕션 액세스와 출시 심사를 신청한다.
