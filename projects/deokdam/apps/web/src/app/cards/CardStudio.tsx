'use client';

import Image from 'next/image';

import { useMutation } from '@tanstack/react-query';
import { FormProvider, useForm, useWatch } from 'react-hook-form';

import { Button } from '@side/design-system/ui/button';

import { DeokPostcard } from '@/features/journal/DeokPostcard';
import { messageSave } from '@/features/journal/message-save';
import { MessageDraft } from '@/features/journal/MessageDraft';
import type { ICardForm } from '@/features/postcard/card-form';
import { customPostcardSource, customPostcardTitle } from '@/features/postcard/contracts';
import { usePostcardGeneration } from '@/features/postcard/use-postcard-generation';
import { track } from '@/shared/analytics/browser';
import { event } from '@/shared/analytics/events';
import { episodePostcardImage, episodes, findEpisode } from '@/shared/episodes';

import { CustomPrompt } from './CustomPrompt';

const initialDrafts = {
  ...Object.fromEntries(episodes.map(({ slug, message }) => [slug, message])),
  custom: '',
};

export function CardStudio() {
  const form = useForm<ICardForm>({
    defaultValues: { template: 'custom', drafts: initialDrafts, recipient: '', situation: '' },
  });
  const { isReady } = form.formState;
  const template = form.register('template');
  const slug = useWatch({ control: form.control, name: 'template' });
  const episode = findEpisode(slug);
  const field = `drafts.${slug}` as const;
  const draft = useWatch({ control: form.control, name: field, defaultValue: episode?.message ?? '' });
  const save = useMutation(messageSave);
  const generation = usePostcardGeneration(form);
  const generateFirst = !episode && !draft.trim();
  const source = episode
    ? { surface: 'cards' as const, episode: episode.slug, topic: episode.topic }
    : customPostcardSource;

  const handleSubmit = form.handleSubmit((values) => {
    const text = values.drafts[values.template]?.trim();
    const selection = findEpisode(values.template);
    if (!text) return;
    track(
      event.MessageCreateClicked,
      selection
        ? { episode: selection.slug, topic: selection.topic, surface: 'cards' }
        : customPostcardSource,
    );
    save.mutate({ episode: selection?.slug, text, notice: true });
  });

  return (
    <FormProvider {...form}>
      <form className="reading-form" onSubmit={handleSubmit}>
        <div className="reading-scroll">
          <div className="site-width cards-page-width reading-form-body">
            <header className="episode-heading reading-heading">
              <h1>덕담 만들기</h1>
              <p>누구에게 어떤 말을 전하고 싶은지 적으면, 엽서에 쓸 초안을 만들어 드려요.</p>
            </header>
            <CustomPrompt generation={generation} showButton={!generateFirst} />
            <details className="card-template-picker">
              <summary>기존 덕담 문장 고르기</summary>
              <fieldset className="card-templates" aria-label="덕담 문장 고르기" disabled={!isReady}>
                <label className="card-template">
                  <input
                    type="radio"
                    value="custom"
                    defaultChecked
                    {...template}
                    onChange={(change) => {
                      void template.onChange(change);
                      track(event.CardTemplateSelected, { source: 'custom' });
                    }}
                  />
                  <span>맞춤 덕담</span>
                </label>
                {episodes.map((option) => (
                  <label key={option.slug} className="card-template">
                    <input
                      type="radio"
                      value={option.slug}
                      aria-labelledby={option.slug + '-title'}
                      aria-describedby={option.slug + '-message'}
                      {...template}
                      onChange={(change) => {
                        void template.onChange(change);
                        track(event.CardTemplateSelected, { episode: option.slug, topic: option.topic });
                      }}
                    />
                    {option.image && <Image src={option.image} width={64} height={48} sizes="64px" alt="" />}
                    <span className="card-template-text">
                      <strong id={option.slug + '-title'}>{option.title}</strong>
                      <span id={option.slug + '-message'}>{option.message}</span>
                    </span>
                  </label>
                ))}
              </fieldset>
            </details>
            <DeokPostcard
              title={episode?.title ?? customPostcardTitle}
              art={episodePostcardImage(episode)}
              message={draft}
              source={source}
              onMessageExport={(text) => save.mutate({ episode: episode?.slug, text })}
            >
              <MessageDraft field={form.register(field)} initial={episode?.message ?? ''} ready={isReady}>
                {!episode && (
                  <p className="small-muted postcard-storage">
                    엽서를 저장·공유하거나 문장을 복사하면 편집한 문장이 기록에 남아요. 아래 버튼으로도 기록할
                    수 있어요.
                  </p>
                )}
              </MessageDraft>
            </DeokPostcard>
          </div>
        </div>
        <div className="form-action-bar">
          <div className="site-width cards-page-width form-action-inner">
            {generateFirst ? (
              <Button
                type="button"
                disabled={!isReady}
                loading={generation.pending}
                onClick={generation.handleBegin}
                fullWidth
              >
                맞춤 문구 만들기
              </Button>
            ) : (
              <Button type="submit" disabled={!isReady || !draft.trim()} loading={save.isPending} fullWidth>
                {episode ? '덕담 만들기' : '덕담 기록에 남기기'}
              </Button>
            )}
          </div>
        </div>
      </form>
    </FormProvider>
  );
}
