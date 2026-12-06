# 문 닫은 공방의 마지막 저울

폐점한 수리 공방에서 보관함에 붙일 마지막 점검 사진 두 장을 발견했다. 첫 사진에는 수평인 막대가, 두 번째에는 왼쪽 상자 쪽이 내려간 막대가 찍혀 있다. 두 사진 모두 막대 주변만 찍혀 상자의 무게와 걸었던 고리는 읽히지 않는다. 확인할 수 있는 네 장의 작업 메모가 섞여 있었다. 사진 두 장과 모두 맞는 메모는 한 장이다.

상자는 왼쪽, 20g 기준추는 오른쪽의 세 번째 고리에서 시작한다. 두 번째 사진 전에 두 물체를 모두 중심 쪽으로 한 칸만 옮긴다. 같은 물체를 유지한다. 고리 간격이 같으므로 무게와 고리 번호를 곱해 양쪽이 막대를 기울이는 정도를 비교한다.

| 메모         | 시작 상자, 기준추 | 한 칸 뒤 상자, 기준추 | 사진 일치  |
| ------------ | ----------------- | --------------------- | ---------- |
| 1번, 30g 2칸 | 60, 60            | 30, 40                | 처음만     |
| 2번, 30g 3칸 | 90, 60            | 60, 40                | 한 칸 뒤만 |
| 3번, 15g 4칸 | 60, 60            | 45, 40                | 두 사진    |
| 4번, 25g 2칸 | 50, 60            | 25, 40                | 없음       |

첫 사진만 보면 1번과 3번이 가능하다. 두 번째 사진만 보면 2번과 3번이 가능하다. 같은 메모를 각 위치에서 시험하면 한 조합이 남는다. 도입은 수평이었던 첫 사진, 추가 단서 편은 1번을 걸고 두 물체를 옮긴 결과, 스포일러가 붙은 해설은 두 사진이 동시에 맞는 이유를 보여 준다.

## 이미지

표지는 내장 ImageGen으로 만들었다. 사진에서 읽히는 막대 방향, 메모 표와 재현 비교 카드는 앱의 사건 JSON에서 생성했다.

<details>
<summary>공방 표지 생성 프롬프트</summary>

Use case: photorealistic-natural. Asset type: landscape cover for an original Korean mystery set in an old neighborhood scale repair workshop, also center-cropped for a vertical short. After closing, an antique calibrated brass beam balance stands on a scarred dark walnut workbench. Straight horizontal golden beam, small cast-iron triangular fulcrum, fixed rows of empty hooks on each side, a small sealed plain wood box near the left, a round unmarked calibration weight on the right. The beam and triangular pivot are centered and remain visible in the vertical crop. Camera straight across the bench at chest height, shallow depth of field, shelves of blurred small tools and paper envelopes in the background. Low warm amber lamp, muted indigo shadows, quiet atmosphere and real brass patina, tactile editorial photograph. Landscape 3:2. No people, no writing, no numbers, no logos, no watermark, no graphic overlays, and no clue markings on the weights or box.

</details>
