import { ApolloClient, ApolloLink, InMemoryCache } from '@apollo/client';
import { ApolloProvider } from '@apollo/client/react';
import { act, render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { of, Subject } from 'rxjs';
import { afterEach, expect, it, vi } from 'vitest';

import { postTypePolicies } from '@/features/post';
import { GroupContestResultsDocument } from '@/shared/api/generated';
import { toast } from '@/shared/model/toast';

import { HiddenPostManager } from './HiddenPostManager';

afterEach(() => vi.restoreAllMocks());

it('누른 게시물만 다시 공개하고 대회 결과까지 새로 받아야 한다', async () => {
  const success = vi.spyOn(toast, 'success');
  const user = userEvent.setup();
  const operations: string[] = [];
  const restored = new Subject<ApolloLink.Result>();
  const hidden = ['가려진 순간', '남겨 둘 순간'].map((title, index) => ({
    __typename: 'GalleryPost',
    id: `post-${index}`,
    title,
    createdAt: '2026-12-01T00:00:00.000Z',
  }));
  const client = new ApolloClient({
    cache: new InMemoryCache({ typePolicies: postTypePolicies }),
    link: new ApolloLink((operation) => {
      const name = operation.operationName ?? '';
      operations.push(name);
      if (name === 'SetPostHidden') return restored;
      if (name === 'GroupContestResults') return of({ data: { groupContestResults: [] } });
      const items = operations.includes('SetPostHidden') ? hidden.slice(1) : hidden;
      return of({
        data: { hiddenGalleryPostsPage: { __typename: 'HiddenGalleryPostPage', items, nextOffset: null } },
      });
    }),
  });
  // 결과 영역이 함께 떠 있는 상태를 만든다.
  const results = client
    .watchQuery({ query: GroupContestResultsDocument, variables: { contestId: 'contest-1' } })
    .subscribe({});
  await act(async () => {
    render(
      <ApolloProvider client={client}>
        <HiddenPostManager groupId="group-1" />
      </ApolloProvider>,
    );
  });
  await user.click(await screen.findByText('숨긴 게시물 관리'));
  const target = await screen.findByRole('button', { name: '가려진 순간 다시 공개' });
  const other = screen.getByRole('button', { name: '남겨 둘 순간 다시 공개' });
  await user.click(target);
  await waitFor(() => expect(target).toHaveAttribute('aria-busy', 'true'));
  expect(other).not.toHaveAttribute('aria-busy', 'true');
  await act(async () => {
    restored.next({ data: { setPostHidden: true } });
    restored.complete();
  });
  await waitFor(() => expect(target).not.toBeInTheDocument());
  expect(screen.getByRole('button', { name: '남겨 둘 순간 다시 공개' })).toBeVisible();
  expect(operations.filter((name) => name === 'GroupContestResults')).toHaveLength(2);
  expect(success).toHaveBeenCalledWith('게시물을 다시 공개했어요');
  results.unsubscribe();
  client.stop();
});
