import type { MutationKey, QueryClient } from '@tanstack/react-query';
import { z } from 'zod';

import { discardChatAttachment } from '@/features/chat';

/** 올리는 중에 대화를 떠나면 완료된 파일이 전송 대기 한도를 차지하므로 업로드가 끝나는 대로 지운다. */
export function discardUnfinishedUploads(
  client: QueryClient,
  mutationKey: MutationKey,
  conversationId: string,
) {
  const cache = client.getMutationCache();
  for (const upload of cache.findAll({ mutationKey, exact: true, status: 'pending' })) {
    const unsubscribe = cache.subscribe(() => {
      if (upload.state.status === 'pending') return;
      unsubscribe();
      const uploaded = z.object({ id: z.string() }).safeParse(upload.state.data);
      if (uploaded.success) void discardChatAttachment(conversationId, uploaded.data.id).catch(() => {});
    });
  }
}

/** 전송 수명은 화면보다 길 수 있으므로 진행 중인 mutation이 첨부 소유권을 먼저 확정한다. */
export function cleanupChatAttachment(
  client: QueryClient,
  mutationKey: MutationKey,
  conversationId: string,
  attachmentId: string,
) {
  const discard = () => {
    void discardChatAttachment(conversationId, attachmentId).catch(() => {});
  };
  const cache = client.getMutationCache();
  const pending = cache.findAll({ mutationKey, exact: true, status: 'pending' }).filter((mutation) => {
    const variables: unknown = mutation.state.variables;
    return (
      typeof variables === 'object' &&
      variables !== null &&
      'attachmentIds' in variables &&
      Array.isArray(variables.attachmentIds) &&
      variables.attachmentIds.includes(attachmentId)
    );
  });
  if (!pending.length) {
    discard();
    return;
  }
  const handleSettled = () => {
    if (pending.some((mutation) => mutation.state.status === 'pending')) return;
    unsubscribe();
    if (!pending.some((mutation) => mutation.state.status === 'success')) discard();
  };
  const unsubscribe = cache.subscribe(handleSettled);
  handleSettled();
}
