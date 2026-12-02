# 불 꺼진 온실의 두 그림자

폐장한 유리 온실은 밤 11시 40분에 천장등을 끈다. 8분 뒤 경비 카메라에 바닥의 그림자가 찍혔다. 온실 안에서는 온도를 확인하는 휴대용 점검등 한 개만 켤 수 있었다. 사진의 물방울을 피해 읽힌 것은 A봉 끝의 왼쪽 위치와 B봉 끝이 닿은 배수선이다. 찍힌 순간 경비가 등불을 걸어 둔 곳을 찾아낸다.

등을 거는 받침대 네 곳은 높이가 같다. A봉은 바닥의 좌우 위치를, B봉은 안쪽과 출입구를 구분한다. 바닥에서 높이 3인 등불과 높이 1인 수직 막대의 경우 그림자 끝은 막대의 바닥점에서 등불 반대쪽으로 두 점 사이 바닥 거리의 절반만큼 늘어난다. 배치도의 y좌표는 안쪽에서 출입구 쪽으로 증가하고, 배수선의 y는 4다.

| 받침대            | A봉 끝 | B봉 끝             |
| ----------------- | ------ | ------------------ |
| 1번 안쪽 왼편     | 오른쪽 | 배수선에 닿음      |
| 2번 안쪽 오른편   | 왼쪽   | 배수선에 닿음      |
| 3번 출입구 왼편   | 오른쪽 | 배수선 앞에서 끝남 |
| 4번 출입구 오른편 | 왼쪽   | 배수선 앞에서 끝남 |

1번은 B봉만 맞고 4번은 A봉만 맞다. 2번은 두 관찰을 동시에 만족한다. 도입은 A봉을, 추가 단서는 4번 재현과 B봉의 차이를 보여 준다. 해설은 스포일러 표시 뒤 두 관찰을 대조하고 경비의 온도 점검을 밝힌다.

## 이미지

표지는 내장 ImageGen으로 만들었다. 사진에서 판독한 그림자와 배치도는 앱과 같은 사건 JSON에서 위치를 계산해 그렸다.

<details>
<summary>온실 표지 생성 프롬프트</summary>

Use case: photorealistic-natural. Asset type: original landscape cover for a Korean mystery investigation about a glasshouse after closing, also cropped to vertical video. A real-looking, old municipal botanical conservatory after the overhead power has cut. Eye-level symmetrical view down a narrow wet concrete aisle to fogged glass at night, slender antique black iron ribs, broad philodendron leaves and terracotta pots framed along both edges. A faint cool blue reflection on the central aisle and restrained soft amber edge light on a water mark, with the light source entirely outside the frame. The middle third keeps the full aisle and readable silhouettes when cropped vertically. Picture has deep green, indigo and muted amber, quiet suspense, natural damp glass texture, an editorial photograph with fine grain. Landscape 3:2. No people, lamp fixtures, legible text, numbers, signs, logos, grilles superimposed on the image, or diagrams. Keep the foreground uncluttered.

</details>
