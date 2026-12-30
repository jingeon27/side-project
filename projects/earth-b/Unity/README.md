# Earth B Unity 플레이어

게임과 읽기 전용 리플레이가 같은 2D 지도와 시간축을 쓴다. `EarthB.Viewer` 어셈블리는 엔진 DLL을 참조하지 않는다. 플레이어 시작 시 리플레이 경로가 있으면 게임 세션을 만들지 않는다.

## 준비

[Unity 6000.3.12f1](https://unity.com/releases/editor/whats-new/6000.3.12f1)과 .NET 10 SDK를 기준으로 한다. Windows 대상이면 Unity Hub에서 해당 편집기의 Windows 빌드 지원 모듈을 준비한다. 모든 셸 예시는 Earth B 프로젝트 디렉터리에서 실행한다.

```sh
dotnet run --project Unity/Verification -c Release -- prepare
```

이 명령은 .NET Standard 2.1 라이브러리 네 개를 `Unity/Assets/Plugins`에 복사하고, .NET으로 계산한 첫 100틱 검증값을 `Unity/Assets/StreamingAssets/earth-parity.txt`에 쓴다. 두 후보지의 강우, 취소, 원본 보존, 관심 인물 중심 좌표도 검사한다. 엔진 코드가 바뀌면 편집기를 열기 전에 다시 실행한다. 생성한 파일은 Git에서 제외한다.

Unity Hub에서 `Unity` 폴더를 열고 `Assets/EarthB.unity`를 연 다음 Play를 누른다. 빌드 메뉴는 `Earth B/Build Windows x64`, `Earth B/Build macOS`다. 명령줄에서는 설치한 편집기 실행 파일을 `UNITY_EDITOR`로 지정하고 대상 하나를 고른다.

```sh
"$UNITY_EDITOR" -batchmode -quit -projectPath "$PWD/Unity" -buildTarget Win64 -executeMethod EarthB.Editor.PlayerBuild.Windows -logFile -
"$UNITY_EDITOR" -batchmode -quit -projectPath "$PWD/Unity" -buildTarget OSXUniversal -executeMethod EarthB.Editor.PlayerBuild.Mac -logFile -
```

## 게임 확인

1. ‘마지막 한 줌’은 시드 7로 만든 원본의 45틱 시작 직전에 열린다. 날짜는 4틱마다 하루가 지난다. 지도에서 사람을 누르거나 카드의 화살표로 관심 인물을 바꾼다. 같은 칸을 계속 누르면 함께 있는 주민을 차례로 선택한다.
2. ‘원본 끝 보기’로 100틱까지의 결과를 보고 45틱으로 돌아간다. 스페이스바로 재생과 정지를 전환한다. 좌우 방향키는 한 틱씩 이동하고 시간축은 드래그할 수 있다. 원본의 기록 끝에서 재생을 계속하면 게임 시간이 흐른다.
3. 후보를 선택하거나 ‘직접 강우 위치 고르기’로 한 칸을 지정한다. ‘여기서 새 역사 만들기’로 범위와 시각을 확인한다. Esc로 취소하거나 ‘비 내리기’로 확정한다. 원본과 새 역사의 같은 기간을 비교한다. 성숙이 확인되면 바로 그 결과를 보여준다. 성숙 전 회수 등으로 성숙이 없으면 발아, 회수, 강우 직후 순으로 확인 가능한 장면을 연다. 시간축을 옮겨도 표의 비교 기간은 고정된다.
4. ‘강우 직후’, ‘발아’, ‘성숙’, ‘회수 장면’, ‘식사 장면’으로 기록을 확인한다. ‘회수자 추적’으로 관심 인물을 바꾸면 해당 인물의 굶주림 변화가 다시 계산된다. 원본으로 복귀해 다른 낱알에서도 반복한다. 590번은 주민 98이 놓고 같은 주민이 먼저 거둔다. 549번은 주민 77이 놓고 67이 먼저 거둔다. 두 경우 모두 비가 내린 분기에서 47틱에 발아하고 57틱에 성숙한다. 이 장면은 준비된 게임 시나리오다.
5. ‘분기 계속 보기’에서 저장한 뒤 다시 실행하고 ‘복원’으로 연다. 직접 저장하거나 정상 저장본을 열면 이후 새로 진행한 256틱 경계마다 같은 슬롯에 자동 저장한다. 다른 세계가 덮어쓴 슬롯과 백업 복구 직후의 원본은 직접 저장하기 전까지 자동으로 교체하지 않는다. `Application.persistentDataPath`에 `earth-b.slot`과 이전 정상본 두 개를 보존한다. ‘비교 카드 내보내기’는 같은 폴더에 UTF-8 텍스트를 별도 파일로 만든다.

## 리플레이와 빌드 검사

실험 CLI의 `--save-replay`가 생성한 한 회차의 JSON을 쓴다. 아래 환경변수는 해당 파일의 절대 경로다. 두 번째 파일은 선택 사항이다. 같은 시드, 회차, 그리드, 인구, 엔진, 난수, 성장 규칙과 초기 배치를 확인한 뒤 비교를 허용한다.

```sh
dotnet run --project Unity/Verification -c Release -- check "$REPLAY" "$COMPARISON"
PLAYER="$PWD/Unity/Builds/macOS/EarthB.app/Contents/MacOS/EarthB"
"$PLAYER" -earthReplay "$REPLAY" -earthCompare "$COMPARISON"
"$PLAYER" -batchmode -nographics -earthVerify -logFile -
```

Windows 빌드 실행 파일은 `Unity/Builds/Windows/EarthB.exe`다. macOS의 앱 내부 실행 파일 이름은 빌드 결과에 따라 확인한다.

- `check`는 .NET JSON 역직렬화 후 Unity와 공유한 유효성 검사, 사건 색인과 픽셀 렌더러를 실제 기록 전체에 실행한다. 틱 누락, 잘못된 인물 위치, 비교 시드 불일치도 거절하는지 검사한다.
- `-earthReplay`는 Unity JsonUtility로 읽는다. 지도의 낱알을 누르면 관객용 계보가 열린다. 개인 시야에는 행동 직후 주변 두 칸 이내만 보인다. 결정에 쓴 실제 입력은 오른쪽의 관찰 상태와 행동 마스크다. 시간축의 T는 T틱 시작 직전이며 사건 T를 선택하면 처리 결과가 보이는 T+1로 이동한다.
- `-earthVerify`는 빌드한 Unity 플레이어에서 시드 7의 첫 100틱마다 세션 검증값을 .NET 기준 파일과 대조한다. 불일치 시 첫 실패 틱을 출력하고 종료 코드 1을 반환한다. 성공은 `Earth B parity OK: 100 ticks.`와 종료 코드 0으로 확인한다.
- `prepare`와 `check`만으로 Unity 편집기 빌드나 플레이어 동작이 확인되지는 않는다. 배포 전에는 1280×720과 1920×1080에서 한국어와 영어 표시, 음소거, 두 분기와 저장 복구, 외부 PC 설치까지 따로 검증한다.
