import { findEpisode } from '@/shared/episodes';

import type { TElement, TReading, TReadingInput } from './contracts';

export const elementDescriptions = {
  wood: { label: '목(木)', focus: '작은 시도를 시작하고 경험을 키우는 힘' },
  fire: { label: '화(火)', focus: '마음을 표현하고 다른 사람의 반응을 읽는 힘' },
  earth: { label: '토(土)', focus: '일상의 리듬을 되찾고 마음이 쉴 자리를 만드는 힘' },
  metal: { label: '금(金)', focus: '흩어진 생각을 정리하고 중요한 것을 고르는 힘' },
  water: { label: '수(水)', focus: '상황을 천천히 살피며 새 길을 찾는 힘' },
} satisfies Record<TElement, { label: string; focus: string }>;

function episodePractice(slug: string) {
  const episode = findEpisode(slug);
  if (!episode) throw new Error('Missing reading practice for ' + slug);
  return { action: episode.action, alternative: episode.alternative };
}

const grades = episodePractice('seongjeokpyo-nal');

const concerns = {
  silence: {
    context:
      '답장이 계속 없으면 지금까지 준비한 게 전부 흐릿하게 느껴질 수 있어요. 오늘 확인할 범위를 좁혀두면 이미 해온 일에서 다음에도 쓸 만한 부분을 조금 더 차분하게 볼 수 있어요.',
    question: '다음 지원에서도 꼭 남기고 싶은 내 경험은 무엇인가요?',
    ...episodePractice('baek-beonjjae-jiwonseo'),
    example:
      '친구에게 첫 줄만 보여주고 “내가 뭘 했는지 한 번 읽고 알겠어?”라고 물어보세요. 답이 막연하다면 누구를 도왔는지, 내가 먼저 한 일이 무엇이었는지 한 가지를 넣어 보세요.',
  },
  comparison: {
    context:
      '친구의 합격 소식 앞에서 반가움과 조급함이 함께 올라올 수 있어요. 두 마음을 하나로 정리하려고 애쓰다 보면 답장 한 줄도 어려워져요.',
    question: '다른 사람의 소식에서 잠시 눈을 돌리면, 지난달과 비교해 내게 달라진 것은 무엇인가요?',
    ...episodePractice('chingu-hapgyeok'),
    example:
      '친구에겐 “그동안 준비하느라 고생했어”라고 적고, 내 메모엔 “오늘은 지원서 한 장을 마쳤다”처럼 실제로 한 일을 남겨 보세요.',
  },
  interview: {
    context:
      '면접을 앞두고 문장을 매끈하게 고치는 데 오래 머무를 수 있어요. 질문이 예상과 조금 달라도 다시 돌아갈 수 있는 실제 경험이 있으면 말을 시작하기가 한결 쉬워져요.',
    question: '말을 고르기 전에, 질문을 들었을 때 가장 먼저 떠오르는 실제 장면은 무엇인가요?',
    action: '내가 했던 일을 한 문장으로 말해보기',
    alternative: '면접에서 꺼내고 싶은 경험 하나 적어보기',
    example:
      '“손님이 같은 질문을 반복해서, 제가 안내문을 다시 썼어요”처럼 내가 겪은 상황과 행동을 한 문장으로 말해 보세요. 두 번째에는 첫 문장을 듣는 사람에게 넘겨주듯 천천히 말해 보세요.',
  },
  'first-words': {
    context:
      '아이 마음이 궁금해도 묻는 순간 재촉처럼 들릴까 조심스러울 수 있어요. 잠깐 말문이 트이는 순간을 만들면 그다음 이야기를 아이가 고를 여유가 생겨요.',
    question: '최근 아이가 먼저 이야기를 꺼냈던 때는 무엇을 함께 하고 있었나요?',
    ...episodePractice('jiwotda-sseun-katok'),
    example:
      '“오늘은 만두랑 김밥 중에 뭐가 좋아?”라고 물어본 뒤, 아이가 고를 때까지 잠깐 기다려 보세요. 메뉴 이야기만 하고 저녁을 보내도 괜찮아요.',
  },
  waiting: {
    context:
      '아이의 결과를 기다리다 보면 불안해서 먼저 말을 꺼내고 싶을 수 있어요. 걱정이 올라오는 순간을 알아채고, 아이와 내가 정할 수 있는 오늘 일정에 눈을 돌려 봐요.',
    question: '지금 내 마음을 가라앉히는 데 도움이 되는 익숙한 일은 무엇인가요?',
    action: '아이에게 같이 밥 먹을 시간을 물어보기',
    alternative: '기다리면서 나도 오늘 해낸 일 하나 적기',
    example:
      '“오늘 저녁은 몇 시쯤 같이 먹을까?” 하고 물어보세요. 시간을 정했으면 결과 얘기를 꺼낼지 잠시 맡겨 두고 밥을 준비해도 좋아요.',
  },
  scores: {
    context:
      '발표 시간만 생각하다 보면 확인하고 난 다음의 일은 좀처럼 그려지지 않아요. 그때 어떤 기분이 들지 아직 모르더라도, 나를 편하게 해주는 환경은 미리 떠올려 볼 수 있어요.',
    question: '발표를 본 다음 제일 먼저 듣고 싶은 말이나 곁에 두고 싶은 사람이 있나요?',
    ...grades,
    example:
      '결과를 열기 전에 가족에게 “확인하고 나면 잠깐 혼자 있다가 저녁에 이야기하고 싶어”처럼 필요한 시간을 먼저 알려주세요.',
  },
  'family-talk': {
    context:
      '성적 얘기를 어디서부터 시작할지 모를 땐 대화의 첫 순서를 정해봐요. 지금 어떤 마음인지 먼저 말하면 가족도 어떤 반응을 바라는지 알아듣기 쉬워요.',
    question: '가족에게 지금 당장 설명할 수 있는 부분과, 시간이 조금 더 필요한 부분은 무엇인가요?',
    ...grades,
    example:
      '“점수를 보여주기 전에 고생했다는 말을 듣고 싶어. 질문은 밥 먹고 나서 해줄래?”라고 필요한 말과 시점을 함께 전해 보세요.',
  },
} satisfies Record<
  TReadingInput['concern'],
  { context: string; question: string; action: string; alternative: string; example: string }
>;

export function practiceFor(input: TReadingInput) {
  return concerns[input.concern];
}

export function createBasicReading(input: TReadingInput): TReading {
  const practice = practiceFor(input);
  return {
    mode: 'basic',
    interpretation: practice.context,
    action: practice.action,
    example: practice.example,
  };
}
