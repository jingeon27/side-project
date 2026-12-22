import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, fireEvent, render, screen } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { postDetailOptions } from '@/features/post';
import { ApiError, type PostDetail } from '@/shared/api';

import { PostPage } from './PostPage';

const { loadPost } = vi.hoisted(() => ({ loadPost: vi.fn() }));
vi.mock('next/navigation', () => ({ useSearchParams: () => new URLSearchParams() }));
vi.mock('@/features/auth', () => ({ useSession: () => ({ session: { user: { id: 'viewer' } } }) }));
vi.mock('@/features/post', () => ({
  PostArticle: ({ post }: { post: { title: string } }) => <h1>{post.title}</h1>,
  postDetailOptions: (id: string) => ({ queryKey: ['post', id], queryFn: loadPost, retry: false }),
  useRecordPostView: () => undefined,
}));
vi.mock('@/features/user', () => ({ AuthorLink: () => null, UserBadges: () => null }));
vi.mock('@/shared/navigation', () => ({ BackLink: () => null }));
vi.mock('@/widgets/start-chat', () => ({ StartChatLink: () => null }));
vi.mock('@/widgets/support', () => ({ VerificationPrompt: () => null }));
vi.mock('../model/read/use-post-read.hook', () => ({ usePostRead: () => undefined }));
vi.mock('./actions/PostActions', () => ({ PostActions: () => null }));
vi.mock('./answers/PostAnswersSection', () => ({
  PostAnswersSection: () => <input aria-label="답변 초안" />,
}));
vi.mock('./comments/PostCommentsSection', () => ({ PostCommentsSection: () => null }));

const detail = {
  post: {
    id: 'post-1',
    title: '수비 타이밍이 궁금해요',
    board: 'FEEDBACK',
    category: { slug: 'clash-royale' },
    author: { id: 'writer', nickname: '작성자' },
  },
  answers: [],
  comments: [],
  answersCursor: null,
  commentsCursor: null,
} as unknown as PostDetail;

async function renderPost() {
  const client = new QueryClient();
  render(
    <QueryClientProvider client={client}>
      <PostPage id="post-1" locale="ko" />
    </QueryClientProvider>,
  );
  fireEvent.change(await screen.findByLabelText('답변 초안'), { target: { value: '쓰던 답변' } });
  return () =>
    act(async () => {
      await client.refetchQueries(postDetailOptions('post-1'));
      // 조회 결과는 다음 타이머에서 화면에 전달된다. 그 뒤에 확인해야 화면이 사라지는 회귀를 잡는다.
      await new Promise((resolve) => setTimeout(resolve));
    });
}

beforeEach(() => {
  loadPost.mockReset().mockResolvedValue(detail);
  vi.spyOn(console, 'error').mockImplementation(() => undefined);
});

describe('게시글 재조회 실패', () => {
  it('일시적인 오류면 게시글과 쓰던 답변을 남긴다', async () => {
    const refetch = await renderPost();
    loadPost.mockRejectedValue(new ApiError(0, 'NETWORK_ERROR', '연결 실패'));
    await refetch();
    expect(screen.getByRole('heading', { name: '수비 타이밍이 궁금해요' })).toBeTruthy();
    expect(screen.getByLabelText<HTMLInputElement>('답변 초안').value).toBe('쓰던 답변');
  });

  it('볼 수 없게 된 게시글은 숨긴다', async () => {
    const refetch = await renderPost();
    loadPost.mockRejectedValue(new ApiError(404, 'POST_NOT_FOUND', '게시글을 찾을 수 없습니다.'));
    await refetch();
    expect(await screen.findByRole('alert')).toBeTruthy();
    expect(screen.queryByRole('heading', { name: '수비 타이밍이 궁금해요' })).toBeNull();
  });

  it('처음부터 받지 못한 게시글은 일시적인 오류여도 오류를 알린다', async () => {
    loadPost.mockRejectedValue(new ApiError(503, 'UNAVAILABLE', '일시적인 오류'));
    render(
      <QueryClientProvider client={new QueryClient()}>
        <PostPage id="post-1" locale="ko" />
      </QueryClientProvider>,
    );
    expect(await screen.findByRole('alert')).toBeTruthy();
  });
});
