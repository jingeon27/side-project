import { supportRequested } from './situation';

export type TVoice = '반말' | '존댓말';

interface IExample {
  situation: string;
  message: string;
}

interface IWritingFrame {
  applies: RegExp;
  intent: string;
  example: Record<TVoice, IExample>;
  feeling?: RegExp;
}

const support: IWritingFrame = {
  applies: /(?:첫|처음)\s*(면접|출근|발표|공연)|떨[리려린]|긴장|면접을\s*앞|연습|발표.*앞/,
  intent: '결과를 장담하지 않고 긴장하는 사람이 준비할 수 있게 마음을 보태요.',
  feeling:
    /응원(?:할|해요|해[.!]|하고 있|합니다)|연습하|연습해 보|들어\s*[줄볼]|괜찮|전화해|연락해|잘하고|천천히|힘내|곁에|네 편|박수|힘을 보탤|부담 갖지/,
  example: {
    존댓말: {
      situation: '처음 혼자 무대에 올라 많이 떨린다고 하세요.',
      message: '처음 무대에 서는 게 긴장되시면 천천히 해 보세요, 뒤에서 응원할게요.',
    },
    반말: {
      situation: '모레 처음 발표해서 걱정하고 있어. 같이 연습할 수 있다고 말해 주고 싶어.',
      message: '모레 발표가 긴장되면 같이 연습하자, 내가 먼저 들어 줄게.',
    },
  },
};

const waiting: IWritingFrame = {
  applies: /기다리|아직|없/,
  intent: '소식이 아직 없을 때의 마음을 헤아리고, 당장 답이 오거나 일정이 잡혔다고 단정하지 않아요.',
  feeling: /응원|힘들|지치|지쳤|고생|한숨|쉬|연락해|얘기해|괜찮|곁에|네 편|마음을/,
  example: {
    반말: {
      situation: '동네 공방에 자리를 신청했는데 답장이 늦어서 자꾸 우편함을 본대.',
      message: '공방 답장을 기다리느라 마음이 지치면 잠깐 쉬어도 괜찮아, 나는 네 편이야.',
    },
    존댓말: {
      situation: '전시 지원 결과가 아직 안 와서 하루가 길게 느껴지신대요.',
      message: '전시 결과를 기다리는 시간이 길어서 지치시겠어요, 마음이 복잡하시면 편하게 이야기해 주세요.',
    },
  },
};

const frames: IWritingFrame[] = [
  {
    applies: /퇴임|은퇴|정년|마지막\s*출근/,
    intent: '오래 함께한 시간에 고마움을 전하고 새로운 시작을 응원해요.',
    feeling: /감사|고마|고맙|배웠|건강|평안|편안|응원|축하/,
    example: {
      존댓말: {
        situation: '학교를 떠나시는 날이라 그동안 차근차근 가르쳐 주신 데 감사하고 싶어요.',
        message: '오랫동안 질문을 하나씩 들어 주셔서 정말 감사하고, 앞으로의 시간도 따뜻하시길 바라요.',
      },
      반말: {
        situation: '오랫동안 일하던 직장을 이제 그만두는 날이야.',
        message: '지금까지 정말 고생 많았어, 이제는 네 속도로 하루를 보내면 좋겠어.',
      },
    },
  },
  {
    applies:
      /고마|감사|덕분|선물|챙겨\s*(?:주신|주셔|줬|줘서)|도와\s*(?:주신|주셔|줬|줘서)|가르쳐\s*(?:주신|주셔|줬|줘서)/,
    intent: '상대가 해 준 구체적인 일에 직접 고마움을 전해요.',
    feeling: /감사|고마|고맙|기뻐|기뻤|기억|든든|따뜻|마음|기분이 좋/,
    example: {
      존댓말: {
        situation: '비 오는 날 버스 정류장까지 우산을 가져다주셨어요.',
        message: '비 오는 날 우산을 들고 나와 주셔서 정말 고마워요.',
      },
      반말: {
        situation: '감기에 걸렸을 때 따뜻한 죽을 만들어 줬어요.',
        message: '감기 걸렸을 때 따뜻한 죽을 만들어 줘서 정말 고마워.',
      },
    },
  },
  {
    applies: /생일|생신|기념일/,
    intent: '상대의 특별한 날을 직접 축하해요.',
    feeling: /축하|기쁜 하루|행복한 하루|좋은 하루/,
    example: {
      존댓말: {
        situation: '아버지 생신인데 일이 생겨 직접 뵙기 어려워요.',
        message: '생신 진심으로 축하드려요, 멀리서도 아버지 생각하고 있어요.',
      },
      반말: {
        situation: '오늘 생일인데 멀리 지내서 같이 밥을 먹진 못해.',
        message: '오늘 생일 축하해, 직접 못 만나도 네 생각하고 있어.',
      },
    },
  },
  {
    applies: /개업|창업|오픈|열었|결혼|합격|졸업|입학|승진|축하/,
    intent: '상대가 이룬 일을 알아보고 기쁜 마음을 나눠요.',
    feeling: /축하|기뻐|기뻤|멋지|대단|뿌듯|좋다/,
    example: {
      존댓말: {
        situation: '오래 준비하던 첫 사진 전시를 오늘 열었어요.',
        message: '오랫동안 준비하신 전시를 열게 되신 것 진심으로 축하드려요.',
      },
      반말: {
        situation: '정성 들여 준비한 꽃집 문을 오늘 처음 열었어. 주말에 들르고 싶어.',
        message: '오래 준비한 꽃집을 열었네, 정말 축하해.',
      },
    },
  },
  {
    applies: /이사|자취|새집|낯선\s*(동네|도시|곳)/,
    intent: '낯선 곳에서 새로 시작하는 사람에게 다정히 안부를 건네요.',
    feeling: /연락|전화|응원|함께|들러|편안|따뜻|외롭|허전/,
    example: {
      존댓말: {
        situation: '처음 새 동네에서 지내시는데 아직 낯설고 조용하대요.',
        message: '낯선 동네가 아직 어색하시면 언제든 연락 주세요, 제가 안부 전하러 갈게요.',
      },
      반말: {
        situation: '먼 곳에서 혼자 지낼 생각에 첫날이 허전하대.',
        message: '낯선 곳에서 보내는 첫날이 허전하면 언제든 전화해, 목소리 들려줄게.',
      },
    },
  },
  support,
  {
    applies: /수술|회복|다쳤|감기|아프|힘들|지쳤|기다리|결과|메일함/,
    intent: '지금 힘든 상황에 공감하고 부담 없이 쉴 수 있게 마음을 보태요.',
    feeling: /쉬|한숨|힘드|고생|돌보|연락|천천히|조금씩|괜찮|기운|편안|응원|버텨|울어|건강/,
    example: {
      존댓말: {
        situation: '발목을 다쳐 집에서 쉬면서 기운을 차리고 계세요.',
        message: '발목 다치셔서 많이 힘드셨겠어요, 지금은 무리하지 말고 푹 쉬세요.',
      },
      반말: {
        situation: '시험 결과를 기다리는 시간이 길어서 많이 지쳤다고 해.',
        message: '시험 결과가 자꾸 생각나면 잠깐 한숨 돌려도 괜찮아.',
      },
    },
  },
];

const everyday: IWritingFrame = {
  applies: /.*/,
  intent: '받을 사람과 실제로 있었던 일을 떠올려 따뜻한 말을 건네요.',
  feeling:
    /고마|고맙|감사|축하|응원|좋겠|바라|생각나|기억|보고 싶|기대|미안|사과|괜찮|건강|편안|조심|즐겁게|함께하|연락|기쁜|좋았|행복|나눠|다녀와|보내세요/,
  example: {
    존댓말: {
      situation: '함께 산책한 날이 좋은 기억으로 남아서 그분께 안부를 전하고 싶어요.',
      message: '같이 걸으면서 나눈 이야기가 생각났어요, 오늘도 편안한 하루 보내세요.',
    },
    반말: {
      situation: '멀리 자전거 여행을 떠난대. 조심히 다녀오면 좋겠어.',
      message: '자전거 여행 즐겁게 다녀와, 처음 가는 길에서는 천천히 가도 좋아.',
    },
  },
};

export function writingFrame(situation: string, awaitingNews: boolean) {
  if (awaitingNews) return waiting;
  return (
    frames.find(({ applies }) => applies.test(situation)) ??
    (supportRequested.test(situation) ? support : everyday)
  );
}

export function writingVoice(recipient: string): TVoice {
  if (/존댓말|정중|높임말/.test(recipient)) return '존댓말';
  if (/반말|친구|동생|아들|딸|조카|절친|연인/.test(recipient)) return '반말';
  return '존댓말';
}
