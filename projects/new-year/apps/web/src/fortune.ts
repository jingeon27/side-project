export interface IFortune {
  title: string;
  wish: string;
  mission: string;
}

const fortunes = [
  {
    title: '약속복',
    wish: '올해 달력엔 우리 만나는 날마다 빨간 동그라미를 그려 봐요.',
    mission: '새해 첫 약속에 먹고 싶은 메뉴를 하나씩 보내 보세요.',
  },
  {
    title: '웃음꽃',
    wish: '새해에도 무슨 얘길 하던 건지 잊을 만큼 실컷 웃어요.',
    mission: '‘새해’로 한 줄씩 번갈아 이행시를 지어 보세요.',
  },
  {
    title: '먹을 복',
    wish: '올해는 붕어빵이 생각날 때마다 모퉁이 너머로 고소한 냄새가 솔솔 나길 바라요.',
    mission: '팥과 슈크림 중 하나를 골라 동시에 외쳐 보세요.',
  },
  {
    title: '여행운',
    wish: '새해엔 사진으로만 보던 풍경 속에 우리도 나란히 서 봐요.',
    mission: '함께 가고 싶은 곳의 사진을 한 장씩 보내 보세요.',
  },
  {
    title: '꿀잠',
    wish: '올해는 푹 자고 일어나 이불 속에서 느긋하게 뒹구는 아침이 많길 바라요.',
    mission: '오늘 밤 꿈에서 만날 동물을 서로 골라 주세요.',
  },
  {
    title: '작은 용기',
    wish: '새해엔 한 번쯤 해 보고 싶던 일에 신나게 첫발을 내디뎌 봐요.',
    mission: '올해 처음 해 볼 일을 하나씩 말하고 서로 응원해 주세요.',
  },
  {
    title: '뜻밖의 행운',
    wish: '새해엔 겨울 코트 주머니에서 잊고 있던 지폐를 찾은 듯한 기쁨이 자주 찾아오길 바라요.',
    mission: '오늘 발견한 작은 행운을 하나씩 들려주세요.',
  },
  {
    title: '찰떡궁합',
    wish: '올해도 우리, 같은 노래의 같은 대목을 목청껏 따라 불러요.',
    mission: '한 명은 노래를 흥얼거리고 한 명은 제목을 맞혀 보세요.',
  },
  {
    title: '여유 한 줌',
    wish: '올해는 바쁜 날에도 구름이 뭘 닮았나 잠깐씩 올려다볼 여유가 있길 바라요.',
    mission: '오늘 본 하늘 사진을 한 장씩 주고받아 보세요.',
  },
  {
    title: '칭찬 세례',
    wish: '새해엔 잘했다는 말에 어깨가 으쓱해지는 날이 많았으면 좋겠어요.',
    mission: '서로에게 잘 어울리는 상 이름을 지어 선물해 보세요.',
  },
] as const satisfies readonly IFortune[];

export function drawFortune(): IFortune {
  const index = Math.floor(Math.random() * fortunes.length);
  return { ...(fortunes[index] ?? fortunes[0]) };
}
