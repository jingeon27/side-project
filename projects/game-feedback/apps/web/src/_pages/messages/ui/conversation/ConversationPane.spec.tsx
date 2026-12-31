import { Suspense } from 'react';

import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { chatMessageOptions } from '@/features/chat';
import { ApiError, type ChatMessage, type Conversation } from '@/shared/api';
import { ServiceErrorBoundary } from '@/shared/ui';

import { ConversationPane } from './ConversationPane';

const { fetchMessages, notify } = vi.hoisted(() => ({ fetchMessages: vi.fn(), notify: vi.fn() }));
vi.mock('@/features/chat/api/chat.api', async (importOriginal) => ({
  ...(await importOriginal<object>()),
  fetchChatMessages: fetchMessages,
  markConversationRead: async () => ({ ok: true }),
}));
vi.mock('@/widgets/chat-realtime', () => ({ useChatConnection: () => 'live' }));
vi.mock('./ConversationActions', () => ({ ConversationActions: () => null }));
vi.mock('@/shared/navigation', async (importOriginal) => ({
  ...(await importOriginal<object>()),
  BackLink: () => null,
}));
vi.mock('@/shared/ui', async (importOriginal) => ({
  ...(await importOriginal<typeof import('@/shared/ui')>()),
  useNotify: () => notify,
}));

const peer = {
  id: 'peer',
  nickname: '상대',
  isVerified: false,
  supercellTag: null,
  isTestAccount: false,
};
const message = {
  id: 'message-1',
  conversationId: 'room',
  clientMessageId: 'client-1',
  body: '받은 메시지',
  sender: peer,
  createdAt: '2026-12-01T00:00:00.000Z',
  attachments: [],
} satisfies ChatMessage;
const conversation = {
  id: 'room',
  peer,
  lastMessage: message,
  unreadCount: 0,
  updatedAt: message.createdAt,
  peerLastReadAt: null,
} satisfies Conversation;

async function renderPane() {
  const client = new QueryClient({ defaultOptions: { queries: { retryDelay: 0 } } });
  render(
    <QueryClientProvider client={client}>
      <ServiceErrorBoundary title="대화창">
        <Suspense fallback={null}>
          <ConversationPane conversationId="room" userId="viewer" locale="ko" />
        </Suspense>
      </ServiceErrorBoundary>
    </QueryClientProvider>,
  );
  const draft = await screen.findByRole<HTMLTextAreaElement>('textbox', { name: '메시지 내용' });
  fireEvent.change(draft, { target: { value: '아직 보내지 않은 메시지' } });
  const refetch = () =>
    act(async () => {
      await client.refetchQueries(chatMessageOptions('viewer', 'room'));
      // 조회 결과는 다음 타이머에서 화면에 전달된다. 그 뒤에 확인해야 화면이 사라지는 회귀를 잡는다.
      await new Promise((resolve) => setTimeout(resolve));
    });
  return { client, refetch };
}

beforeEach(() => {
  notify.mockReset();
  fetchMessages.mockReset().mockResolvedValue({ conversation, items: [message], nextCursor: 'older' });
  vi.spyOn(console, 'error').mockImplementation(() => undefined);
  vi.stubGlobal('matchMedia', () => ({
    matches: false,
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
  }));
  vi.stubGlobal(
    'IntersectionObserver',
    vi.fn(function () {
      return { observe: vi.fn(), disconnect: vi.fn() };
    }),
  );
  vi.stubGlobal(
    'ResizeObserver',
    vi.fn(function () {
      return { observe: vi.fn(), disconnect: vi.fn() };
    }),
  );
});

describe('대화 재조회 실패', () => {
  it('일시적인 오류면 받은 메시지와 보내지 않은 초안을 남기고 계속 보낼 수 있어야 한다', async () => {
    const { refetch } = await renderPane();
    fetchMessages.mockRejectedValue(new ApiError(503, 'UNAVAILABLE', '일시적인 오류'));
    await refetch();
    expect(screen.getByText('받은 메시지')).toBeTruthy();
    expect(screen.getByRole<HTMLTextAreaElement>('textbox', { name: '메시지 내용' }).value).toBe(
      '아직 보내지 않은 메시지',
    );
    expect(screen.getByRole<HTMLButtonElement>('button', { name: '보내기' }).disabled).toBe(false);
  });

  it('이전 메시지를 받지 못하면 대화를 남긴 채 알려야 한다', async () => {
    await renderPane();
    fetchMessages.mockRejectedValue(new ApiError(429, 'RATE_LIMITED', '잠시 후 재시도'));
    fireEvent.click(screen.getByRole('button', { name: '이전 메시지 불러오기' }));
    await waitFor(() =>
      expect(notify).toHaveBeenCalledWith('이전 메시지를 불러오지 못했어요. 다시 시도해주세요.'),
    );
    expect(screen.getByText('받은 메시지')).toBeTruthy();
  });

  it('접근 권한이 사라지면 대화를 숨겨야 한다', async () => {
    const { refetch } = await renderPane();
    fetchMessages.mockRejectedValue(new ApiError(404, 'CONVERSATION_NOT_FOUND', '대화를 찾을 수 없습니다.'));
    await refetch();
    expect(await screen.findByRole('alert')).toBeTruthy();
    expect(screen.queryByText('받은 메시지')).toBeNull();
  });
});
