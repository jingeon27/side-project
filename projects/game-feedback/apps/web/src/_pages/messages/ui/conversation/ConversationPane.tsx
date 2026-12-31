'use client';

import Link from 'next/link';

import { useSuspenseInfiniteQuery } from '@tanstack/react-query';
import { ArrowDown, ArrowLeft } from 'lucide-react';

import { appRoutes } from '@game-feedback/bridge';
import { cn, iconButtonVariants } from '@side/design-system';

import { chatMessageOptions } from '@/features/chat';
import { UserBadges } from '@/features/user';
import { isTransientError } from '@/shared/api';
import { useI18n } from '@/shared/i18n';
import { BackLink } from '@/shared/navigation';
import { Avatar, useNotify } from '@/shared/ui';
import { useChatConnection } from '@/widgets/chat-realtime';

import { useChatScroll } from '../../model/history/use-chat-scroll';
import { useVisibleRead } from '../../model/history/use-visible-read';
import { ChatComposer } from '../composer/ChatComposer';
import { ChatHistory } from '../history/ChatHistory';
import { ConversationActions } from './ConversationActions';

interface IConversationPaneProps {
  conversationId: string;
  userId: string;
  locale: string;
}

export function ConversationPane({ conversationId, userId, locale }: IConversationPaneProps) {
  const { t } = useI18n();
  const connection = useChatConnection();
  const notify = useNotify();
  const query = useSuspenseInfiniteQuery({
    ...chatMessageOptions(userId, conversationId),
    refetchInterval: ({ state }) => (connection === 'live' && !state.error ? false : 10_000),
  });
  const conversation = query.data.pages[0]?.conversation;
  const newestFirst = query.data.pages.flatMap((page) => page.items) ?? [];
  const messages = [...new Map(newestFirst.map((message) => [message.id, message])).values()].reverse();
  // 연결이 잠시 끊겨도 받은 대화와 작성 중인 메시지를 남긴다. 권한이 바뀐 오류는 아래에서 화면을 닫는다.
  const failed = Boolean(query.error) && !isTransientError(query.error);
  const unavailable = failed || !conversation;
  const scroll = useChatScroll({
    messageStamp: messages.map((message) => message.id).join(','),
    newestId: newestFirst[0]?.id ?? '',
    pending: query.isPending,
    unavailable,
    fetchingOlder: query.isFetchingNextPage,
  });
  const read = useVisibleRead({
    userId,
    conversationId,
    visibleBoundary: scroll.visibleBoundary,
    unavailable,
  });

  const handleLoadOlder = async () => {
    scroll.handleCaptureHistory();
    const older = await query.fetchNextPage();
    if (older.isFetchNextPageError) notify(t('이전 메시지를 불러오지 못했어요. 다시 시도해주세요.'));
  };

  if (failed && !query.isFetching) throw query.error;
  if (!conversation) throw new Error('Conversation is unavailable.');
  return (
    <section
      className="conversation-pane"
      aria-label={t('{name}님과의 대화', { name: conversation.peer.nickname })}
    >
      <header className="conversation-heading">
        <BackLink
          href={appRoutes.messages(locale)}
          parentOnly
          scroll={false}
          className={cn(iconButtonVariants(), 'min-[761px]:hidden')}
          aria-label={t('대화 목록으로 돌아가기')}
        >
          <ArrowLeft className="size-5" aria-hidden />
        </BackLink>
        <Link
          className="conversation-peer-profile"
          href={appRoutes.profile(locale, conversation.peer.id)}
          aria-label={t('{name} 프로필 보기', { name: conversation.peer.nickname })}
        >
          <Avatar src={conversation.peer.avatarUrl} name={conversation.peer.nickname} size="small" />
          <div className="conversation-peer-info">
            <h2>{conversation.peer.nickname}</h2>
            {(conversation.peer.isVerified ||
              conversation.peer.supercellTag ||
              conversation.supportTopic) && (
              <div className="conversation-peer-meta">
                <UserBadges author={conversation.peer} compact />
                {conversation.supportTopic && (
                  <span>
                    {t(conversation.supportTopic === 'VERIFICATION' ? '프로필 인증 문의' : '관리자 문의')}
                  </span>
                )}
              </div>
            )}
          </div>
        </Link>
        <ConversationActions
          userId={userId}
          conversationId={conversationId}
          locale={locale}
          peer={conversation.peer}
          throughMessageId={conversation.lastMessage?.id}
        />
      </header>
      <ChatHistory
        conversation={conversation}
        messages={messages}
        userId={userId}
        scroller={scroll.scroller}
        hasOlder={query.hasNextPage}
        fetchingOlder={query.isFetchingNextPage}
        onScroll={scroll.handleScroll}
        onLoadOlder={handleLoadOlder}
      />
      <div className="chat-compose-dock">
        {scroll.unseen && (
          <button className="chat-new-messages" onClick={scroll.handleScrollLatest}>
            {t('새 메시지가 도착했어요')}
            <ArrowDown size={14} />
          </button>
        )}
        <ChatComposer
          userId={userId}
          conversationId={conversationId}
          unavailable={unavailable}
          readFailed={read.mutation.isError}
          onRetryRead={read.handleRetryRead}
          onSent={scroll.handleSent}
          onUnavailable={() => query.refetch()}
        />
      </div>
    </section>
  );
}
