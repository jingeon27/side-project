# Earth B의 지구 지형

## 자료와 이용 조건

창조신 모드는 [NOAA NCEI의 ETOPO 2022](https://www.ncei.noaa.gov/products/etopo-global-relief-model)에서 [60초각 Ice Surface GeoTIFF](https://www.ngdc.noaa.gov/mgg/global/relief/ETOPO2022/data/60s/60s_surface_elev_gtif/ETOPO_2022_v1_60s_N90W180_surface.tif)를 사용한다. 그린란드와 남극에는 빙상 윗면의 높이를 쓴다. 수평 좌표는 WGS84 경위도, 수직 좌표는 EGM2008 지오이드 기준 미터다.

- NOAA National Centers for Environmental Information (2022). [ETOPO 2022 15 Arc-Second Global Relief Model](https://doi.org/10.25921/fd45-gt74). 2026년 12월 30일에 60초각 전 지구 자료를 내려받았다.
- MacFerrin et al. (2025). [The Earth Topography 2022 (ETOPO 2022) global DEM dataset](https://doi.org/10.5194/essd-17-1835-2025).
- [NOAA의 데이터 이용 조건](https://www.ncei.noaa.gov/access/metadata/landing-page/bin/iso?id=gov.noaa.ngdc.mgg.dem%3Aetopo_2022)에 따라 고도 자료에는 CC0-1.0이 적용된다. 아래의 축소와 보간은 게임용으로 수행했다. 항해·측량에는 사용하지 않는다.

## 변환과 좌표

1. 경도 −180°에서 동쪽으로, 위도 90°에서 남쪽으로 정렬된 21,600×10,800 원본의 5×5 표본을 한 칸으로 줄인다. 양수가 13개 이상이면 양수 표본만, 그 외에는 0 이하 표본만 평균한다. 해안에서 깊은 바다가 저지대의 부호를 바꾸는 현상을 줄인다.
2. 평균을 가장 가까운 정수 미터로 반올림하고 양수에는 최소 1m를 적용한다. 결과는 4,320×2,160 격자다. 한 칸은 5분각으로 적도에서 약 9km다. 각 행의 첫 값은 고도, 이후 값은 서쪽 이웃과의 차이로 기록하고 리틀 엔디언 Int16을 gzip으로 압축한다.
3. 게임이 시작되면 `Game.Session`에 내장한 자료를 복원한다. `PlanetTerrain.Elevation(longitude, latitude)`는 네 격자 중심 사이에서 이중선형 보간한다. 경도 ±180°에서는 양 끝 열이 이어진다. 양극까지 남은 반 칸은 끝 행의 평균 높이로 수렴한다.
4. 128×64 생태계의 각 칸은 중심 경도 `(x + 0.5) × 360 / 128 − 180`과 위도 `90 − (y + 0.5) × 180 / 64`에서 같은 자료를 읽는다. `HeightAt`은 육지 고도를 5,000, 해저 수심을 6,500으로 나눠 −1에서 1 사이로 제한한다. 비옥도와 정착 여부는 고도·위도·시드에 따른 게임 규칙이다.

축소한 격자의 범위는 −10,470m에서 6,560m까지다. 한반도의 생태계 격자 (109, 18) 중심에서는 약 407m, 적도 서경 149°에서는 약 −4,556m를 읽는다. 좁은 섬과 능선, 해수면보다 낮은 내륙 분지는 실제 해안선이나 개별 봉우리의 높이와 차이가 날 수 있다.

## 다시 만들고 검증하기

`projects/earth-b`에서 다음 명령을 실행한다. 변환 스크립트에 원본 GeoTIFF의 경로를 전달하면 로컬 파일을 쓴다. 인자가 없으면 임시 디렉터리에 원본을 받은 후 정리한다. 일반 빌드와 실행에는 Python이나 네트워크가 필요 없다.

```sh
python3 -m venv .data/relief
.data/relief/bin/python -m pip install numpy==2.0.2 rasterio==1.4.3
.data/relief/bin/python tools/build-relief.py
dotnet test tests/Game.Session.Tests -c Release --filter 'FullyQualifiedName~PlanetTerrain'
```

변환을 두 번 실행해 같은 결과를 확인했다. 사용한 환경은 Python 3.9.6, NumPy 2.0.2, Rasterio 1.4.3, zlib 1.2.12다. 압축 라이브러리가 다르면 복원한 고도 배열의 해시를 비교한다.

| 자료                                                       |      바이트 | SHA-256                                                            |
| ---------------------------------------------------------- | ----------: | ------------------------------------------------------------------ |
| NOAA 원본 GeoTIFF                                          | 465,969,062 | `9d27d4b8ea8e76977e2988bca667d7c8fa68b927355feffcddd6b4875a7fd08e` |
| 복원한 고도 배열                                           |  18,662,400 | `226376576c0c268e2d3f31b7925babfcc1497cbe66a9ca8f0d236d2a242faf7a` |
| [내장 gzip](../src/Game.Session/Data/etopo-2022-5m.i16.gz) |  11,286,178 | `188a34a427703e07cce29327c46a69806b3eef36365e631aac779a0122f4af57` |

## 강, 호수와 빙하

Natural Earth의 1:10,000,000 [하천과 호수 중심선](https://www.naturalearthdata.com/downloads/10m-physical-vectors/10m-rivers-lake-centerlines/), [호수](https://www.naturalearthdata.com/downloads/10m-physical-vectors/10m-lakes/), [빙하](https://www.naturalearthdata.com/downloads/10m-physical-vectors/10m-glaciated-areas/) 자료를 사용했다. 원자료는 [퍼블릭 도메인](https://www.naturalearthdata.com/about/terms-of-use/)이다. 하천과 호수는 5.0.0, 빙하는 4.1.0이며 [변환 스크립트](../tools/build-water.py)가 세 압축 파일의 버전을 SHA-256으로 확인한다.

1. River, Lake, Glaciated areas 피처를 고른다. 현대식 운하와 저수지, 간헐 호수와 알칼리 호수로 따로 분류된 피처는 제외한다. 현대 지형 자료이므로 고대 수계를 복원한 결과와는 다르다.
2. 경위도 8,640×4,320에서 각 피처를 그린 후 2×2칸씩 합친다. 궤도에서 식별할 수 있게 하천 폭을 과장하고 지도 표시 등급을 반영했다. ETOPO와 같은 해상도의 [내장 파일](../src/Game.Session/Data/ne-water.rg8.gz)에는 한 칸당 강·호수와 빙하 순으로 두 바이트를 기록한다.
3. 같은 강·호수 값을 128×64 생태계 칸별로 합산해 18,360으로 나눈 뒤 1에서 제한한다. 이 값은 가뭄 완화와 야영 식수에 쓰이는 상대 지수다. 실제 유량이나 수질을 의미하지 않는다. 빙하층과 계절에 따라 생기는 눈은 별도로 표시한다.

위의 가상 환경에서 다음 명령으로 재현한다. 기존 원본을 쓰려면 rivers_lake_centerlines.zip, lakes.zip, glaciated_areas.zip이 든 디렉터리를 스크립트 인자로 지정한다.

```sh
.data/relief/bin/python -m pip install pyshp==2.3.1
.data/relief/bin/python tools/build-water.py
dotnet test tests/Game.Session.Tests -c Release --filter 'FullyQualifiedName~Hydrography'
```

복원한 18,662,400바이트의 SHA-256은 `c1aaa9eeb0f39ac5ceabfb5a8e2255b0000cb4b919d17a335e21a58aadd1f7bd`다. 테스트는 슈피리어호, 그린란드, 한반도, 아마존, 사하라, 나일강 하류와 태평양을 확인한다.
