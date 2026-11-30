# 마지막 영사에 남은 세 점

폐관 전날 밤, 소극장 영사 기사가 스크린에 빛을 비춰 두 장의 시험 필름을 기록했다. 두 장을 함께 끼우자 스크린에는 세 점만 찍혔다. 장비를 옮기면서 필름 네 장이 섞였다. 기사는 어디에 구멍이 있어야 같은 벽면을 재현할 수 있는지 일지에 남겼다.

## 관찰과 검산

- 영사 일지에서 빛이 보인 칸은 A1, C2, B4다. 일지 도면은 필름 방향에 맞춰 기록되어 있다. 끼우개의 오른쪽 위 홈은 같은 방향으로 끼우는 기준이다.
- 한 칸에 필름 두 장 모두 구멍이 있을 때만 빛이 지나간다. 필름 네 장은 각각 구멍 다섯 개가 있다.
- 필름은 순서와 관계없이 두 장을 고른다. 표의 밝은 칸을 일지의 세 칸과 대조한다.

| 필름 | 함께 뚫린 칸   |
| ---- | -------------- |
| 1, 2 | A1, D1, C2     |
| 1, 3 | A1, C2, B4     |
| 1, 4 | A1, D1, B3, B4 |
| 2, 3 | A1, C2, D4     |
| 2, 4 | A1, D1, C4     |
| 3, 4 | A1, B4         |

1번과 3번이 일지와 같은 세 점을 남긴다. 1번과 2번은 점이 세 개라서 그럴듯하지만 B4 대신 D1이 밝아진다. 도입은 스크린을 보여 주고, 단서 편은 1번과 2번을 시험한다. 해설에 스포일러를 표시하고 일지와 실제로 일치하는 두 장을 밝힌다.

## 이미지

표지는 내장 ImageGen으로 만들었다. 영사 일지, 끼우개와 필름 그림은 브라우저와 같은 사건 JSON으로 그렸다.

<details>
<summary>영사실 생성 프롬프트</summary>

Photorealistic natural cinematic archive photograph for an original Korean mystery game called Dawn Records. Landscape 3:2 composition, clean high resolution. An empty small retro cinema projection booth just after its final screening, intimate and plausible. A worn black-and-brass optical slide projector with a slotted rectangular metal film holder up close, dusty beam against slate-black and dark teal surroundings, cream punched-film frames on the dark wooden table in soft focus, an unmarked projection wall glimpsed behind. The projector and recognizable holder occupy the middle of the composition so a center-cropped 9:16 frame keeps them. Warm vintage tungsten highlights, deep midnight cool shadows with readable detail, tactile patina and subtle film grain. Rich cinematic noir, understated and eerie. No people, no readable text, brand names, logos, symbols, timetable, coordinates, or visible answer to a puzzle. The wall must not display dotted lights or a marked grid because exact evidence will be composited separately. No UI, text overlay, vignette masking or watermarks.

</details>
