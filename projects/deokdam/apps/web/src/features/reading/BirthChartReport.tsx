import { branches, seasons, stems, type TBranch, type TStem } from './calendar-symbols';
import type { IChart, IChartPillar } from './chart';
import type { TBirthInput, TReadingInput } from './contracts';
import { elementDescriptions, practiceFor } from './interpretation';

const pillarNames = [
  { key: 'year', label: '년주', period: '해' },
  { key: 'month', label: '월주', period: '달' },
  { key: 'day', label: '일주', period: '날' },
  { key: 'time', label: '시주', period: '시각' },
] as const satisfies readonly { key: keyof IChart; label: string; period: string }[];

function formatDate(date: string) {
  const digits = date.replaceAll('-', '');
  return digits.slice(0, 4) + '년 ' + Number(digits.slice(4, 6)) + '월 ' + Number(digits.slice(6)) + '일';
}

function pillarName(pillar: IChartPillar) {
  return stems[pillar.stem].name + branches[pillar.branch].name;
}

const symbols = { ...stems, ...branches };
function symbolLabel(symbol: TStem | TBranch) {
  return symbols[symbol].name + '(' + symbol + ')';
}

export function BirthChartSummary({ chart, birth }: { chart: IChart; birth: TBirthInput }) {
  const calendar = birth.calendar === 'solar' ? '양력' : '음력';
  return (
    <section className="chart-summary" aria-labelledby="chart-summary-title">
      <h2 id="chart-summary-title">생년월일에서 읽은 네 기둥</h2>
      <p className="chart-birth">
        <strong>
          {calendar} {formatDate(birth.date)}
          {birth.calendar === 'lunar' && birth.leapMonth && ' (윤달)'}
        </strong>
        {birth.calendar === 'lunar' && <span>양력으로 바꾸면 {formatDate(chart.solarDate)}</span>}
        <span>{birth.time ? `한국 시각 ${birth.time}` : '출생 시각 미상'}</span>
      </p>
      <dl className="chart-pillars" aria-label="사주의 네 기둥">
        {pillarNames.map(({ key, label, period }) => {
          const pillar = chart[key];
          return (
            <div key={key} data-day={key === 'day' || undefined}>
              <dt>
                {label} <span>{period}</span>
              </dt>
              <dd>{pillar ? pillarName(pillar) : '미상'}</dd>
              {pillar && (
                <dd aria-hidden="true">
                  {pillar.stem}
                  {pillar.branch}
                </dd>
              )}
            </div>
          );
        })}
      </dl>
      <p>
        한 기둥을 이루는 두 글자 중 앞 글자는 <strong>천간</strong>, 뒤 글자는 <strong>지지</strong>예요. 두
        글자를 짝지어 해, 달, 날, 시각을 기록한 것을 간지라고 해요.
      </p>
    </section>
  );
}

export function BirthChartReport({ chart, input }: { chart: IChart; input: TReadingInput }) {
  const dayStem = stems[chart.day.stem];
  const yearBranch = chart.year && branches[chart.year.branch];
  const monthBranch = chart.month && branches[chart.month.branch];
  const timeBranch = chart.time && branches[chart.time.branch];
  return (
    <section className="chart-report" aria-labelledby="chart-title">
      <header>
        <h2 id="chart-title">네 기둥을 하나씩 읽기</h2>
        <p>전통 명리에서는 각 기둥으로 내가 자란 환경, 나 자신, 가까운 관계를 돌아봤어요.</p>
      </header>
      <div className="chart-meanings">
        <section>
          <h3>년주 {chart.year && pillarName(chart.year)}</h3>
          {yearBranch && chart.year ? (
            <p>
              명리 달력에서 해는 입춘을 기준으로 바뀌어요. 태어난 해의 천간은 ‘{symbolLabel(chart.year.stem)}
              ’, 지지는 ‘{symbolLabel(chart.year.branch)}’예요. 년지에 대응하는 동물은 {yearBranch.animal}
              이고, 년주 전체는 집안이나 어린 시절에 접한 환경처럼 내가 출발한 자리를 돌아볼 때 읽었어요.
            </p>
          ) : (
            <p>
              태어난 날이 입춘 경계에 걸려 있어요. 입춘 전후에 따라 해의 글자가 달라지므로 시각이 없으면
              년주를 미상으로 남겨요.
            </p>
          )}
        </section>
        <section>
          <h3>월주 {chart.month && pillarName(chart.month)}</h3>
          {monthBranch && chart.month ? (
            <p>
              월주는 태어난 달의 간지예요. 입춘, 경칩처럼 달의 시작을 정하는 열두 절기에서 월주가 바뀌어요.
              전통에서는 자라며 익숙해진 환경과 계절을 읽는 데 썼어요. 월주의 뒤 글자 ‘
              {symbolLabel(chart.month.branch)}’는 {monthBranch.term}부터 시작하는 {monthBranch.season}의 한
              구간을 가리켜요. 앞 글자 ‘{symbolLabel(chart.month.stem)}’는 그 해의 천간과 달의 순서를 함께
              써서 정해요.
            </p>
          ) : (
            <p>
              태어난 날이 달의 간지가 바뀌는 절기에 걸려 있어요. 출생 시각에 따라 월주가 달라지므로 월주의
              글자와 계절은 미상으로 남겨요.
            </p>
          )}
        </section>
        <section>
          <h3>일주 {pillarName(chart.day)}</h3>
          <p>
            태어난 날에 붙는 두 글자예요. 앞 글자 ‘{symbolLabel(chart.day.stem)}’는 나를 중심에 놓고 읽는{' '}
            <strong>일간</strong>이고, 뒤 글자 ‘{symbolLabel(chart.day.branch)}’는 <strong>일지</strong>예요.
            전통에서는 두 글자를 함께 놓고 자신과 가까운 관계를 돌아봤어요.
          </p>
        </section>
        <section>
          <h3>시주 {chart.time && pillarName(chart.time)}</h3>
          {timeBranch && chart.time ? (
            <p>
              시주의 뒤 글자 ‘{symbolLabel(chart.time.branch)}’는 {timeBranch.hours}의 시각대를 가리켜요. 앞
              글자 ‘{symbolLabel(chart.time.stem)}’는 출생일과 시각대를 함께 보고 정해요. 전통에서는 후대나
              오래 가꿔가는 일과 연결해 읽었어요.
            </p>
          ) : (
            <p>
              태어난 시각을 적지 않아 시주를 미상으로 남겼어요. 시주가 비어 있어도 태어난 날에 해당하는 일주와
              일간은 읽을 수 있어요.
            </p>
          )}
        </section>
      </div>
      <section className="chart-reflection">
        <h3>일간 {symbolLabel(chart.day.stem)}의 비유</h3>
        <p>
          이 일간은 {dayStem.polarity}의 {elementDescriptions[chart.element].label}에 속해요. 전통에서는{' '}
          <strong>{dayStem.image}</strong>에 빗대어 보고, 이 장면에서 ‘
          {elementDescriptions[chart.element].focus}’을 읽어요.
        </p>
        {monthBranch && (
          <p>
            일간을 태어난 계절인 <strong>{monthBranch.season}</strong>에 놓고도 읽어 볼 수 있어요.{' '}
            {seasons[monthBranch.season]}
          </p>
        )}
        <p>
          이 비유를 지금의 고민에 가져오면 이런 질문이 남아요. <strong>{practiceFor(input).question}</strong>
        </p>
      </section>
    </section>
  );
}
