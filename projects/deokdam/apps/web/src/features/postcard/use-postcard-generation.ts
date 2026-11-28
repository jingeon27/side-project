'use client';

import { useEffect, useRef } from 'react';

import { useMutation } from '@tanstack/react-query';
import type { UseFormReturn } from 'react-hook-form';

import { toast } from '@side/design-system/ui/sonner';

import { track } from '@/shared/analytics/browser';
import { event } from '@/shared/analytics/events';

import type { ICardForm } from './card-form';
import { postcardDraftSchema, postcardPromptSchema, type TPostcardPrompt } from './contracts';

class DraftRequestError extends Error {
  constructor(readonly reason: 'busy' | 'unavailable') {
    super(reason);
  }
}

async function draftMessage(prompt: TPostcardPrompt, signal: AbortSignal) {
  const response = await fetch('/api/postcard-drafts', {
    method: 'POST',
    headers: { 'content-type': 'application/json' },
    body: JSON.stringify(prompt),
    signal: AbortSignal.any([signal, AbortSignal.timeout(65_000)]),
  });
  const data = await response.json();
  if (!response.ok) throw new DraftRequestError(data?.error === 'busy' ? 'busy' : 'unavailable');
  return postcardDraftSchema.parse(data).message;
}

export function usePostcardGeneration(form: UseFormReturn<ICardForm>) {
  const { subscribe } = form;
  const active = useRef<AbortController | null>(null);
  const revision = useRef(0);
  const request = useMutation({
    gcTime: 0,
    mutationFn: ({
      prompt,
      controller,
    }: {
      prompt: TPostcardPrompt;
      controller: AbortController;
      startedAtRevision: number;
    }) => draftMessage(prompt, controller.signal),
    onSuccess: (message, { controller, startedAtRevision }) => {
      if (controller.signal.aborted) return;
      const applied = startedAtRevision === revision.current;
      track(event.CustomPostcardGenerated, { applied });
      if (!applied) {
        toast.info('작성하던 문장을 유지했어요. 새 문구를 원하면 다시 만들어 주세요.');
        return;
      }
      form.setValue('drafts.custom', message, { shouldDirty: true });
      form.setFocus('drafts.custom');
      toast.success('맞춤 문구를 만들었어요. 내 말투로 고쳐보세요.');
    },
    onError: (error, { controller }) => {
      if (controller.signal.aborted) {
        track(event.CustomPostcardGenerationFailed, { reason: 'cancelled' });
        return;
      }
      track(event.CustomPostcardGenerationFailed, {
        reason: error instanceof DraftRequestError ? error.reason : 'unavailable',
      });
    },
    onSettled: () => {
      active.current = null;
    },
  });

  useEffect(() => {
    const unsubscribe = subscribe({
      name: ['template', 'recipient', 'situation', 'drafts.custom'],
      formState: { values: true },
      exact: true,
      callback: () => {
        revision.current += 1;
      },
    });
    return () => {
      unsubscribe();
      active.current?.abort();
    };
  }, [subscribe]);

  const handleBegin = () => {
    if (active.current) return;
    form.clearErrors(['recipient', 'situation']);
    const prompt = postcardPromptSchema.safeParse({
      recipient: form.getValues('recipient'),
      situation: form.getValues('situation'),
    });
    if (!prompt.success) {
      for (const issue of prompt.error.issues) {
        const field = issue.path[0];
        if (field === 'recipient' || field === 'situation') {
          form.setError(field, { message: issue.message }, { shouldFocus: true });
          break;
        }
      }
      return;
    }
    if (form.getValues('template') !== 'custom') form.setValue('template', 'custom');
    const controller = new AbortController();
    active.current = controller;
    track(event.CustomPostcardGenerationRequested, {});
    request.mutate({ prompt: prompt.data, startedAtRevision: revision.current, controller });
  };

  const failure = request.isError && !request.variables?.controller.signal.aborted;
  const busy = request.error instanceof DraftRequestError && request.error.reason === 'busy';
  const failureMessage = busy
    ? '지금 다른 문구나 풀이를 만들고 있어요. 잠시 뒤 다시 시도해 주세요.'
    : '문구를 만들지 못했어요. 다시 시도하거나 아래에서 직접 적어보세요.';
  return {
    handleBegin,
    handleCancel: () => active.current?.abort(),
    pending: request.isPending,
    error: failure ? failureMessage : undefined,
  };
}
