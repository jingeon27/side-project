'use client';

import Image from 'next/image';

import { useMutation } from '@tanstack/react-query';
import { useForm, useWatch } from 'react-hook-form';

import { Button } from '@side/design-system/ui/button';

import { DeokPostcard } from '@/features/journal/DeokPostcard';
import { messageSave } from '@/features/journal/message-save';
import { MessageDraft } from '@/features/journal/MessageDraft';
import { track } from '@/shared/analytics/browser';
import { event } from '@/shared/analytics/events';
import { episodes, findEpisode } from '@/shared/episodes';

const initialDrafts = Object.fromEntries(episodes.map(({ slug, message }) => [slug, message]));

export function CardStudio() {
  const form = useForm({ defaultValues: { template: episodes[0]?.slug ?? '', drafts: initialDrafts } });
  const { isReady } = form.formState;
  const template = form.register('template');
  const slug = useWatch({ control: form.control, name: 'template' });
  const episode = findEpisode(slug);
  const field = `drafts.${slug}` as const;
  const draft = useWatch({ control: form.control, name: field, defaultValue: episode?.message ?? '' });
  const save = useMutation(messageSave);
  if (!episode) return null;

  const handleSubmit = form.handleSubmit((values) => {
    const text = values.drafts[values.template]?.trim();
    const selection = findEpisode(values.template);
    if (!text || !selection) return;
    track(event.MessageCreateClicked, { episode: selection.slug, topic: selection.topic, surface: 'cards' });
    save.mutate({ episode: selection.slug, text, notice: true });
  });

  return (
    <form className="reading-form" onSubmit={handleSubmit}>
      <div className="reading-scroll">
        <div className="site-width cards-page-width reading-form-body">
          <header className="episode-heading reading-heading">
            <h1>덕담 만들기</h1>
            <p>상황에 맞는 문장을 고르고, 내 말투로 고쳐 엽서로 보낼 수 있어요.</p>
          </header>
          <fieldset className="card-templates" disabled={!isReady}>
            <legend>덕담 문장 고르기</legend>
            {episodes.map((option) => (
              <label key={option.slug} className="card-template">
                <input
                  type="radio"
                  value={option.slug}
                  defaultChecked={option.slug === episodes[0]?.slug}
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
          <DeokPostcard
            title={episode.title}
            art={episode.image}
            message={draft}
            source={{ surface: 'cards', episode: episode.slug, topic: episode.topic }}
            onMessageExport={(text) => save.mutate({ episode: episode.slug, text })}
          >
            <MessageDraft field={form.register(field)} initial={episode.message} ready={isReady} />
          </DeokPostcard>
        </div>
      </div>
      <div className="form-action-bar">
        <div className="site-width cards-page-width form-action-inner">
          <Button type="submit" disabled={!isReady || !draft.trim()} loading={save.isPending} fullWidth>
            덕담 만들기
          </Button>
        </div>
      </div>
    </form>
  );
}
