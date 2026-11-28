import type { TVoice } from './writing-examples';

function alternatives(words: string[]) {
  return words.map((word) => JSON.stringify(word)).join(' | ');
}

function continuation(prefix: string, middle: string[], closing: string[]) {
  return {
    prefix,
    grammar: [
      'root ::= " " middle " " closing [.!]',
      'middle ::= ' + alternatives(middle),
      'closing ::= ' + alternatives(closing),
    ].join('\n'),
    read(content: string) {
      const value = content.trim();
      if (!/[.!]$/.test(value)) return undefined;
      const statement = value.slice(0, -1);
      const matched = middle.some((start) => closing.some((end) => statement === start + ' ' + end));
      return matched ? prefix + ' ' + value : undefined;
    },
  };
}

export function groundedContinuation(situation: string, voice: TVoice) {
  const casual = voice === '반말';
  const event = situation.match(/면접|발표/)?.[0];
  const futureDate = situation.match(/내일|모레/)?.[0];
  const anticipation = /앞둔|앞두|예정|떨려|떨린|긴장|준비 중|준비하고|한다던/.test(situation);
  if (event && (futureDate || anticipation) && !/(?:어제|지난주).*?(?:발표|면접)/.test(situation)) {
    const first = /(?:첫|처음)\s*(?:면접|발표)/.test(situation);
    const occasion = [futureDate, first ? '첫' : undefined, event].filter(Boolean).join(' ');
    const canRehearse = /연습|같이\s*준비|함께\s*준비/.test(situation);
    const offer = canRehearse
      ? casual
        ? ['같이 연습하자', '한 번 같이 맞춰 보자', '내가 옆에서 들어 줄게']
        : ['같이 연습해 봐요', '제가 먼저 들어 볼게요', '함께 한 번 맞춰 봐요']
      : casual
        ? ['천천히 준비해도 괜찮아', '나는 네 편이야', '네 속도로 해봐, 응원할게']
        : ['천천히 시작해도 괜찮아요', '마음으로 응원할게요', '준비하신 만큼 편하게 이야기해 보세요'];
    return continuation(
      occasion + (event === '발표' ? '를' : '을') + ' 앞두고',
      ['긴장되면', '마음이 복잡하면', '부담되면'],
      offer,
    );
  }

  if (/수술/.test(situation) && /회복|쉬/.test(situation)) {
    return continuation(
      '수술받고 쉬는 동안',
      ['조급해하지 말고', '다른 일은 잠시 미뤄두고', '지금은 몸부터 돌보고'],
      casual
        ? ['푹 쉬어', '천천히 회복하자', '무리하지 않았으면 좋겠어']
        : ['푹 쉬세요', '천천히 기운을 찾으시면 좋겠어요', '조금씩 회복하시길 바라요'],
    );
  }

  const retirement = situation.match(/퇴임|은퇴|정년/)?.[0];
  if (retirement) {
    const teaching = /가르쳐|수업|강의/.test(situation);
    const lastClass = /마지막\s*수업/.test(situation);
    const prefix = lastClass
      ? '마지막 수업을 마치고 ' + retirement + '을 맞으신 지금,'
      : retirement + '을 맞아';
    return continuation(
      prefix,
      teaching
        ? ['그동안 하나씩 가르쳐 주셔서', '배울 때마다 곁에서 도와주셔서', '오랫동안 차근차근 가르쳐 주셔서']
        : ['함께한 시간을 떠올리니', '오랫동안 함께할 수 있어서', '그동안 한결같이 함께해 주셔서'],
      casual
        ? ['참 고마웠어', '정말 고마워', '함께한 시간을 오래 기억할게']
        : ['정말 감사해요', '마음 깊이 감사드려요', '함께한 시간을 오래 기억할게요'],
    );
  }

  if (/이사|새집/.test(situation) && /첫날/.test(situation)) {
    const house = /이사/.test(situation) ? '이사한 집에서' : '새집에서';
    return continuation(
      house + ' 보내는 첫날,',
      ['혼자 있는 게 허전하면', '새 동네가 아직 낯설면', '마음이 조금 허전하면'],
      casual
        ? ['언제든 전화해', '잠깐 같이 얘기하자', '아무 때나 연락 줘']
        : ['언제든 연락 주세요', '편하실 때 전화 주세요', '언제든 같이 이야기해요'],
    );
  }

  if (/서류/.test(situation) && /결과/.test(situation)) {
    return continuation(
      '서류 결과를 기다리느라',
      /메일함/.test(situation)
        ? ['메일함만 들여다보게 되면', '마음이 자꾸 쓰이면', '메일함이 자꾸 생각나면']
        : ['마음이 자꾸 쓰이면', '앉아 있기가 힘들면', '잠이 잘 안 오면'],
      casual
        ? ['잠깐 한숨 돌려도 괜찮아', '부담되면 나한테도 얘기해 줘', '잠시 쉬어도 괜찮아']
        : ['잠시 한숨 돌려도 괜찮아요', '부담되면 편하게 이야기해 주세요', '잠깐 쉬어도 괜찮아요'],
    );
  }

  if (/생일|생신/.test(situation) && /멀[리어]|못\s*만나|함께할 수 없/.test(situation)) {
    const age = situation.match(/[가-힣]{1,7} 번째(?= 생일)/)?.[0];
    const birthday = age ? age + ' 생일을' : '생일을';
    return continuation(
      '멀리 있어도',
      ['네 생각을 하면서', '마음으로라도', '함께한 날들을 떠올리며'],
      /생신/.test(situation)
        ? ['생신을 축하드려요', '오늘 생신을 축하드립니다']
        : casual
          ? [birthday + ' 축하해', birthday + ' 진심으로 축하해']
          : [birthday + ' 진심으로 축하드려요', birthday + ' 축하해요'],
    );
  }

  const kindness = situation.match(/(?:^|[.!?,]\s*)([가-힣 ]{5,41}?(?:주셔서|줘서))(?=\s|[.!?,]|$)/);
  if (kindness?.[1] && /고마|고맙|감사/.test(situation)) {
    return continuation(
      kindness[1].trim(),
      casual ? ['늘', '마음 깊이', '정말'] : ['진심으로', '늘', '마음 깊이'],
      casual
        ? ['고마워', '고맙게 생각해', '큰 힘이 됐어']
        : ['고마워요', '감사해요', '고맙게 생각하고 있어요'],
    );
  }

  return undefined;
}
