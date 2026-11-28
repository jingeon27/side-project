import type { TVoice } from './writing-examples';

const scenePhrase =
  /(?:^|\s)((?:[가-힣]{1,10}\s+)?[가-힣]{2,12}?)(에게서|에게|에서|에는|의|은|는|이|가|을|를|에|와|과)(?=\s|$)/g;
const intendedWords =
  /(?:^|[.!?,]\s*)((?:[가-힣]{1,9}\s+){0,3}[가-힣]{1,10}자)고\s*(?:말|전하|전해)|((?:같이|함께)(?:\s+[가-힣]{1,9}){1,4})\s*보고\s*싶/;
const thankFor = /(?:^|[.!?,]\s*)([가-힣 ]{2,36}?(?:주셔서|줘서))(?=\s|[.!?,]|$)/;
const termsWithoutScene =
  /^(?:이야기|상황|마음|기도|덕담|격려|말씀|한마디|문장|이번|오늘|어제|내일|이번 달|요즘|지금|그때|오랜만|제가|나는)$/;

function anchorsFrom(situation: string) {
  const clauses = situation.split(/[.!?,]/);
  const phrases = clauses.flatMap((clause) =>
    Array.from(clause.trim().matchAll(scenePhrase), (match) => {
      const words = match[1]?.trim().split(/\s+/) ?? [];
      const last = words.at(-1) ?? '';
      const first = words[0] ?? '';
      const description =
        words.length > 1 &&
        !termsWithoutScene.test(first) &&
        !/(?:는데|었고|했고|라고|면서|어도|는데요|처음으로)$/.test(first);
      const text = description ? words.join(' ') : last;
      return { text, location: /에서|에는|^에$/.test(match[2] ?? ''), last };
    }),
  );
  return phrases
    .filter(
      ({ text, last }) => text.length >= 2 && !termsWithoutScene.test(text) && !termsWithoutScene.test(last),
    )
    .slice(0, 8);
}

function subjectMarker(text: string) {
  return (text.charCodeAt(text.length - 1) - 0xac00) % 28 === 0 ? '가' : '이';
}

function choices(items: string[]) {
  return [...new Set(items)].map((item) => JSON.stringify(item)).join(' | ');
}

function phrases(section: string, lead: string[], bridge: string[], finish: string[]) {
  return {
    section,
    grammar: [
      'root ::= " " lead " " bridge " " finish [.!]',
      'lead ::= ' + choices(lead),
      'bridge ::= ' + choices(bridge),
      'finish ::= ' + choices(finish),
    ].join('\n'),
    read(raw: string) {
      const text = raw.trim();
      if (!/[.!]$/.test(text)) return undefined;
      const statement = text.slice(0, -1);
      const fitted = lead.some((start) =>
        bridge.some((middle) => finish.some((end) => statement === start + ' ' + middle + ' ' + end)),
      );
      return fitted ? text : undefined;
    },
  };
}

interface ISituationPhrases {
  anchors: string[];
  proposal?: string;
  section: string;
  grammar: string;
  read(raw: string): string | undefined;
}

function statedProposal(situation: string, voice: TVoice) {
  const proposal = situation.match(intendedWords);
  if (proposal?.[1]) {
    if (voice === '반말') return proposal[1];
    const stem = proposal[1].slice(0, -1);
    const final = stem.charCodeAt(stem.length - 1);
    const topic = (final - 0xac00) % 28 === 8 ? stem.slice(0, -1) + String.fromCharCode(final - 8) : stem;
    return topic + '는 것도 좋겠어요';
  }
  if (proposal?.[2]) return proposal[2] + (voice === '반말' ? ' 보고 싶어' : ' 보고 싶어요');
  return undefined;
}

export function phrasesFromSituation(situation: string, voice: TVoice): ISituationPhrases | undefined {
  const anchors = anchorsFrom(situation);
  if (!anchors.length) return undefined;
  const names = anchors.map(({ text }) => text);
  const casual = voice === '반말';
  const proposal = statedProposal(situation, voice);
  if (proposal) {
    return {
      anchors: names,
      proposal,
      ...phrases(
        '상황에 나온 구체적인 일에서 전하고 싶은 제안으로 이어지는 말.',
        names.flatMap((name) => [name + ' 생각이 자꾸 날 때는,', name + ' 얘기가 떠오르면,']),
        ['잠깐', '기분도 바꿀 겸', '마음도 나눌 겸'],
        [proposal, '우리 ' + proposal],
      ),
    };
  }

  const favor = situation.match(thankFor)?.[1]?.trim();
  if (favor && /고마|고맙|감사/.test(situation)) {
    const places = anchors.filter(({ location }) => location).map(({ text }) => text);
    const invitation = /초대해|불러/.test(favor) && places.length > 0;
    return {
      anchors: names,
      ...phrases(
        '상황에 나온 일과 고마웠던 행동에 대해 직접 고마움을 전하는 말.',
        invitation ? places.map((place) => place + '에') : names.map((name) => name + ' 이야기도 기억나고,'),
        [favor, favor.replace(/주셔서$|줘서$/, casual ? '줘서' : '주셔서')],
        casual
          ? ['정말 고마워', '진심으로 고마워', '마음에 오래 남을 것 같아']
          : ['정말 고마워요', '진심으로 감사해요', '마음에 오래 남을 것 같아요'],
      ),
    };
  }

  const positive = /축하|자랑스럽|기특|대견/.test(situation);
  const apologize = /미안|사과/.test(situation);
  const message = positive
    ? casual
      ? ['진심으로 축하해', '정성 들인 게 정말 대단해', '계속 응원할게']
      : ['진심으로 축하드려요', '정성 들인 게 정말 대단해요', '계속 응원할게요']
    : apologize
      ? casual
        ? ['늘 마음에 걸렸어, 미안해', '내가 서툴렀어, 미안해', '마음 쓰이게 해서 미안해']
        : ['마음 쓰이게 해서 죄송해요', '진심으로 미안해요', '편하실 때 이야기하고 싶어요']
      : casual
        ? ['나는 네 편이야', '마음이 복잡하면 언제든 얘기해 줘', '내 마음도 함께 보낼게']
        : ['제가 응원할게요', '마음이 복잡하시면 언제든 이야기해 주세요', '제 마음도 함께 보낼게요'];
  return {
    anchors: names,
    ...phrases(
      '상황 속 실제 장면을 언급하고 받을 사람에게 마음을 직접 전하는 말.',
      names.map((name) => name + subjectMarker(name) + ' 생각날 때,'),
      casual
        ? ['마음을 담아', '네 생각을 하면서', '조용히 마음으로']
        : ['마음을 담아', '그 일을 떠올리면서', '조용히 마음으로'],
      message,
    ),
  };
}
