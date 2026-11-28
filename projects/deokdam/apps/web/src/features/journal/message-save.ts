'use client';

import { mutationOptions } from '@tanstack/react-query';

import { toast } from '@side/design-system/ui/sonner';

import { track } from '@/shared/analytics/browser';
import { event } from '@/shared/analytics/events';

import { saveActivity } from './device-history';

export const messageSave = mutationOptions({
  mutationFn: ({ episode, text }: { episode: string; text: string; notice?: boolean }) =>
    saveActivity({ kind: 'message', episode, text }),
  onSuccess: (result, { notice }) => {
    if (result.created) track(event.HistorySaved, { kind: 'message', location: result.location });
    if (notice) {
      toast.success(
        result.location === 'account'
          ? '내 기록장에 덕담을 담았어요.'
          : '덕담을 만들었어요. 로그인하면 기록장에서 다시 볼 수 있어요.',
      );
    }
  },
  onError: () => toast.error('덕담을 기록에 담지 못했어요. 덕담 만들기를 다시 눌러주세요.'),
});
