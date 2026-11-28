import type { TElement } from './contracts';

export const stems = {
  甲: { name: '갑', element: 'wood', polarity: '양', image: '위로 줄기를 뻗는 큰 나무' },
  乙: { name: '을', element: 'wood', polarity: '음', image: '틈을 찾아 자라는 풀과 덩굴' },
  丙: { name: '병', element: 'fire', polarity: '양', image: '넓은 곳을 밝히는 햇빛' },
  丁: { name: '정', element: 'fire', polarity: '음', image: '가까운 자리를 밝히는 등불' },
  戊: { name: '무', element: 'earth', polarity: '양', image: '넓게 자리를 잡고 받쳐주는 땅' },
  己: { name: '기', element: 'earth', polarity: '음', image: '씨를 심어 가꾸는 밭' },
  庚: { name: '경', element: 'metal', polarity: '양', image: '두드려 틀을 잡는 쇠' },
  辛: { name: '신', element: 'metal', polarity: '음', image: '세밀하게 갈고 닦는 금속' },
  壬: { name: '임', element: 'water', polarity: '양', image: '길을 따라 굽이쳐 흐르는 큰물' },
  癸: { name: '계', element: 'water', polarity: '음', image: '틈 사이로 스며드는 빗물' },
} as const satisfies Record<
  string,
  { name: string; element: TElement; polarity: '음' | '양'; image: string }
>;

export type TStem = keyof typeof stems;

export const seasons = {
  봄: '씨앗이 싹을 틔우듯, 작게 시작해 보고 손에 익는 방법을 이어가는 그림이에요.',
  여름: '자란 것이 볕을 받아 눈에 띄듯, 해온 일이나 품은 말을 밖으로 드러내고 반응을 살피는 그림이에요.',
  가을: '익은 것을 거두고 골라내듯, 쌓인 것 가운데 남길 것과 덜어낼 것을 가려보는 그림이에요.',
  겨울: '뿌리가 땅속에서 다음 철을 준비하듯, 당장 드러나는 변화가 적을 때 바탕을 돌보는 그림이에요.',
};

export const branches = {
  子: { animal: '쥐', name: '자', season: '겨울', term: '대설', hours: '23시부터 다음 날 1시 전까지' },
  丑: { animal: '소', name: '축', season: '겨울', term: '소한', hours: '1시부터 3시 전까지' },
  寅: { animal: '호랑이', name: '인', season: '봄', term: '입춘', hours: '3시부터 5시 전까지' },
  卯: { animal: '토끼', name: '묘', season: '봄', term: '경칩', hours: '5시부터 7시 전까지' },
  辰: { animal: '용', name: '진', season: '봄', term: '청명', hours: '7시부터 9시 전까지' },
  巳: { animal: '뱀', name: '사', season: '여름', term: '입하', hours: '9시부터 11시 전까지' },
  午: { animal: '말', name: '오', season: '여름', term: '망종', hours: '11시부터 13시 전까지' },
  未: { animal: '양', name: '미', season: '여름', term: '소서', hours: '13시부터 15시 전까지' },
  申: { animal: '원숭이', name: '신', season: '가을', term: '입추', hours: '15시부터 17시 전까지' },
  酉: { animal: '닭', name: '유', season: '가을', term: '백로', hours: '17시부터 19시 전까지' },
  戌: { animal: '개', name: '술', season: '가을', term: '한로', hours: '19시부터 21시 전까지' },
  亥: { animal: '돼지', name: '해', season: '겨울', term: '입동', hours: '21시부터 23시 전까지' },
} as const satisfies Record<
  string,
  { name: string; season: keyof typeof seasons; term: string; hours: string; animal: string }
>;

export type TBranch = keyof typeof branches;
