import { continueLocalModel, localModel, runLocalInference } from '@/shared/local-model';

import { postcardDraftSchema, type TPostcardPrompt } from './contracts';
import { situationDetails } from './situation';
import { phrasesFromSituation } from './situation-phrases';
import { groundedContinuation } from './writing-continuation';
import { writingFrame, writingVoice, type TVoice } from './writing-examples';

const singleSentence = 'root ::= [가-힣 ,]{10,88} [.!]';
const sceneWords =
  /면접|시험|발표|공연|무대|생일|생신|이사|퇴임|은퇴|개업|빵집|꽃집|카페|도시락|자전거|수영|전시|입학|졸업|출근|취업|운전|병원|수술|출산|결혼|연주|경기|이별|휴직|복귀|새집|꽃다발|서류|메일함/g;
const startingRole =
  /^(엄마|아빠|오빠|누나|언니|형님|형|동생|친구|사장님|부장님|반장님|팀장님|선생님|할머니|할아버지)(?:야|아)?(?=[ ,]|$)/;
const ordinal = /(?:스무|서른|마흔|쉰|여든|두|세|네|다섯|여섯|일곱|여덟|아홉|열) 번째/g;
const unsuitable =
  /(?:무조건|반드시|분명히|틀림없이).{0,12}(?:합격|성공|붙을)|(?:합격|성공).{0,8}(?:보장|확실)|합격(?:을)?\s*할\s*거(?:야|예요)|^(?:네|아니요|안녕하세요)[!,]?\s*$|^(?:네|아니요),|말하고 싶|전하고 싶|응원한다고 (?:전하|말해)|제안으로|수고에 대한 감사|말씀하신 상황|요청에 따라|(?:다음과 같이|문장|메시지).{0,12}(?:적어|작성해|써)\s*(?:드|줄)|(?:손편지|받을 사람|문장입니다|편지입니다|에 대한 편지|에 대한 말|정확한 답변|안 좋은 일을 하지)|(?:퇴임|은퇴)하시길|(?:면접|발표)[을를] 보고 떨려|[가-힣](?:요도|고마요)[.! ,]|([가-힣 ,]{5,})\1|([가-힣])\2{2,}/u;
const embeddedTime = /어제|지난\s*주|다음\s*주|다음\s*달|그저께|모레|내일|오늘 밤|새벽|주말/g;

function normalize(value: string) {
  return value.replace(/[^가-힣]/g, '');
}

function smoothMessage(raw: string, voice: TVoice) {
  const message = raw
    .trim()
    .replace(/\s+([.!])/g, '$1')
    .replace(/고맙다고 (?:말하고|전하고) 싶어요/g, '고마워요')
    .replace(/감사하다고 (?:말하고|전하고) 싶어요/g, '감사해요')
    .replace(/축하하고 싶어요/g, '축하해요')
    .replace(/(을|를) 연 (?:친구|동생)를 (?=축하)/g, '$1 연 거 ')
    .replace(/네 생각해(?=[.!])/g, '네 생각하고 있어');
  if (voice === '존댓말') return message;
  return message
    .replace(/축하(?:드립니다|드려요|합니다|해요)(?=[,.!])/g, '축하해')
    .replace(/감사(?:드립니다|해요|합니다)(?=[,.!])/g, '고마워')
    .replace(/([가-힣]+(?:해|워|어|네|래|지|게|데|니까))요(?=[,.!])/g, '$1');
}

function sharesDetail(message: string, situation: string) {
  const details = situation.match(sceneWords);
  if (details) return details.some((word) => message.includes(word));
  const words = situation.match(/[가-힣]{3,}/g) ?? [];
  const candidates = words.filter((word) => !/싶어|싶습|했어|부탁|말해|상황|대해서|어떻게/.test(word));
  return candidates.length === 0 || candidates.some((word) => message.includes(word.slice(0, 3)));
}

function hasDifferentRecipient(message: string, prompt: TPostcardPrompt) {
  const role = message.match(startingRole)?.[1];
  return role !== undefined && !prompt.recipient.includes(role);
}

function readMessage(
  raw: string,
  prompt: TPostcardPrompt,
  voice: TVoice,
  frame: ReturnType<typeof writingFrame>,
  story: ReturnType<typeof situationDetails>,
  phrasing: ReturnType<typeof phrasesFromSituation>,
  isPhraseComposition = false,
) {
  const message = smoothMessage(raw, voice);
  if (!/^[가-힣 ,.!]+$/u.test(message) || !/[.!]$/.test(message)) return undefined;

  const original = normalize(prompt.situation);
  const example = normalize(frame.example[voice].message);
  const inputContainsTime: string[] = prompt.situation.match(embeddedTime) ?? [];
  const clauses = message.split(',').map((clause) => normalize(clause));
  const firstPart = message.split(',')[0];
  const anchors = isPhraseComposition
    ? [story.waiting, story.planned, ...(phrasing?.anchors ?? [])]
    : [story.waiting, story.planned];
  const candidates = firstPart && firstPart !== message ? [message, firstPart.trim() + '.'] : [message];

  for (const candidate of candidates) {
    const result = postcardDraftSchema.safeParse({ message: candidate });
    if (!result.success) continue;
    const normalized = normalize(candidate);
    if (
      normalized.length < 7 ||
      original.includes(normalized) ||
      example.includes(normalized) ||
      unsuitable.test(candidate) ||
      hasDifferentRecipient(candidate, prompt) ||
      /[.!].+[.!]/.test(candidate) ||
      (candidate === message && new Set(clauses).size !== clauses.length) ||
      (candidate.includes('축하') && /감사(?:해요|해|합니다)[.!]$/.test(candidate)) ||
      (candidate.match(sceneWords) ?? []).some((word) => !prompt.situation.includes(word)) ||
      (candidate.match(ordinal) ?? []).some((value) => !prompt.situation.includes(value)) ||
      /^(?:연|만난) (?:친구|동생)가|벚꽃을 피어|제가.*알려 ?주셔서|하시면서 응원/.test(candidate) ||
      /는데.*는데|오늘 퇴임.*날마다|멀리 만났을|이사회를|같이 지내는 집이|그날의 분위기가 좋다면/.test(
        candidate,
      ) ||
      /(?:싶게|사게|있게|하게|될게요요|만나요도|거야아)[.!]$/.test(candidate) ||
      (!isPhraseComposition &&
        frame.feeling &&
        !frame.feeling.test(candidate) &&
        !(phrasing?.proposal && candidate.includes(phrasing.proposal))) ||
      (!anchors.some((anchor) => anchor && candidate.includes(anchor)) &&
        !sharesDetail(candidate, prompt.situation)) ||
      (candidate.match(embeddedTime) ?? []).some((time) => !inputContainsTime.includes(time))
    ) {
      continue;
    }
    if (
      story.waiting &&
      !/(?:기다리|기다려|(?:연락|결과|답장|답변|소식|회신|알림).{0,10}(?:없|안 와|안 왔|늦))/.test(candidate)
    ) {
      continue;
    }
    if (story.waiting?.includes(' ') && !candidate.includes(story.waiting)) continue;
    if (story.waiting && /(?:예정|앞두고|앞둔|보실 때|보러|잘 다녀|합격했|받았군|왔구나)/.test(candidate)) {
      continue;
    }
    if (phrasing?.proposal && !candidate.includes(phrasing.proposal)) continue;
    if (story.planned && /(?:어제|오늘).*?(?:마쳤|해냈|잘했|공연을 했|끝냈)/.test(candidate)) continue;
    if (story.planned?.includes(' ') && !candidate.includes(story.planned)) continue;
    if (
      story.planned &&
      /객석|관객석/.test(prompt.situation) &&
      !/(?:객석|관객석)에서.*(?:응원할|힘을 보탤|박수)/.test(candidate)
    ) {
      continue;
    }
    if (
      story.planned &&
      /같이 연습|먼저 들어 줄/.test(candidate) &&
      !/연습|같이\s*준비/.test(prompt.situation)
    ) {
      continue;
    }
    if (voice === '존댓말' && !/(?:요|니다|세요)[.!]$/.test(candidate)) continue;
    if (voice === '반말' && /(?:요|니다|세요)[.!]$/.test(candidate)) continue;
    if (/(?:내일|모레).*?(?:했지|했어|했어요|잘했|마쳤|해냈)/.test(candidate)) continue;
    if (/다음 (?:주|달)/.test(prompt.situation) && /오늘도?|이번\s*(?:주|달)|이미/.test(candidate)) continue;
    return result.data.message;
  }
  return undefined;
}

function writePrompt(input: TPostcardPrompt, voice: TVoice, frame: ReturnType<typeof writingFrame>) {
  const example = frame.example[voice];
  const recipient = input.recipient.replace(/\s+/g, ' ');
  const situation = input.situation.replace(/\s+/g, ' ');
  return (
    '받는 사람에게 바로 보낼 한국어 손편지 한 문장입니다. 상황이나 사람을 바꾸지 않습니다.\n' +
    '말투: ' +
    voice +
    '\n' +
    '전하는 마음: ' +
    frame.intent +
    '\n\n' +
    '상황: ' +
    example.situation +
    '\n' +
    '보낼 말: ' +
    example.message +
    '\n\n' +
    '받는 사람: ' +
    recipient +
    '\n' +
    '상황: ' +
    situation +
    '\n' +
    '보낼 말:'
  );
}

export async function writePostcard(prompt: TPostcardPrompt, signal: AbortSignal) {
  const config = localModel();
  if (!config) throw new Error('Local model unavailable');
  signal.throwIfAborted();

  const voice = writingVoice(prompt.recipient);
  const story = situationDetails(prompt.situation);
  const frame = writingFrame(prompt.situation, Boolean(story.waiting));
  const original = writePrompt(prompt, voice, frame);
  const timeout = AbortSignal.any([signal, AbortSignal.timeout(60_000)]);
  const continuation = groundedContinuation(prompt.situation, voice, story);
  const phrasing = phrasesFromSituation(prompt.situation, voice);

  return runLocalInference(async () => {
    const raw = await continueLocalModel(config, {
      prompt: original,
      grammar: singleSentence,
      temperature: 0.15,
      maxTokens: 64,
      signal: timeout,
    });
    const message = raw && readMessage(raw, prompt, voice, frame, story, phrasing);
    if (message) return message;

    if (continuation) {
      const rewritten = await continueLocalModel(config, {
        prompt: original + ' ' + continuation.prefix,
        grammar: continuation.grammar,
        temperature: 0.35,
        maxTokens: 64,
        signal: timeout,
      });
      const sentence = rewritten && continuation.read(rewritten);
      const result = sentence && readMessage(sentence, prompt, voice, frame, story, phrasing);
      if (result) return result;
    }

    if (phrasing) {
      const rewritten = await continueLocalModel(config, {
        prompt: original + '\n' + phrasing.section + '\n보낼 말:',
        grammar: phrasing.grammar,
        temperature: 0.4,
        maxTokens: 96,
        signal: timeout,
      });
      const sentence = rewritten && phrasing.read(rewritten);
      const result = sentence && readMessage(sentence, prompt, voice, frame, story, phrasing, true);
      if (result) return result;
    }
    throw new Error('Invalid postcard generation');
  });
}
