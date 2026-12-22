'use client';

import { type ReactNode } from 'react';
import Link from 'next/link';

import { useMutation } from '@tanstack/react-query';
import { ArrowLeft, ChevronDown, Clover, ShieldCheck } from 'lucide-react';
import { Controller, useForm, useWatch } from 'react-hook-form';

import { Button } from '@side/design-system/ui/button';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@side/design-system/ui/select';
import { toast } from '@side/design-system/ui/sonner';

import { RewardedReading } from '@/features/ads/RewardedReading';
import type { TActivityPage } from '@/features/journal/activity';
import { saveActivity } from '@/features/journal/device-history';
import { RecordForm } from '@/features/journal/RecordForm';
import { track } from '@/shared/analytics/browser';
import { event } from '@/shared/analytics/events';
import { topics, type TTopic } from '@/shared/topics';

import { BirthChartReport, BirthChartSummary } from './BirthChartReport';
import { stems } from './calendar-symbols';
import type { IChart } from './chart';
import {
  BirthDateError,
  birthSchema,
  type TBirthInput,
  type TReading,
  type TReadingInput,
} from './contracts';
import { classifyExperience, experienceThemes } from './experience';
import { createBasicReading, elementDescriptions, practiceFor } from './interpretation';
import { readCachedReading, rememberReading } from './local-reading';
import { requestReading } from './reading-client';
import { readingDisplayCopy } from './reading-copy';

interface IReadingForm extends TBirthInput {
  concern: TReadingInput['concern'];
  pastExperience: string;
}

interface IResult {
  birth: TBirthInput;
  chart: IChart;
  input: TReadingInput;
  reading: TReading;
}

const experienceExamples = {
  job: '친구와 면접 답변을 소리 내 연습했더니 다음 날 말이 편했어요.',
  parent: '아이에게 저녁 메뉴를 물어보니 먼저 학교 얘기를 꺼냈어요.',
  admission: '모의고사에서 틀린 문제를 이유별로 나누니 복습할 순서가 보였어요.',
};

function focusResultHeading(heading: HTMLHeadingElement | null) {
  heading?.focus();
}

export function PersonalReading({
  topic,
  adUnit,
  children,
}: {
  topic: TTopic;
  adUnit?: string;
  children: ReactNode;
}) {
  const concernOptions = topics[topic].concerns.map(({ id, label }) => ({ value: id, label }));
  const form = useForm<IReadingForm>({
    defaultValues: {
      concern: topics[topic].concerns[0].id,
      calendar: 'solar',
      date: '',
      time: '',
      leapMonth: false,
      pastExperience: '',
    },
  });
  const calendar = useWatch({ control: form.control, name: 'calendar' });
  const { root: requestError, date: dateError, time: timeError } = form.formState.errors;

  const archive = useMutation({
    mutationFn: (page: Extract<TActivityPage, { kind: 'reading' }>) => saveActivity(page),
    onSuccess: (result) => {
      if (result.created) track(event.HistorySaved, { kind: 'reading', location: result.location });
    },
    onError: () => toast.error('풀이를 기록에 담지 못했어요. 아래에서 다시 저장할 수 있어요.'),
  });
  const readingRequest = useMutation({
    mutationFn: async ({
      values,
      fallback,
    }: {
      values: IReadingForm;
      fallback: boolean;
    }): Promise<IResult | undefined> => {
      const birth = birthSchema.safeParse(values);
      if (!birth.success) {
        const issue = birth.error.issues[0];
        form.setError(
          issue?.path[0] === 'time' ? 'time' : 'date',
          { message: issue?.message ?? '입력한 생년월일과 출생 시각을 확인해 주세요.' },
          { shouldFocus: true },
        );
        return;
      }
      form.clearErrors();
      const experience = classifyExperience(values.pastExperience);
      track(event.ReadingRequested, { topic, withExperience: Boolean(experience) });
      try {
        const { calculateChart } = await import('./chart');
        const chart = calculateChart(birth.data);
        const input: TReadingInput = { topic, concern: values.concern, element: chart.element, experience };
        const cached = readCachedReading(input);
        const reading = cached ?? (fallback ? createBasicReading(input) : await requestReading(input));
        rememberReading(input, reading);
        track(event.ReadingShown, {
          topic,
          mode: reading.mode,
          cached: Boolean(cached),
          adult: chart.adult,
          grounded: Boolean(reading.sources?.length),
          withExperience: Boolean(experience),
        });
        const practice = practiceFor(input);
        archive.mutate({
          kind: 'reading',
          topic,
          concern: input.concern,
          element: input.element,
          reading: { ...reading, action: reading.action ?? practice.action },
        });
        return { birth: birth.data, chart, input, reading };
      } catch (reason) {
        if (reason instanceof BirthDateError) {
          form.setError('date', { message: reason.message }, { shouldFocus: true });
          return;
        }
        form.setError('root', {
          type: 'unavailable',
          message: '지금 풀이를 불러오지 못했어요. 다시 시도하거나 기본 풀이를 열어보세요.',
        });
      }
    },
    gcTime: 0,
  });
  const handleReading = (values: IReadingForm, fallback = false) =>
    readingRequest.mutateAsync({ values, fallback });
  const result = readingRequest.data;

  if (result) {
    const practice = practiceFor(result.input);
    const reading = readingDisplayCopy(result.reading);
    const action = reading.action || practice.action;
    const sources = reading.sources ?? [];
    const concern = topics[topic].concerns.find(({ id }) => id === result.input.concern)?.label;
    const dayStem = stems[result.chart.day.stem];
    return (
      <div className="reading-result">
        <Button
          variant="ghost"
          icon={<ArrowLeft size={16} aria-hidden />}
          onClick={() => readingRequest.reset()}
        >
          입력으로 돌아가기
        </Button>
        <header className="reading-result-heading">
          <p className="label">{topics[topic].label}</p>
          <h1 tabIndex={-1} ref={focusResultHeading}>
            내 사주 풀이
          </h1>
          <p>
            일간{' '}
            <strong>
              {dayStem.name}({result.chart.day.stem})
            </strong>
            , {dayStem.polarity}의 {elementDescriptions[result.chart.element].label}
          </p>
        </header>
        <section className="reading-panel reading-interpretation" aria-labelledby="today-reading-title">
          <h2 id="today-reading-title">{reading.mode === 'ai' ? '오늘의 AI 풀이' : '오늘의 기본 풀이'}</h2>
          <p className="reading-concern">{concern}</p>
          <p className="reading-copy">{reading.interpretation}</p>
          {result.input.experience && (
            <div className="reading-experience-note">
              <h3>내가 적은 경험과 이어보기</h3>
              <p>
                <strong>{experienceThemes[result.input.experience].label}</strong>
              </p>
              <p>{experienceThemes[result.input.experience].followUp}</p>
            </div>
          )}
        </section>
        <BirthChartSummary chart={result.chart} birth={result.birth} />
        <section className="reading-action" aria-labelledby="reading-action-title">
          <header className="reading-action-heading">
            <div className="label">
              <Clover size={18} aria-hidden />
              오늘의 덕
            </div>
            <h2 id="reading-action-title">{action}</h2>
            {reading.example && (
              <div className="reading-example">
                <h3>이렇게 해보세요</h3>
                <p>{reading.example}</p>
              </div>
            )}
          </header>
          <RecordForm action={action} alternative={practice.alternative} topic={topic} />
        </section>
        {archive.isError && archive.variables && (
          <Button variant="secondary" onClick={() => archive.variables && archive.mutate(archive.variables)}>
            이 풀이 다시 저장
          </Button>
        )}
        {archive.isPending && (
          <p className="small-muted" role="status">
            이 풀이를 보관하고 있어요.
          </p>
        )}
        {archive.isSuccess && (
          <p className="small-muted">
            {archive.data.location === 'device' && '이 기기에 보관했어요. '}
            <Link
              className="plain-link"
              href="/journal"
              prefetch={false}
              onClick={() => track(event.HistoryOpenClicked, { surface: 'reading' })}
            >
              기록장에서 다시 보기
            </Link>
          </p>
        )}
        <BirthChartReport chart={result.chart} input={result.input} />
        <details
          className="reading-basis"
          onToggle={(change) => {
            if (change.currentTarget.open)
              track(event.ReadingBasisOpened, { topic, mode: result.reading.mode });
          }}
        >
          <summary>
            {sources.length ? '계산 기준과 참고 자료' : '만세력 계산 기준'}
            <ChevronDown size={17} aria-hidden />
          </summary>
          <div className="reading-basis-content">
            <p>
              년주와 월주는 한국 시각의 절기 경계로, 일주와 시주는 한국 시각의 날짜와 시각대로 계산해요. 네
              기둥을 구하는 방법은{' '}
              <a
                className="plain-link"
                href="https://encykorea.aks.ac.kr/Article/E0025957"
                target="_blank"
                rel="noreferrer"
              >
                한국민족문화대백과사전의 사주 항목
              </a>
              에서, 절기가 드는 시각은{' '}
              <a
                className="plain-link"
                href="https://astro.kasi.re.kr/life/pageView/1"
                target="_blank"
                rel="noreferrer"
              >
                한국천문연구원 월력요항
              </a>
              에서 확인할 수 있어요.
            </p>
            {sources.length > 0 && (
              <div className="reading-sources">
                <h3>풀이에 참고한 자료</h3>
                <p>AI는 일간의 오행과 고민, 경험의 주제를 참고해 검수한 자료에서 해볼 일을 골라요.</p>
                <ul>
                  {sources.map(({ id, title }) => (
                    <li key={id}>{title}</li>
                  ))}
                </ul>
              </div>
            )}
          </div>
        </details>
        {adUnit && result.chart.adult && (
          <RewardedReading
            key={[topic, result.input.concern, result.input.element].join('/')}
            unit={adUnit}
            input={result.input}
          />
        )}
        {result.chart.adult && topic !== 'admission' && (
          <aside className="reading-invitation">
            <p>한 주 동안 이어갈 실천을 골라보세요.</p>
            <Link className="plain-link" href={'/shop?topic=' + topic}>
              7일 풀이 미리 보기
            </Link>
          </aside>
        )}
        {children}
      </div>
    );
  }

  return (
    <form className="reading-form" onSubmit={form.handleSubmit((values) => handleReading(values))}>
      <div className="reading-scroll">
        <div className="site-width reading-width reading-form-body">
          <div className="episode-heading reading-heading">
            <h1>내 사주 풀이</h1>
            <p>
              {topic === 'parent'
                ? '부모인 내 사주로, 오늘 아이에게 건넬 말을 찾아요.'
                : '고른 고민과 만세력으로 오늘 해볼 일을 찾아요.'}
            </p>
          </div>
          {children}
          <div className="reading-fields">
            <div className="reading-field">
              <label className="field-label" htmlFor="concern" id="concern-label">
                가까운 고민
              </label>
              <Controller
                control={form.control}
                name="concern"
                render={({ field }) => (
                  <Select
                    items={concernOptions}
                    value={field.value}
                    onValueChange={(value) => {
                      if (value !== null) field.onChange(value);
                    }}
                  >
                    <SelectTrigger
                      id="concern"
                      aria-labelledby="concern-label"
                      ref={field.ref}
                      onBlur={field.onBlur}
                      className="reading-select-trigger"
                      hideIcon
                    >
                      <SelectValue />
                      <span className="reading-select-chevron">
                        <ChevronDown size={17} aria-hidden />
                      </span>
                    </SelectTrigger>
                    <SelectContent
                      align="start"
                      alignItemWithTrigger={false}
                      sideOffset={6}
                      className="reading-select-list"
                    >
                      {concernOptions.map(({ value, label }) => (
                        <SelectItem key={value} value={value} className="reading-select-option">
                          {label}
                        </SelectItem>
                      ))}
                    </SelectContent>
                  </Select>
                )}
              />
            </div>
            <div className="reading-birth">
              <fieldset className="calendar-choice">
                <legend>달력</legend>
                <label className="choice">
                  <input type="radio" value="solar" {...form.register('calendar')} />
                  양력
                </label>
                <label className="choice">
                  <input type="radio" value="lunar" {...form.register('calendar')} />
                  음력
                </label>
              </fieldset>
              {calendar === 'lunar' && (
                <label className="choice">
                  <input type="checkbox" {...form.register('leapMonth')} />
                  윤달이에요
                </label>
              )}
              <div className="birth-fields">
                <div className="reading-field">
                  <label className="field-label" htmlFor="birth-date">
                    내 생년월일
                  </label>
                  <input
                    id="birth-date"
                    inputMode="numeric"
                    placeholder="예 20010418"
                    maxLength={10}
                    aria-invalid={Boolean(dateError)}
                    aria-describedby={dateError ? 'birth-date-error birth-info' : 'birth-info'}
                    required
                    {...form.register('date')}
                  />
                  {dateError && (
                    <p className="error-text" id="birth-date-error" role="alert">
                      {dateError.message}
                    </p>
                  )}
                </div>
                <div className="reading-field">
                  <label className="field-label" htmlFor="birth-time">
                    출생 시각 <span>선택</span>
                  </label>
                  <input
                    id="birth-time"
                    type="time"
                    aria-invalid={Boolean(timeError)}
                    aria-describedby={timeError ? 'birth-time-error birth-info' : 'birth-info'}
                    {...form.register('time')}
                  />
                  {timeError && (
                    <p className="error-text" id="birth-time-error" role="alert">
                      {timeError.message}
                    </p>
                  )}
                </div>
              </div>
              <p className="birth-info small-muted" id="birth-info">
                <ShieldCheck size={16} aria-hidden />
                <span>
                  생년월일로 태어난 해, 달, 날의 기둥을 이 기기에서 계산해요. 시각을 적으면 네 번째 기둥도
                  읽을 수 있어요.
                </span>
              </p>
            </div>
            <div className="reading-field reading-experience">
              <label className="field-label" htmlFor="past-experience">
                과거에 겪은 일 <span>선택</span>
              </label>
              <p className="small-muted" id="past-experience-help">
                겪은 일과 그때 내가 한 행동을 한두 문장 적어보세요. 원문은 이 기기에 두고, 경험의 주제만
                풀이에 참고해요.
              </p>
              <textarea
                id="past-experience"
                aria-describedby="past-experience-help"
                placeholder={experienceExamples[topic]}
                rows={3}
                maxLength={360}
                {...form.register('pastExperience')}
              />
            </div>
          </div>
        </div>
      </div>
      <div className="form-action-bar">
        <div className="site-width reading-width form-action-inner">
          {form.formState.isSubmitting && (
            <p className="form-progress small-muted" role="status">
              풀이 자료를 살피고 있어요.
            </p>
          )}
          {requestError && (
            <p className="error-text" role="alert">
              {requestError.message}
            </p>
          )}
          <div className="form-action-buttons">
            <Button type="submit" loading={form.formState.isSubmitting} fullWidth>
              내 풀이 보기
            </Button>
            {requestError?.type === 'unavailable' && (
              <Button
                variant="secondary"
                onClick={form.handleSubmit((values) => handleReading(values, true))}
              >
                기본 풀이 열기
              </Button>
            )}
          </div>
        </div>
      </div>
    </form>
  );
}
