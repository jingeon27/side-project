'use client';

import { useMutation } from '@tanstack/react-query';
import { useForm, useWatch } from 'react-hook-form';

import { Button } from '@side/design-system/ui/button';

import { track } from '@/shared/analytics/browser';
import { event } from '@/shared/analytics/events';
import { episodePostcardImage, findEpisode } from '@/shared/episodes';
import type { TTopic } from '@/shared/topics';

import { DeokPostcard } from './DeokPostcard';
import { messageSave } from './message-save';
import { MessageDraft } from './MessageDraft';

interface ICopyMessageProps {
  episode: string;
  topic: TTopic;
  message: string;
}

export function CopyMessage({ episode, topic, message }: ICopyMessageProps) {
  const form = useForm({ defaultValues: { draft: message } });
  const { isReady } = form.formState;
  const draft = useWatch({ control: form.control, name: 'draft' });
  const story = findEpisode(episode);
  const save = useMutation(messageSave);

  return (
    <DeokPostcard
      title={story?.title ?? '오늘의 덕담'}
      art={episodePostcardImage(story)}
      message={draft}
      source={{ surface: 'episode', episode, topic }}
      onMessageExport={(text) => save.mutate({ episode, text })}
    >
      <MessageDraft field={form.register('draft')} initial={message} ready={isReady}>
        <Button
          variant="secondary"
          disabled={!isReady || !draft.trim()}
          loading={save.isPending}
          onClick={() => {
            track(event.MessageCreateClicked, { episode, topic, surface: 'episode' });
            save.mutate({ episode, text: draft.trim(), notice: true });
          }}
        >
          덕담 만들기
        </Button>
      </MessageDraft>
    </DeokPostcard>
  );
}
