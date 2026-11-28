const stillWaiting = /아직|한\s*번도|안\s*(?:왔|와|났|나|온)|오지\s*않|나오지\s*않|없|미정|기다리|기다려/;
const receivedOutcome = /(?:결국|드디어)\s*(?:왔|나왔|받았|합격|붙었)|(?:받았|나왔)는데/;
export const supportRequested = /응원|격려|힘을\s*(?:주|보태)|힘내|용기를/;
const plannedDate = /내일|모레|이번\s*주말|다음\s*(?:주|달)/;

function waitingSubject(situation: string) {
  for (const clause of situation.split(/[.!?,]/)) {
    if (!stillWaiting.test(clause) || receivedOutcome.test(clause)) continue;
    const label = clause.match(
      /(?:^|\s)(?:([가-힣]{2,9})\s+)?(연락|결과|답장|답변|소식|회신|알림)(?=[은는이가을를도\s]|$)/,
    );
    if (!label?.[2]) continue;
    const descriptiveWord = label[1];
    return descriptiveWord && !/아직|아무|언제|계속|어떤|오래|한동안|기다|없는|지원했/.test(descriptiveWord)
      ? descriptiveWord + ' ' + label[2]
      : label[2];
  }
  return undefined;
}

function plannedSubject(situation: string) {
  const label = situation.match(
    /(?:([가-힣]{2,9})\s+)?(면접|발표|공연|연주|경기|시험|무대|첫 출근)(?=[에은는이가을를로하\s]|$)/,
  );
  if (label?.[2]) {
    const descriptiveWord = label[1];
    return descriptiveWord &&
      !/내일|모레|오늘|어제|주말|처음|때문|위해|지원|^[가-힣]+[은는이가을를로에]$/.test(descriptiveWord)
      ? descriptiveWord + ' ' + label[2]
      : label[2];
  }

  const activity = situation.match(
    /(?:^|\s)((?:[가-힣]{1,9}\s+){0,2}[가-힣]{2,9})(?:을|를|에)\s*(?:맡게|나가게|시작하게|선보이게|올리게|참가하게|받게|열게|앞두고)/,
  );
  return activity?.[1]?.replace(/^(?:처음으로|다음\s*주|이번\s*주말에)\s+/, '');
}

export function situationDetails(situation: string) {
  const waiting = waitingSubject(situation);
  const date = situation.match(plannedDate)?.[0];
  const ahead = /앞둔|앞두|예정|떨려|떨린|긴장|준비 중|준비하고|하게 됐|서게 됐|나가게 됐/.test(situation);
  const happened = /(?:어제|지난\s*주).*?(?:끝났|마쳤|열었|했어|면접|발표|공연)/.test(situation);
  const planned = !waiting && (date || ahead) && !happened ? plannedSubject(situation) : undefined;
  return {
    waiting,
    planned,
    date,
    first: /(?:첫\s*(?:면접|발표|공연|연주|무대|시험)|처음(?:으로)?\s)/.test(situation),
  };
}

export function objectMarker(word: string) {
  const ending = word.charCodeAt(word.length - 1) - 0xac00;
  return ending % 28 === 0 ? '를' : '을';
}
