# 덕담집 제작 절차

## 회차 입력

[웹 카드](../../../../apps/web/src/shared/episodes.json)가 제목, 행동, 메시지, 경로를 소유한다. [컷 편집표](../../../../shorts/storylines.json)에는 컷 길이, 장면 지시, 대사와 자막을 둔다. 자막은 한 호흡씩 나누고 숫자는 말하는 형태로 읽는다. `voiceLead`로 시선과 반응 뒤에 말을 시작할 수 있다. 침묵과 메시지 컷은 `voice`와 `caption`을 생략한다.

`art`는 `shorts/art/<슬러그>-<번호>.webp`를 가리킨다. `focus`는 화면에서 잘라낼 원화의 가로와 세로 기준 위치로, 두 값 모두 0과 1 사이다. `insert`는 알림, 초안, 보낸 메시지, 바꾼 문장처럼 화면에서 읽을 글에 쓴다. `from`과 `until`은 해당 컷 안에서 나타나고 사라지는 비율이다. 결말 컷의 `endcard` 시점에 메모를 내리고 실제 웹 카드의 행동과 프로필 안내를 보여준다. 새 쇼츠툰은 `durationSeconds`를 60으로 두고 컷 길이의 합을 맞춘다. 이전 회차와 30초 다큐는 기존 30초를 사용한다. 대화할 때는 `speaker`를 바꾸거나, 검수한 연기를 `shorts/audio/<회차>/<파일>.flac`에 두고 `recording`에 파일명을 적는다. 음악은 장면마다 필요한 시점만 `music`에 둔다. [음성·반주 출처](../../../../../story-studio/apps/engine/src/story_studio/shorts/sounds/SOURCES.md)

정지 컷에 말하는 인물 표정을 따로 넣을 때는 대사 전·발화·말을 마친 직후의 원화를 같은 위치와 광원으로 준비한다. `expressions`의 `face`는 1080×1920 보드에서 눈·입을 포함하는 영역의 왼쪽, 위, 너비, 높이다. `windows`에는 컷 안에서 그 표정을 쓰는 시작·끝 초를 적고, 끝까지 유지하는 표정은 끝값에 `null`을 쓴다. 실제 음원을 기준으로 한 호흡과 쉼을 먼저 맞춘다. 한 원화에는 새 표정을 최대 16개 표시 시점 안에서 편집한다.

아래에 움직이는 인서트가 있는 분할 컷은 `expressionBackground`에 상단 원화와 아래쪽 경계의 픽셀을 적어 기존 인서트를 계속 움직이게 한다. 화자가 화면 밖에 있으면 말풍선의 `tail`을 `offscreen-left` 또는 `offscreen-right`로 둔다.

대사가 없는 컷에도 물이나 마이크 소리를 넣을 수 있다. 회차의 `shorts/audio/<회차>/`에 효과음 FLAC을 두고 컷의 `effects`에 `file`과 시작 초 `at`을 적는다. 컷 길이가 바뀌면 시작 시각도 같은 비율로 따라간다. 재생 화면의 소리, 지금 방에서 들리는 소리, 실제 대사를 구분하고 음량과 시작 프레임을 완성본에서 확인한다.

## 원화에서 움직이는 컷 만들기

종이를 뒤집거나 화면을 터치하는 것처럼 소품의 전후가 중요한 컷에는 같은 카메라 위치로 시작·중간·끝 원화를 준비한다. 시작은 `art`로 두고, 바뀌는 원화와 컷 안의 시간 비율을 `actionFrames`의 `art`와 `at`에 순서대로 적는다. 인물 위치가 바뀌어 얼굴이 겹쳐 보일 때는 `cut: true`로 그림을 바로 전환한다. 영상의 짧은 손·소품 결함을 덮는 원화는 `until` 이후에 사라지게 할 수 있다. 수험표의 약도나 지도 핀처럼 읽어야 할 정보는 한글을 원화에 그려 넣지 않고 편집에서 얹는다. 단어 카드나 휴대폰 원화에 글을 맞출 때는 `prop.kind`를 `word-card` 또는 `phone-note`로 설정한다. `frames`의 `corners`에는 원화의 왼쪽 위부터 시계방향으로 네 점의 화면 비율(0~100)을 지정한다. 원화가 움직이면 같은 컷 비율의 `at`과 `until`에 새 네 점을 넣는다. 펜으로 쓰는 글자는 `markerInk`로 표시하고 각 프레임의 `inkCoverage`에 0보다 크고 1 이하인 값을 넣어 글자를 드러낸다.

`motion`이 있는 컷마다 등장인물이 하는 동작 하나를 `prompt`에, 재생성에 쓸 시드를 `seed`에 적는다. 세로 원화를 쓸 때는 영상 생성 비율을 `ratio: "9:16"`으로 고른다. 카메라 구도, 인물, 옷, 소품을 원화에 맞춘다. `duration`을 적어 둔 원본 클립은 편집 길이가 바뀌어도 재사용할 수 있다. 동작이 끝난 뒤 손이나 소품이 흐트러지면 `trimEnd`로 종료할 초를 정하고 마지막 온전한 프레임을 남긴다. 1화는 휴대폰에 손이 닿은 뒤, 쿠폰을 알아보고 친구와 첫 문장을 바꿔 읽는 순서다. 새로 쓴 첫 문장은 `typed`로 천천히 드러낸다.

Story Studio의 로컬 영상 워커를 이용한다. Apple Silicon에서 Pillow와 Story Studio 영상 의존성이 설치된 가상환경의 Python 경로를 `PYTHON` 환경변수에 내보낸다. `STORY_STUDIO_DATA_DIR`에 지정할 영상 작업 폴더에는 `local/models/video-wan2.2-ti2v-5b`의 MLX 변환 모델과 `local/models/tokenizer`가 필요하다. 덕담집 작업의 기본 데이터 폴더는 `projects/deokdam/.data/studio-runtime`이다. [Story Studio 엔진 준비](../../../../../story-studio/apps/engine/README.md) · [Wan2.2 모델 카드](https://huggingface.co/Wan-AI/Wan2.2-TI2V-5B)

```sh
episode=jumunpyo-38
export STORY_STUDIO_DATA_DIR="$PWD/projects/deokdam/.data/studio-runtime"
"$PYTHON" projects/deokdam/shorts/animate.py "$episode" --data-dir "$STORY_STUDIO_DATA_DIR"
```

결과와 생성 로그는 `.data/shorts/motion/<회차>`에 남는다. 원하는 컷을 다시 만들 때는 `--shot`으로 컷 번호를, `--output`으로 검토용 폴더를 지정한다. 동작과 얼굴을 확인한 클립을 편집에 넣는다.

## 캡처와 렌더

저장소 루트에서 `yarn workspace @deokdam/web dev`로 웹을 열고 아래처럼 생성한 컷과 웹 카드를 합성한다. 캐시와 생성물은 이 프로젝트의 `.data/shorts`에 둔다. Story Studio 로컬 가상환경은 Python 인터프리터로 사용할 수 있다. 음성 모델을 작업 전용 데이터 경로에 두려면 `STORY_STUDIO_DATA_DIR`로 그 경로를 지정한다. 사용하는 경로에 음성 모델이 없다면 `projects/story-studio/shorts setup-voice`로 준비한다. 〈38번, 또 만들었어?〉는 수빈과 지수의 검수된 녹음을 회차의 audio 폴더에서 읽는다. [Story Studio 엔진 준비](../../../../../story-studio/apps/engine/README.md)

```sh
episode=jumunpyo-38
export SHORTS_HOME="$PWD/projects/deokdam/.data/shorts"
python3 projects/deokdam/shorts/prepare.py "$episode" --site http://127.0.0.1:3460 \
  --motion-dir "$SHORTS_HOME/motion/$episode" --output "$SHORTS_HOME/recut-inputs/$episode"
projects/story-studio/shorts render-story "$SHORTS_HOME/recut-inputs/$episode" "$SHORTS_HOME/export-recut/$episode"
projects/story-studio/shorts verify "$SHORTS_HOME/export-recut/$episode/short.mp4" --seconds 60
```

캡처는 실제 웹 카드에서 행동 문구를 대조하고 일치하면 저장한다. 대본과 구도만 확인하는 경우에는 `--motion-dir`을 생략해서 보드를 렌더할 수 있다. 대사 수정으로 다시 만들 때는 `--output`과 렌더 출력에 새 경로를 쓴다. 말풍선은 `balloon`의 화면 위치를 원화에 맞추고, 말풍선을 쓰는 컷의 대사는 SRT에 저장한다. 음성 문제는 해당 컷의 문장 길이와 화자부터 확인한다. 대화체 화자의 같은 음색으로 다시 읽을 때는 컷의 `voiceTake`를 올린다.

## 납품과 확인

- MP4를 디코딩해서 1080×1920, 30fps, 1800프레임, H.264/AAC를 확인한다.
- 첫 화면, 소품을 보여주는 장면, 웹 카드가 등장하기 전과 후를 모바일 크기로 확인한다. 얼굴과 손을 문구로 가리지 않고 카드의 행동 문장 끝까지 읽혀야 한다. 몸짓과 표정은 실제 MP4의 초반, 중간, 마지막에서 확인한다. 소리를 끄고도 메시지를 보낸 사람과 이야기가 달라진 계기를 짚을 수 있어야 한다.
- 소품의 상태가 단서라면 실제 MP4에서 발견 전후 장면과 마지막 컷을 나란히 놓고 수량, 모양, 받은 사람을 대조한다. 예를 들어 두 사람에게 나눠 주기로 한 동그란 만두가 마지막에 한 사람 몫에 하나씩 있는지 확인한다.
- 음성과 자막에서 숫자, 화자가 바뀌는 지점, 말끝을 확인한다. 뜻이나 말맛이 달라지는 오인식이 반복되면 최종 AAC에서 해당 대사를 따로 확인하고, 앞뒤 대사와 이어서 다시 확인한다. 듣거나 전사해 대조한 범위를 각각 기록한다. 모호한 축약은 평소 쓰는 말로 풀어 다시 녹음하고 말풍선과 SRT도 함께 고친다. 자연스러움은 실제 음성을 들어 판단한다.
- `short.mp4`, `cover.jpg`, `captions.srt`, `publish.md`를 전달한다. 공개할 때는 프로필 링크에 웹 주소와 회차를 연결한다. 시청자가 프로필에서 찾을 수 있도록 안내의 제목과 링크 이름을 맞춘다. [YouTube 링크 안내](https://support.google.com/youtube/answer/13748639?hl=ko) · [YouTube AI 사용 공개](https://support.google.com/youtube/answer/14328491?hl=ko)

## 오전과 저녁 제작 기록

매일 오전 9시와 오후 9시(Asia/Seoul)에 서로 다른 60초 쇼츠툰을 한 편씩 준비한다. 해당 날짜의 `daily/YYYY-MM-DD/0900/complete.json` 또는 `daily/YYYY-MM-DD/2100/complete.json`으로 제작 상태를 확인한다. 네 파일과 완료 기록의 `"format": "webtoon"`, `"durationSeconds": 60`이 확인되면 그 회차를 사용한다. 두 시각의 완료 여부를 따로 확인한다.

먼저 임시 작업 폴더에서 제작과 검수를 마친다. 실패한 컷은 `--shot`과 새 `--output`으로 다시 생성할 수 있다. 재시도에서는 확인이 끝난 원화와 클립을 이어서 사용한다. 해당 시간 폴더에 MP4, 표지, SRT, 게시 문구를 모두 두고 마지막에 `date`, `slot`, `timezone`, `slug`, `title`, `artifacts`, `"format": "webtoon"`, `"durationSeconds": 60`을 담은 `complete.json`을 기록한다. 완료본은 보존한다. YouTube의 게시와 공개 범위는 별도 확인 단계에서 정한다.
