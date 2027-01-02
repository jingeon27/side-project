# 덕담집

취업 준비, 자녀 응원, 대입 준비를 주제로 생년월일의 네 기둥을 읽고 오늘 할 일을 정하는 모바일 웹이다. 받을 사람과 상황을 바탕으로 덕담을 만들어 엽서로 나눌 수 있고, 쇼츠툰에서 본 행동을 회차 카드로 다시 읽을 수 있다. [운영 웹](https://deokdam.bambyul.com)

## 실행

저장소 루트에서 Node.js 24와 Yarn 4.17을 사용한다. 모델, OAuth, 광고, 결제 환경 없이도 이야기, 기본 풀이, 덕담 직접 편집, 리포트 첫날을 둘러볼 수 있다.

```sh
yarn install --immutable
yarn workspace @side/deokdam dev
```

로컬 웹은 [127.0.0.1:3460](http://127.0.0.1:3460)에서 열린다. 선택 연동에 필요한 환경변수는 [환경변수 예제](apps/web/.env.example)에서 확인하고 로컬의 `apps/web/.env.local` 또는 운영 환경의 비밀 저장소에 값을 둔다.

| 화면                                           | 할 수 있는 일                                                                                                                                   |
| ---------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------- |
| [이야기](https://deokdam.bambyul.com/stories)  | 창작 쇼츠툰 목록에서 회차를 고른다. `/cards/<회차 슬러그>`에서 이야기와 오늘의 덕을 읽는다.                                                     |
| [내 사주](https://deokdam.bambyul.com/reading) | `/reading`에서 고민을 골라 조언을 읽고, 생년월일에 해당하는 년주·월주·일주·시주의 한자와 뜻, 오늘 해볼 일을 살펴본다.                           |
| [덕담](https://deokdam.bambyul.com/cards)      | `/cards`에서 받을 사람과 상황을 적어 새 맞춤 문구를 받거나 예시를 고른다. 내 말투로 고쳐 복사하고 PNG 엽서를 저장하거나 지원 기기에서 공유한다. |
| [기록](https://deokdam.bambyul.com/journal)    | `/journal`에서 받은 풀이, 만든 덕담, 실천을 다시 본다. 비회원에게는 메뉴에 로그인 링크가 표시된다.                                              |
| [7일 리포트](https://deokdam.bambyul.com/shop) | `/shop`에서 취업 준비와 자녀 응원 리포트의 첫째 날을 읽는다.                                                                                    |

## 쇼츠툰

매일 다른 60초 쇼츠툰을 한국시간 09:00과 21:00에 공개하는 것이 목표다. 저녁 회차의 공개를 확인한 뒤 다음 날 오전 편을 미리 만들어 YouTube Studio에 예약한다. 오전 회차의 공개를 확인한 뒤 같은 날 저녁 편도 미리 예약한다. 06:00과 18:00에는 해당 회차의 예약 상태를 확인하고 준비가 빠진 편을 제작한다. 09:00과 21:00에는 실제 공개를 확인하고 공개 시각을 회차의 편성과 따로 기록한다. 새 회차는 1080×1920 세로 화면과 30fps를 사용한다. 대사와 표정, 한국어 말풍선·SRT, 이야기에서 제안하는 행동과 실제 웹 카드가 이어지는지 확인한다. [집필과 검수 절차](.agents/skills/deokdam-shorts/SKILL.md)

| 회차 (편성 KST)  | 웹 카드                                                                                       | 영상 상태                                             | 실제 공개 (KST)     | 오늘의 덕                                                                  |
| ---------------- | --------------------------------------------------------------------------------------------- | ----------------------------------------------------- | ------------------- | -------------------------------------------------------------------------- |
| 2027-01-02 09:00 | 손 떼면 떨어지잖아! (운영 카드 배포 대기)                                                     | YouTube 게시 대기                                     | 공개 확인 전        | 휴대폰에서 캐릭터가 손가락에 가려지면 잡는 위치를 발밑으로 옮겨 보기       |
| 2027-01-01 21:00 | 엄마, 달 좀 잡아 봐! (운영 카드 배포 대기)                                                    | YouTube 게시 대기                                     | 공개 확인 전        | 모빌이 기울면 매단 끈을 무거운 쪽으로 조금씩 옮겨 보기                     |
| 2027-01-01 09:00 | 오빠, 해가 없어! (운영 카드 배포 대기)                                                        | [YouTube](https://www.youtube.com/shorts/8V1hcBAAZL4) | 2027-01-01 16:09:35 | 사진에서 하늘이 하얗게 나오면 하늘을 누르고 밝기를 조금씩 낮춰 보기        |
| 2026-12-31 21:00 | 이 종, 왜 안 울려? (운영 카드 배포 대기)                                                      | [YouTube](https://www.youtube.com/shorts/WSh4yF4Yu2A) | 2026-12-31 22:57:14 | 가족에게 부탁해 매일 듣던 인사 한마디를 녹음해 두기                        |
| 2026-12-31 09:00 | 내 얼굴을 왜 버려? (운영 카드 배포 대기)                                                      | [YouTube](https://www.youtube.com/shorts/4TQPrAG1grs) | 2026-12-31 22:43:26 | 지난 달력에서 간직하고 싶은 그림을 오려 냉장고에 붙이기                    |
| 2026-12-30 21:00 | 왕관이 말을 하네? (운영 카드 배포 대기)                                                       | YouTube 게시 대기                                     | 공개 확인 전        | 공연 전 맨 앞줄에 앉아 인형 얼굴이 보이는지 확인하기                       |
| 2026-12-30 09:00 | 아빠, 거긴 칠하지 마 (운영 카드 배포 대기)                                                    | YouTube 게시 대기                                     | 공개 확인 전        | 종이 끝을 바닥에 맞추고 키 표시 옆에 이름과 날짜 쓰기                      |
| 2026-12-29 21:00 | 우리 집 불은 왜 껐어? (운영 카드 배포 대기)                                                   | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 옅은 색이 사라지면 원화와 사진 모드로 찍은 이미지를 나란히 비교해 보기     |
| 2026-12-29 09:00 | 눈 좀 남겨 놓지! (운영 카드 배포 대기)                                                        | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 화면 속 발이 땅에 닿을 때만 전분 봉지를 눌러 녹음해 보기                   |
| 2026-12-28 21:00 | 엄마, 벌써 문 닫았어? (운영 카드 배포 대기)                                                   | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 팻말을 붙인 뒤 문을 여닫고 밖에서 다시 읽어 보기                           |
| 2026-12-28 09:00 | 아빠, 얘 외동이야 (운영 카드 배포 대기)                                                       | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 그림자가 둘로 보이면 조명을 하나씩 꺼 보기                                 |
| 2026-12-27 21:00 | 네가 왜 더 화났어? (운영 카드 배포 대기)                                                      | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 사진을 찍을 때 웃기 힘든 친구에게 지금 기분대로 찍자고 말하기              |
| 2026-12-27 09:00 | 토끼가 당근을 뱉었어 (운영 카드 배포 대기)                                                    | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 거꾸로 움직이는 구간의 사진 번호를 확인하고 그 부분만 순서 바꾸기          |
| 2026-12-26 21:00 | 기사님, 오늘은 손님 할래요 (운영 카드 배포 대기)                                              | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 응원이 부담될 때, 무엇을 보면 어떤 마음이 드는지 말하기                    |
| 2026-12-26 09:00 | 면접관이 책상 밑에 있어요 (운영 카드 배포 대기)                                               | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 강아지가 뒷걸음치면 손을 거두고 옆으로 앉아 기다리기                       |
| 2026-12-25 21:00 | 사진 한 장 어디 갔어? (운영 카드 배포 대기)                                                   | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 사진 뒷면에 날짜와 그날 있었던 일 한 줄 적기                               |
| 2026-12-25 09:00 | 산타, 수염 좀 내려요 (운영 카드 배포 대기)                                                    | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 입 모양을 볼 수 있게 가린 물건을 치우고 눈높이를 맞춰 말하기               |
| 2026-12-24 21:00 | 사장님, 두 명 예약했는데요 (운영 카드 배포 대기)                                              | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 설거지를 맡겠다고 말하고 가족과 함께 첫술 뜨기                             |
| 2026-12-24 09:00 | 고양이 좀 보여 줘 (운영 카드 배포 대기)                                                       | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 제출 전 다른 계정으로 포트폴리오 링크 열어 보기                            |
| 2026-12-23 21:00 | 아빠, 다 사면 어떡해 (운영 카드 배포 대기)                                                    | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 작품을 응원할 때 가장 마음에 드는 한 점을 골라 그 이유를 말해 주기         |
| 2026-12-23 09:00 | 내 면접표가 왜 귤이 됐지? (운영 카드 배포 대기)                                               | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 똑같은 외투가 걸려 있을 땐 내 옷 지퍼에 눈에 띄는 리본 묶기                |
| 2026-12-22 21:00 | 나 진짜 살살 쳤어 (운영 카드 배포 대기)                                                       | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 서로 자리를 바꿔 소리를 듣고, 다른 받침에서 같은 박자 다시 쳐 보기         |
| 2026-12-22 09:00 | 영화는 오늘 내린대 (운영 카드 배포 대기)                                                      | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 미뤄 둔 약속 옆에 오늘 가능한 시간을 적고 함께 가기                        |
| 2026-12-21 21:00 | 아빠 손엔 너무 작아 (운영 카드 배포 대기)                                                     | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 머그 손잡이를 만들기 전에 쓸 사람 손가락에 종이 고리를 맞춰 보기           |
| 2026-12-21 09:00 | 이 길이로 묶여? (운영 카드 배포 대기)                                                         | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 머리를 자르기 전에 평소처럼 묶어 보고 남길 길이를 함께 짚기                |
| 2026-12-20 21:00 | 할머니, 물 또 주셨어요? (운영 카드 배포 대기)                                                 | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 화분에 마지막으로 물 준 날짜와 사람을 적어 두기                            |
| 2026-12-20 09:00 | 내 이름도 옆에 써 줘 (운영 카드 배포 대기)                                                    | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 함께 만든 물건에 각자 맡은 일과 이름을 나란히 적기                         |
| 2026-12-19 21:00 | 엄마는 손만 나왔어 (운영 카드 배포 대기)                                                      | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 사진 찍는 사람 자리도 남겨 두고 10초 타이머로 함께 찍기                    |
| 2026-12-19 09:00 | 내 글씨가 뚜껑에 붙었어 (운영 카드 배포 대기)                                                 | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 케이크를 포장하기 전, 옆에서 크림과 뚜껑 사이에 틈이 있는지 확인하기       |
| 2026-12-18 21:00 | 엄마, 내 건 조명이야 (운영 카드 배포 대기)                                                    | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 체험 칸에 표시하기 전에 아이에게 뭐가 궁금한지 묻고 펜 건네기              |
| 2026-12-18 09:00 | 이거 바다 아닌데요 (운영 카드 배포 대기)                                                      | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 그림에 이름표를 붙이기 전에 그린 사람에게 제목을 물어보기                  |
| 2026-12-17 21:00 | 할머니 웃음 어디 갔어? (운영 카드 배포 대기)                                                  | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 편집 전후를 이어 듣고 그 사람다운 숨이나 웃음을 한 번 남겨 보기            |
| 2026-12-17 09:00 | 내일은 나 안 깨워도 돼 (운영 카드 배포 대기)                                                  | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 알람을 침대에서 손이 닿지 않는 곳에 두기                                   |
| 2026-12-16 21:00 | 언니, 한쪽만 들려 (운영 카드 배포 대기)                                                       | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 제출 영상을 이어폰 한쪽씩 들어 목소리와 반주가 양쪽에 들리는지 확인하기    |
| 2026-12-16 09:00 | 아빠, 원본에는 붙이지 마 (운영 카드 배포 대기)                                                | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 말아 갈 그림은 겉종이로 한 번 감싸고 테이프를 겉종이끼리만 붙이기          |
| 2026-12-15 21:00 | 네 시간 다 바꿔? (운영 카드 배포 대기)                                                        | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 바꿔야 할 시간과 내가 대신 일할 시간을 같이 적어 제안하기                  |
| 2026-12-15 09:00 | 내 이력서로 전화해 봐 (운영 카드 배포 대기)                                                   | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 제출할 이력서에 적힌 번호로 시험 전화를 걸어 내 폰이 울리는지 확인하기     |
| 2026-12-14 21:00 | 엄마, 그 책 잠깐만 (운영 카드 배포 대기)                                                      | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 책을 건네기 전에 책장을 넘겨 사이에 남은 사진이나 메모를 꺼내기            |
| 2026-12-14 09:00 | 이거 왼쪽이 두 짝인데요? (운영 카드 배포 대기)                                                | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 신발을 상자에 담기 전에 양쪽의 L·R과 사이즈를 함께 확인하기                |
| 2026-12-13 21:00 | 나 아직 말 안 끝났어 (운영 카드 배포 대기)                                                    | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 상대 대사가 끝나면 마지막 말에 맞춰 한 줄 받아주기                         |
| 2026-12-13 09:00 | 내 탁자, 왜 여기서만 흔들려? (운영 카드 배포 대기)                                            | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 흔들리는 탁자를 평평한 곳으로 옮겨 다리와 바닥 중 어디가 문제인지 확인하기 |
| 2026-12-12 21:00 | 엄마, 지퍼가 안 움직여 (운영 카드 배포 대기)                                                  | YouTube 게시 대기                                     | 공개 확인 전        | 지퍼를 조금 되돌리고 끼인 안감을 편 뒤 천천히 다시 닫기                    |
| 2026-12-12 09:00 | 버터가 어떻게 이백 그램이야? (운영 카드 배포 대기)                                            | YouTube 게시 대기                                     | 공개 확인 전        | 빈 그릇을 저울에 올리고 영점을 맞춘 뒤 재료의 무게 재기                    |
| 2026-12-11 21:00 | 마지막 한 발이 잘렸어 (운영 카드 배포 대기)                                                   | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 마지막 자세까지 먼저 해 보고 손끝과 발끝이 들어오게 카메라 놓기            |
| 2026-12-11 09:00 | 오빠, 해바라기 어디 있어? (운영 카드 배포 대기)                                               | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 꽃송이와 리본 매듭이 같은 쪽을 보게 묶고 한 장 찍어 보기                   |
| 2026-12-10 21:00 | 엄마, 만두를 왜 다 갈랐어? (운영 카드 배포 대기)                                              | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 부추만두는 양 끝을 붙여 둥글게, 김치만두는 반달로 빚기                     |
| 2026-12-10 09:00 | 아빠, 내 폰은 1분 넘었어 (운영 카드 배포 대기)                                                | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 자기소개를 멈칫한 시간까지 재고, 겹치는 말은 덜어 내기                     |
| 2026-12-09 21:00 | 붕어빵 축제는 왜 뺐어? (운영 카드 배포 대기)                                                  | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 팀 작업에서 내가 바꾼 부분을 전후 사진 두 장으로 보여 주기                 |
| 2026-12-09 09:00 | 엄마, 나 지금 찍는 거야? (운영 카드 배포 대기)                                                | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 결과를 확인하는 순간을 찍어도 되는지 먼저 묻기                             |
| 2026-12-08 21:00 | 제비 꼬리 한쪽이 없어 (운영 카드 배포 대기)                                                   | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 마지막 종이에 찍기 전, 자투리 종이로 시험 인쇄해 덜 찍힌 곳을 눌러 보기    |
| 2026-12-08 09:00 | [불 켰는데 왜 더 안 보여?](https://deokdam.bambyul.com/cards/bul-kyeonneunde-wae-deo-an-boyo) | 제작 완료 · 게시 대기                                 | 공개 확인 전        | 연필을 쥔 손으로 써 보고, 손 그림자가 가리면 스탠드를 반대편으로 옮기기    |
| 2026-12-07 21:00 | [문이 반밖에 안 열려](https://deokdam.bambyul.com/cards/muni-banbakke-an-yeollyeo)            | YouTube Studio 비공개 초안                            | 공개 확인 전        | 모형 문을 끝까지 열어 보고, 문이 지나는 자리 밖으로 받침대 옮기기          |
| 2026-12-07 09:00 | [김만 쏙 벗겼어?](https://deokdam.bambyul.com/cards/gimman-ssok-beotgyeosseo)                 | [YouTube](https://www.youtube.com/shorts/ipDLQmarWk8) | 2026-12-07 09:00:35 | 마른 김을 작은 통에 따로 담고, 먹기 직전에 주먹밥을 감싸기                 |
| 2026-12-06 21:00 | [첫 장에 고래가 나와](https://deokdam.bambyul.com/cards/cheot-jange-gorae)                    | [YouTube](https://www.youtube.com/shorts/yPPXH0cpWrE) | 2026-12-06 21:00:14 | 빈 종이를 먼저 접어 쪽번호를 쓰고, 펼친 모양대로 그림을 놓기               |
| 2026-12-03 21:00 | [누나, 상자에서 소리 나](https://deokdam.bambyul.com/cards/sangjaeseo-sori-na)                | [YouTube](https://www.youtube.com/shorts/-dcpUwNIOM8) | 2026-12-06 14:00    | 택배 상자를 살짝 기울여 보고, 물건이 움직인 쪽의 빈틈을 종이로 채우기      |
| 2026-12-03 09:00 | [엄마, 아직 활 안 내렸어](https://deokdam.bambyul.com/cards/ajik-hwal-an-naeryeosseo)         | [YouTube](https://www.youtube.com/shorts/6aAYKxKk-DI) | 2026-12-03 09:00    | 연습을 들어주기 전, 끝났다는 신호를 연주자와 정하기                        |
| 2026-12-02 21:00 | [여기 줄 서신 거예요?](https://deokdam.bambyul.com/cards/jul-seosin-geoyeyo)                  | [YouTube](https://www.youtube.com/shorts/2M9P5Oe1w9U) | 2026-12-02 21:23    | 행사 명찰 양쪽에 역할을 쓰고, 목에 걸어 읽히는지 확인하기                  |
| 2026-12-02 09:00 | [아빠, 섞으면 어떡해](https://deokdam.bambyul.com/cards/appa-seokkeumyeon)                    | [YouTube](https://www.youtube.com/shorts/RuX-0v0xLhM) | 2026-12-02 09:00    | 단어 카드를 섞고, 뽑은 한 장의 뜻을 소리 내 말하기                         |
| 2026-12-01 21:00 | [어느 쪽이 걷는 길이야?](https://deokdam.bambyul.com/cards/geonneun-gil)                      | [YouTube](https://www.youtube.com/shorts/KVjAKBp_fPw) | 2026-12-01 21:00    | 길을 색으로 구분한 지도는 흑백으로 뽑아 선 모양도 다르게 표시하기          |
| 2026-12-01 09:00 | [엄마 코트는 자르지 마](https://deokdam.bambyul.com/cards/eomma-koteu)                        | [YouTube](https://www.youtube.com/shorts/RABA6s0mywI) | 2026-12-01 17:10    | 단추가 떨어지면 옷 안쪽 라벨에 여분 단추가 있는지 확인하기                 |
| 2026-11-30 21:00 | [맨 끝 한 칸이 비었다](https://deokdam.bambyul.com/cards/maen-kkeut-han-kan)                  | [YouTube](https://www.youtube.com/shorts/bP10p0sih8Q) | 2026-11-30 21:35    | 답을 옮기기 전, 문제 번호와 답안 칸 번호를 함께 짚기                       |
| 2026-11-30 09:00 | [녹음에 아빠만 나왔다](https://deokdam.bambyul.com/cards/nogeume-appaman)                     | [YouTube](https://www.youtube.com/shorts/utqPGBX2NFY) | 2026-11-30 20:48    | 화상 면접 전, 사용할 마이크로 내 이름을 녹음해 다시 듣기                   |
| 2026-11-29 21:00 | [도착했는데 문이 잠겼다](https://deokdam.bambyul.com/cards/jamgin-jeongmun)                   | [YouTube](https://www.youtube.com/shorts/hvN_Th7sUt4) | 2026-11-29          | 수험표에 나온 입구를 지도에 도착점으로 저장하기                            |
| 2026-11-29 09:00 | [38번, 또 만들었어?](https://deokdam.bambyul.com/cards/jumunpyo-38)                           | [YouTube](https://www.youtube.com/shorts/3qv8l5sMaEI) | 2026-11-29          | 자소서에서 성격을 쓴 한 줄을 내가 바꾼 행동으로 고쳐 쓰기                  |

<!-- shorts-live-status:start -->

운영 반영을 확인한 회차는 표에서 웹 카드를 바로 열 수 있습니다. 공개된 영상은 [쇼츠 모아보기](https://deokdam.bambyul.com/stories?utm_source=youtube)에서 볼 수 있습니다.

<!-- shorts-live-status:end -->

검수가 끝난 `short.mp4`, `cover.jpg`, `captions.srt`, `publish.md`는 `projects/deokdam/.data/shorts/daily/YYYY-MM-DD/0900/`나 같은 날짜의 `2100/`에 저장한다. 네 파일이 준비되면 `complete.json`에 날짜, 시간대, 회차 시각, 회차, 파일 경로, 검증용 해시, 형식(`webtoon`), 길이(`60`)를 기록한다. 같은 날짜의 오전과 저녁은 독립적으로 관리하고, 해당 시각의 완료본이 있으면 재사용한다.

### 채널 공개와 웹 연결

이야기 목록의 세로 표지는 `image`에 지정한다. 회차 페이지와 덕담 만들기에서 사용하는 가로 엽서 그림은 `postcardImage`에 1000×370 크기로 넣는다. 가로 그림이 없는 회차는 기존 표지를 사용한다. 공유 링크의 미리보기 이미지는 `public/images/cards/<회차 슬러그>.jpg`를 사용한다.

YouTube Studio에 올린 영상은 같은 회차 폴더의 `youtube.json`에 영상 ID, 확인한 상태(초안·예약·공개), 검증 시각과 원본 영상의 SHA-256을 기록한다. 예약과 공개를 확인하면 각 시각과 확인된 재생목록 ID를 갱신한다. 재시도할 때는 기존 영상 ID와 원본 해시를 대조해 같은 영상을 이어서 처리한다.

제작과 검수를 마친 회차는 YouTube Studio에서 [덕담집 사주극장 @deokdam-saju](https://www.youtube.com/@deokdam-saju)에 공개한다. 한국어 SRT를 첨부하고 AI 사용을 표시한다. 제작 완료, 웹 카드 공개, YouTube 영상 공개, 재생목록 추가를 각각 확인한다. [공개 쇼츠 재생목록](https://www.youtube.com/playlist?list=PLdR732KbVakE) 게시 초안에는 공개 웹의 `/cards/<회차 슬러그>?utm_source=youtube` 주소와 창작·AI 사용 안내를 쓴다. 프로필에 해당 회차 링크가 등록되어 있으면 쇼츠에서 프로필을 거쳐 웹 카드로 이동할 수 있다. [YouTube 쇼츠 링크 안내](https://support.google.com/youtube/answer/13748639?hl=ko) · [AI 사용 공개](https://support.google.com/youtube/answer/14328491?hl=ko)

`/stories`의 채널 플레이어는 환경변수 `DEOKDAM_SHORTS_PLAYLIST_ID`로 지정한 목록을 사용한다. 변수 미설정 시 채널의 기본 목록을 사용하며 빈 문자열을 명시하면 플레이어가 숨는다. 영상이 공개되고 삽입이 허용되면 [회차 목록](apps/web/src/shared/episodes.json)의 해당 항목에 실제 `youtubeVideoId`를 넣어 카드 내 재생을 연결한다. 플레이어는 열기 버튼을 눌렀을 때 YouTube의 개인정보 보호 강화 주소를 불러온다. [YouTube 동영상·재생목록 삽입](https://support.google.com/youtube/answer/171780?hl=ko)

### 로컬에서 다시 만들기

코드, 원화와 컷 편집표가 준비되면 저장소 루트에서 웹을 실행하고 아래 순서로 다시 제작할 수 있다. `PYTHON`은 [Story Studio 로컬 영상 환경](../story-studio/apps/engine/README.md)의 가상환경 Python을 가리킨다. 기존 모델 폴더는 `STORY_STUDIO_DATA_DIR`로 지정한다.

```sh
episode=bul-kyeonneunde-wae-deo-an-boyo
export STORY_STUDIO_DATA_DIR="$PWD/projects/deokdam/.data/studio-runtime"
export SHORTS_HOME="$PWD/projects/deokdam/.data/shorts"
mkdir -p "$SHORTS_HOME"
take=$(mktemp -d "$SHORTS_HOME/render.XXXXXXXX")
motion="$PWD/projects/deokdam/shorts/motion/$episode"
"$PYTHON" projects/deokdam/shorts/prepare.py "$episode" --site http://127.0.0.1:3460 \
  --motion-dir "$motion" --output "$take/input"
projects/story-studio/shorts render-story "$take/input" "$take/export"
cover="projects/deokdam/shorts/art/${episode}-cover.jpg"
captions="projects/deokdam/shorts/captions/${episode}.srt"
if [ -f "$cover" ]; then cp "$cover" "$take/export/cover.jpg"; fi
if [ -f "$captions" ]; then { cat "$captions"; printf '\n'; } > "$take/export/captions.srt"; fi
projects/story-studio/shorts verify "$take/export/short.mp4" --seconds 60
```

〈불 켰는데 왜 더 안 보여?〉는 6번 손 그림자, 9번 스탠드 이동, 12번 토끼 손그림자의 동작 클립을 Git에서 불러온다. 12컷 원화와 대사·효과음을 함께 사용해 [검증 해시](shorts/motion/bul-kyeonneunde-wae-deo-an-boyo/manifest.json)에 있는 60초 원본과 대조할 수 있다. [게시용 한국어 자막](shorts/captions/bul-kyeonneunde-wae-deo-an-boyo.srt)과 전용 표지도 보관한다.

〈문이 반밖에 안 열려〉는 Git에 보관한 6번·10번 문 동작 클립과 나머지 장면의 원화, 대사와 효과음을 사용한다. 렌더한 영상의 SHA-256을 [검증 해시](shorts/motion/muni-banbakke-an-yeollyeo/manifest.json)의 `masterSha256`과 대조할 수 있다. [게시용 한국어 자막](shorts/captions/muni-banbakke-an-yeollyeo.srt)과 전용 표지도 같은 경로 규칙으로 찾을 수 있다.

〈김만 쏙 벗겼어?〉는 Git에 넣은 7번·10번 동작 클립, 11번에서 김을 베어 무는 원화 세 장, 대사와 효과음을 그대로 사용한다. 같은 Story Studio 환경에서 렌더하고 [검증 해시](shorts/motion/gimman-ssok-beotgyeosseo/manifest.json)의 `masterSha256`와 대조할 수 있다. [게시용 한국어 자막](shorts/captions/gimman-ssok-beotgyeosseo.srt)과 전용 표지도 보관한다.

〈첫 장에 고래가 나와〉는 `daily/2026-12-06/source-2100/movement`에 보관한 8번 컷의 종이 접기 모션을 `--motion-dir`로 전달한다. [게시용 한국어 자막](shorts/captions/cheot-jange-gorae.srt)과 전용 표지도 보관한다.

〈누나, 상자에서 소리 나〉는 컵과 종이가 움직이는 원화를 순서대로 보여준다. 발화 길이에 맞춰 나눈 [게시용 한국어 자막](shorts/captions/sangjaeseo-sori-na.srt)과 전용 표지를 함께 보관한다. 〈엄마, 아직 활 안 내렸어〉처럼 Wan으로 만든 동작 영상이 있는 회차는 `animate.py "$episode" --output "$take/motion"`을 실행한 뒤 `prepare.py`에 `--motion-dir "$take/motion"`을 추가한다. 검수한 모션을 보관했다면 그 폴더를 사용한다.

## 사주와 맞춤 덕담

만세력은 브라우저에서 `korean-lunar-calendar`와 `lunar-typescript`로 계산한다. 음력과 윤달 입력을 양력에 대응시키고, 태어난 시각과 절기 경계는 한국 표준시(UTC+9)로 비교한다. 태어난 시각을 모르면 시주를 미상으로 두고, 그날 절입 시각에 따라 년주나 월주가 달라질 수 있으면 해당 기둥도 미상으로 표시한다. [한국천문연구원 월력요항](https://astro.kasi.re.kr/life/pageView/1)

| 기능      | 내부 Qwen에 전달하는 내용                                                                           | 오류 시 이용 방법                                                        |
| --------- | --------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------ |
| 개인 풀이 | 일간의 오행, 선택한 고민, 선택 입력으로 분류한 경험 주제. 모델은 검수한 실천 후보 중 하나를 고른다. | 입력을 유지한 채 다시 시도하거나 브라우저에서 기본 풀이를 열 수 있다.    |
| 맞춤 덕담 | 받을 사람과 상황. 모델이 짧은 덕담을 새로 쓰고 편집창에 넣는다.                                     | 적어 둔 내용과 이전 초안을 유지하며 다시 시도하거나 직접 편집할 수 있다. |

생년월일·출생 시각·전체 원국·과거 경험 원문은 브라우저에 둔다. 맞춤 덕담의 받을 사람과 상황은 생성 요청 때 내부 모델에 전달하며 데이터베이스, 분석, 공유 URL에 저장하지 않는다. 기록에는 저장을 누르거나 복사·PNG 저장·공유에 성공했을 때 최종 편집 문장을 남긴다.

운영 웹은 전용 Docker 네트워크에서 모델을 호출하고, 로컬 웹은 루프백의 3467번 포트로 호출한다. 두 기능은 같은 모델을 사용한다.

[개인 풀이 구현](apps/web/src/features/reading/ai.ts) · [자료 검색](apps/web/src/features/reading/knowledge/store.ts) · [맞춤 덕담 생성](apps/web/src/features/postcard/ai.ts) · [공용 모델 연결](apps/web/src/shared/local-model.ts)

### 로컬 모델 실행

운영과 같은 Qwen3.5 0.8B 모델을 Mac에서 확인하려면 [llama.cpp 릴리스](https://github.com/ggml-org/llama.cpp/releases/tag/b12774)의 `llama-server`를 사용한다. 모델을 받은 뒤 두 터미널에서 각각 실행한다. 모델 이름은 서버의 별칭과 맞춘다.

```sh
bash projects/deokdam/deploy/shared-instance/fetch-model.sh projects/deokdam/.data/inference
llama-server --host 127.0.0.1 --port 3467 --alias deokdam-saju \
  --model projects/deokdam/.data/inference/Qwen3.5-0.8B-Q4_0.gguf \
  --n-gpu-layers 0 --no-repack --threads 1 --threads-batch 1 --threads-http 2 --ctx-size 2048 \
  --batch-size 128 --ubatch-size 128 --parallel 1 --cache-ram 0 \
  --reasoning off --sleep-idle-seconds 120 --no-webui
```

```sh
DEOKDAM_AI_MODEL=deokdam-saju DEOKDAM_AI_LOCAL_PORT=3467 yarn workspace @side/deokdam dev
```

### 사주 자료 검색

브라우저에서 계산한 일간 오행과 선택한 고민으로 SQLite의 `sqlite-vec`에서 자료 한 건과 실천 후보 세 건을 찾는다. 내부 Qwen은 자료와 경험 주제를 참고해 실천을 하나 고르고, 화면은 검수한 풀이와 실천을 보여준다.

[자료 원고](apps/web/src/features/reading/knowledge/corpus.ts)에는 오행 다섯 건과 일곱 가지 고민의 실천 자료 21건이 있다. 오행은 『서경』 「홍범」을 참고해 요약했고, 실천 자료는 덕담집에서 작성했다. [『서경』 「홍범」](https://ctext.org/shang-shu/great-plan/zh) · [한국민족문화대백과사전 사주](https://encykorea.aks.ac.kr/Article/E0025957)

AI 풀이를 처음 요청하면 자료, 이용 선택지 조합 35개, 경험 주제 7개의 벡터를 `apps/web/.data/reading-knowledge.sqlite`에 설치한다. 웹 프로세스에 쓰기 권한이 있는 전용 볼륨을 지정하려면 `DEOKDAM_READING_DB`에 SQLite 파일의 절대 경로를 둔다. 주문 DB와 분리하고 출생 정보와 경험 원문은 브라우저에 둔다. 임베딩은 `multilingual-e5-small`로 미리 계산한다. [모델 카드](https://huggingface.co/intfloat/multilingual-e5-small)

검색할 자료의 제목·본문이나 고민 선택지를 편집한 뒤에 임베딩 파일을 다시 만든다. 화면에 보여주는 조언 문구는 그대로 편집할 수 있다. PyTorch, Transformers와 Hugging Face Hub가 설치된 Python을 `PYTHON`에 지정한다. 첫 생성은 모델을 덕담집의 `.data/embedding-models`에 받는다. 완성한 스냅샷을 원고와 함께 저장하면 웹 실행 중에는 별도 임베딩 서버가 필요 없다.

```sh
yarn workspace @deokdam/web reading:embed
```

## 연동과 운영 상태

| 기능                 | 활성 조건과 확인 범위                                                                                                                                                                                                                                                                                                                                                                                                                |
| -------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Google·카카오 로그인 | 제공자별 웹 클라이언트 ID와 시크릿을 함께 설정한다. 로컬과 운영 origin에 각각 일치하는 콜백 주소를 등록한다. 운영에서 두 제공자의 로그인 시작과 취소 후 복귀를 확인했다.                                                                                                                                                                                                                                                             |
| 보상형 광고          | `DEOKDAM_REWARDED_AD_UNIT`에 Google Ad Manager 웹 보상형 동영상 단위를 설정한다. 본인 풀이에서 성인으로 계산된 이용자가 광고를 선택하면 SDK가 로드된다. 재생이 가능한 환경에서 GPT의 보상 이벤트를 받으면 해당 브라우저 탭에서 추가 풀이를 연다. [Google 보상형 광고 예제](https://developers.google.com/publisher-tag/samples/display-rewarded-ad)                                                                                  |
| 7일 리포트           | 채널 연동이 완료된 포트원 상점·카드 채널과 API 시크릿, 문의 이메일, 공개 origin, 전용 SQLite 절대 경로를 설정한다. 로그인하고 성인 확인을 마치면 4,900원 카드 결제를 진행할 수 있다. 발급 전 서버가 포트원 응답의 상점, 주문 번호, 금액, 통화와 승인 상태를 확인한다. 2026년 11월 29일 운영에는 결제 준비 안내와 첫째 날 미리보기가 표시된다. [포트원 결제 연동](https://developers.portone.io/opi/ko/integration/start/v2/checkout) |
| 구매 복구와 환불     | 같은 로그인 제공자·계정으로 구매 내역을 다시 열 수 있다. 내역에서 승인·취소 상태를 확인하고 환불을 요청하면 담당자가 포트원 관리자에서 처리한다. 주문과 리포트 상태는 영구 볼륨에 보관한다. [포트원 사주·운세 업종 안내](https://help.portone.io/content/high-risk-industry)                                                                                                                                                         |
| Amplitude            | 전용 분석 키를 설정한 환경에서 이벤트를 보낸다. 첫 풀이, 기록, 회차 이동, 광고 보상, 결제 발급을 관찰하며 버튼 클릭과 서버 승인 이벤트를 구분한다. 출생 정보·경험과 덕담 입력 원문은 수집하지 않는다.                                                                                                                                                                                                                                |

## 로그인과 기록장

Google 웹 OAuth와 카카오 로그인에 각각 `/api/auth/google/callback`, `/api/auth/kakao/callback`을 등록한다. 운영 origin은 `https://deokdam.bambyul.com`, 로컬은 `http://127.0.0.1:3460` 또는 `http://localhost:3460`이다. 카카오에서 로그인 기능과 클라이언트 시크릿을 활성화한다.

비회원의 풀이·실천·저장한 덕담은 기기에 남는다. 그 기기에서 로그인하면 현재 계정에 동기화된다. 구버전에서 만든 기록은 기록장에서 가져오기 버튼을 눌러 옮긴다. 계정·세션·기록은 `DEOKDAM_ACCOUNT_DB`에 보관하며 로컬 기본값은 `.data/accounts.sqlite`, 운영은 영구 볼륨의 `/var/lib/deokdam/orders/accounts.sqlite`다. [구현 계획과 검증 기준](docs/account-and-reading-plan.md)

공개 이야기·풀이·덕담·상점은 1시간 공용 캐시를 사용한다. 메뉴의 로그인 상태는 `/api/auth/status`에서 `private, no-store` 응답으로 읽으며, 개인 기록 API는 비회원 요청에 `401`을 반환한다.

로컬 개발 서버에서 `apps/web/.env.local`에 `DEOKDAM_LOCAL_LOGIN=1`을 설정하면 `POST /api/auth/local-login`이 계정 A·B의 실제 세션 쿠키를 발급한다. 다음 요청으로 화면을 열지 않고 기록장 접근을 확인할 수 있다.

```sh
origin=http://127.0.0.1:3460
jar=$(mktemp)
curl -sS -o /dev/null -w '%{http_code}\n' -c "$jar" -H "Origin: $origin" \
  --data 'account=A' "$origin/api/auth/local-login"   # 303
curl -sS -o /dev/null -w '%{http_code}\n' -b "$jar" "$origin/api/journal"  # 200
curl -sS -o /dev/null -w '%{http_code}\n' -b "$jar" -c "$jar" -H "Origin: $origin" \
  -X POST "$origin/api/auth/logout"                  # 303
curl -sS -o /dev/null -w '%{http_code}\n' -b "$jar" "$origin/api/journal"  # 401
rm -f "$jar"
```

Playwright는 3461번 포트와 전용 DB를 사용한다. 같은 브라우저 컨텍스트의 `request.post`로 세션을 열면 해당 컨텍스트의 페이지에도 쿠키가 적용된다. 운영 빌드는 테스트 로그인 요청에 404로 응답한다.

## 운영 배포

공용 EC2에서 Node.js 24 웹 컨테이너와 llama.cpp 모델 컨테이너를 운영한다. 웹이 SQLite를 조회하고 Docker 내부 네트워크로 모델을 호출한다. `Services`는 Linux amd64에서 단위·브라우저 테스트, SQLite 확장, 실제 추론, Caddy 설정을 검사하고 main에서 검증한 웹 이미지를 발행한다. 운영 설치, 이미지 교체와 복구는 [덕담집 공용 EC2 배포](deploy/shared-instance/README.md)를 따른다.

첫 무료 풀이를 본 성인 100명 중 20명이 7일 동안 서로 다른 3일에 기록하고, 성인 확인 후 결제 안내를 본 100명 중 3명이 구매한다는 가설을 관찰한다. 각 사용자가 처음 본 날부터 7일을 집계한다. 공개 영상에서 회차 카드로 오는 비율과 카드에서 실천을 기록하는 비율을 따로 확인한다.

## 검증

```sh
yarn workspace @side/deokdam check
yarn workspace @side/deokdam test:e2e
yarn workspace @side/deokdam build
```

E2E는 전용 포트에서 Chromium 모바일·데스크톱 화면을 연다. 공개 카드, 당일 기록 보존, 기본 풀이 복구, 가벼운 요청 본문, 광고 보상 이벤트 전후를 확인한다. 결제는 테스트 가맹점 설정과 격리 DB로 로그인 복귀, 계정 분리와 주문 가격을 확인한다. 승인·취소 응답은 내부 주문과 대조하는 테스트로 검증한다.

[사주 통합 테스트](apps/web/src/features/reading/ai.integration.spec.ts)는 로컬 모델을 연결한 격리 웹 서버에 취업, 자녀 응원, 대입 풀이와 맞춤 덕담을 요청한다. CI는 운영 Compose의 웹 포트만 루프백에 임시로 연결해 같은 테스트를 실행한다. [공개 페이지 통합 테스트](apps/web/src/app/public-pages.integration.spec.ts)는 운영 빌드의 캐시 적중, 주제별 콘텐츠, 추적 쿼리와 쿠키 공유, 결제가 비활성화된 미리보기와 비공개 응답 헤더를 확인한다.

```sh
DEOKDAM_TEST_ORIGIN=http://127.0.0.1:3469 yarn workspace @deokdam/web test:integration
```
