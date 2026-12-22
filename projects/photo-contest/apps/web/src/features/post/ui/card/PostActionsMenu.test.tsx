import { ApolloClient, ApolloLink, InMemoryCache } from '@apollo/client';
import { ApolloProvider } from '@apollo/client/react';
import { act, render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { overlay, OverlayProvider } from 'overlay-kit';
import { of } from 'rxjs';
import { afterEach, expect, it, vi } from 'vitest';

import {
  GalleryPostCardFragmentDoc,
  GalleryPostsDocument,
  GroupContestResultsDocument,
  PostKind,
  PostSort,
  type GalleryPostCardFragment,
} from '@/shared/api/generated';
import { toast } from '@/shared/model/toast';

import { postTypePolicies } from '../../model/post.type-policies';
import { PostActionsMenu } from './PostActionsMenu';

const post = {
  __typename: 'GalleryPost',
  id: 'post-1',
  groupId: 'group-1',
  groupName: '그룹',
  title: '숨길 순간',
  body: '',
  category: null,
  contestId: 'contest-1',
  contest: null,
  kind: PostKind.Link,
  mediaUrl: null,
  mediaWidth: null,
  mediaHeight: null,
  linkUrl: 'https://example.com',
  createdAt: '2026-12-01T00:00:00.000Z',
  likeCount: 0,
  commentCount: 0,
  likedByMe: false,
  canDelete: true,
  canModerate: true,
  canInteract: true,
  author: { __typename: 'User', id: 'author', nickname: '작성자', avatar: null },
} satisfies GalleryPostCardFragment;

afterEach(() => {
  act(() => overlay.unmountAll());
  vi.restoreAllMocks();
});

it('게시물을 숨기면 다른 화면에 받아 둔 목록을 비우고 대회 결과를 새로 받아야 한다', async () => {
  const success = vi.spyOn(toast, 'success');
  const user = userEvent.setup();
  const operations: string[] = [];
  const cache = new InMemoryCache({ typePolicies: postTypePolicies });
  cache.writeFragment({
    fragment: GalleryPostCardFragmentDoc,
    fragmentName: 'GalleryPostCard',
    id: 'GalleryPost:post-1',
    data: post,
  });
  const otherList = {
    query: GalleryPostsDocument,
    variables: { groupId: 'group-1', categoryId: 'category-1', sort: PostSort.Newest, offset: 0, limit: 24 },
  };
  cache.writeQuery({
    ...otherList,
    data: { galleryPostsPage: { __typename: 'GalleryPostPage', items: [post], nextOffset: null } },
  });
  const client = new ApolloClient({
    cache,
    link: new ApolloLink((operation) => {
      operations.push(operation.operationName ?? '');
      return of({
        data:
          operation.operationName === 'SetPostHidden' ? { setPostHidden: true } : { groupContestResults: [] },
      });
    }),
  });
  const results = client
    .watchQuery({ query: GroupContestResultsDocument, variables: { contestId: 'contest-1' } })
    .subscribe({});
  render(
    <ApolloProvider client={client}>
      <OverlayProvider>
        <PostActionsMenu postId="post-1" />
      </OverlayProvider>
    </ApolloProvider>,
  );
  await user.click(screen.getByRole('button', { name: '숨길 순간 더보기' }));
  await user.click(await screen.findByRole('menuitem', { name: '숨기기' }));
  await user.click(await screen.findByRole('button', { name: '숨기기' }));
  await waitFor(() => expect(success).toHaveBeenCalledWith('게시물을 숨겼어요'));
  expect(cache.readQuery(otherList)).toBeNull();
  expect(operations.filter((name) => name === 'GroupContestResults')).toHaveLength(2);
  results.unsubscribe();
  client.stop();
});
