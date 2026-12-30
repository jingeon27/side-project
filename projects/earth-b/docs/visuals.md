# 지구와 지상 장면

지구본은 NASA의 지표 영상에 NOAA의 표고·수심을 입혀 만든다. 동아시아에서 시작하며 드래그로 경도와 위도를 바꿀 수 있다. 관측 위치는 광선과 구의 교점으로 정한다. 선택 정보는 한 칸의 중심 좌표와 그 지점의 고도를 보여준다.

- NASA Earth Observatory, [Blue Marble Next Generation, 2004년 7월](https://science.nasa.gov/earth/earth-observatory/blue-marble-next-generation/base-map/). Reto Stöckli, NASA Goddard Space Flight Center. [5,400×2,700 지표 영상 원본](https://assets.science.nasa.gov/content/dam/science/esd/eo/images/bmng/bmng-base/july/world.200407.3x5400x2700.jpg)을 `Planet/Atlas/earth.jpg`로 사용했다.
- NOAA NCEI, [ETOPO 2022](https://doi.org/10.25921/fd45-gt74). [지형 변환 과정과 좌표 검증](terrain.md)에 원자료와 재현 명령을 기록했다. 궤도에서 산맥이 보이도록 고도를 과장했다.
- 바다 반사광, 대기와 구름, 도시의 빛은 실시간 셰이더로 만든다. 구름과 인구, 강우, 숲, 농경과 정착지의 변화는 게임의 표현이다. 실제 시각이나 현재 날씨, 인구 통계를 나타내지 않는다.

지상은 선택한 지역의 주변 고도와 생태계 상태를 바탕으로 재구성한 상상의 풍경이다. 실제 지명의 마을이나 도로를 그대로 재현하지 않는다. 카메라 근처의 초지와 호숫가, 풍차와 주택, 야생 동물은 게임용으로 절차적으로 생성한다. 주민 수와 집 수는 일대일로 대응하지 않는다. 집의 수는 정착지 성장 단계를 표현한다.

[Poly Haven CC0](https://polyhaven.com/license) 원본 재질을 잔디, 돌과 나뭇가지에 사용했다.

| 출처                                                           | 사용한 지도                 |
| -------------------------------------------------------------- | --------------------------- |
| [Aerial Grass Rock](https://polyhaven.com/a/aerial_grass_rock) | 풀밭의 색상                 |
| [Rock Face 03](https://polyhaven.com/a/rock_face_03)           | 바위의 색상과 법선          |
| [Rocky Terrain 02](https://polyhaven.com/a/rocky_terrain_02)   | 길과 물가의 색상            |
| [Fir Tree 01](https://polyhaven.com/a/fir_tree_01)             | 전나무 가지의 색상과 투명도 |

추가한 지표 재질은 각 지역에 맞게 색상과 OpenGL 법선 지도를 함께 쓴다. 초원과 사바나에는 [Grass Path 2](https://polyhaven.com/a/grass_path_2), 우림과 북방 숲에는 [Forest Ground 04](https://polyhaven.com/a/forest_ground_04), 사막에는 [Sand 02](https://polyhaven.com/a/sand_02), 설원에는 [Snow 03](https://polyhaven.com/a/snow_03)을 적용했다. 각 파일은 Poly Haven이 제공하는 CC0 원본 1K JPG다.

[원본 파일의 SHA-256](atlas.sha256)은 프로젝트 폴더에서 `shasum -a 256 -c docs/atlas.sha256`으로 확인한다. Unity는 준비 명령을 실행할 때 이 중 지표 영상과 풀밭·바위 색상 지도를 복사한다.

## 기후와 현장 연출

위도, 고도와 대략적인 기후대에 따라 6개 환경을 표현한다. 자동 탐방은 사람이 살 수 있는 지역 중 한반도, 아마존, 사하라, 히말라야 주변 고지대, 동아프리카와 시베리아의 기준 좌표에 가장 가까운 해당 유형을 고른다. 실제 생태 분포나 기상 관측을 복원한 자료는 아니다. 지구에서 한 칸에 해당하는 영역을 지상에서는 걸어서 관찰할 수 있는 크기로 재구성한다. 하늘의 조명은 시뮬레이션 속 하루가 2초인 점을 고려해 240초 주기로 밝아지고 어두워진다. 지구본에서는 태양의 방향을 420초에 한 바퀴씩 돌려 어느 지역에서든 새벽과 낮, 밤을 볼 수 있다. 카메라는 게임 시간과 독립적으로 이동한다.

주민들이 스스로 이주한 경우에만 이번 실행 중의 경로가 남는다. 새 마을을 누르면 구면의 짧은 호를 따라 출발지에서 도착지로 빛이 움직인다. 여기에는 직접 세운 마을이나 이전 실행의 사건을 넣지 않는다.

지상에서는 선택한 환경과 강수량에 따라 초원, 우림, 바람, 빗소리를 섞는다. 배경음악과 대사는 없다. Sound로 이 프로젝트를 위해 만든 자연 환경음 4개 구간에서 시작과 끝의 여유분을 잘라내고, 순환 경계를 1.25초 동안 교차해 Ogg Vorbis로 인코딩했다. 소리를 끄거나 지구 시점으로 나가면 재생 채널이 순차적으로 멈춘다.

데스크톱 렌더러는 [Godot Engine](https://godotengine.org/license/)을, 별도 역사 기록 창은 [Avalonia](https://github.com/AvaloniaUI/Avalonia)를 사용한다. 관련 라이선스 고지는 [licenses](licenses)에 있다.
