'use client';

import { skipToken, useBackgroundQuery, useMutation, type QueryRef } from '@apollo/client/react';

import { Disclosure, DisclosureTrigger } from '@side/design-system';

import { POST_VISIBILITY_QUERIES, resetGalleryPosts } from '@/features/post';
import {
  HiddenGalleryPostsDocument,
  SetPostHiddenDocument,
  type HiddenGalleryPostsQuery,
} from '@/shared/api/generated';
import { useInfiniteQuery } from '@/shared/api/infinite-query.hook';
import { useObservableQueryRef } from '@/shared/api/observable-query-ref.hook';
import { useIsSSR } from '@/shared/model/is-ssr.hook';
import { toast } from '@/shared/model/toast';
import { AsyncBoundary } from '@/shared/ui/@core/async-boundary';
import { Button } from '@/shared/ui/@core/button';
import { Skeleton } from '@/shared/ui/@core/skeleton';

function HiddenPostRow({ id, title }: { id: string; title: string }) {
  const [restore, { loading }] = useMutation(SetPostHiddenDocument, {
    update: resetGalleryPosts,
    refetchQueries: [...POST_VISIBILITY_QUERIES, HiddenGalleryPostsDocument],
    awaitRefetchQueries: true,
  });
  return (
    <div className="flex items-center justify-between gap-3">
      <span className="min-w-0 truncate text-body text-ink">{title}</span>
      <Button
        size="sm"
        variant="secondary"
        aria-label={`${title} 다시 공개`}
        loading={loading}
        onClick={async () => {
          try {
            await restore({ variables: { postId: id, hidden: false } });
            toast.success('게시물을 다시 공개했어요');
          } catch {
            /* ErrorLink가 알린다. */
          }
        }}
      >
        다시 공개
      </Button>
    </div>
  );
}

function HiddenPosts({ queryRef }: { queryRef: QueryRef<HiddenGalleryPostsQuery> }) {
  const observableQuery = useObservableQueryRef(queryRef);
  const pagination = useInfiniteQuery(observableQuery, (data) => data.hiddenGalleryPostsPage.nextOffset);
  const posts = pagination.data.hiddenGalleryPostsPage.items;
  return (
    <div className="flex flex-col gap-3">
      {!posts.length ? <p className="text-caption text-muted">숨긴 게시물이 없어요.</p> : null}
      {posts.map((post) => (
        <HiddenPostRow key={post.id} id={post.id} title={post.title} />
      ))}
      {pagination.hasNextPage ? (
        <Button
          onClick={pagination.fetchNextPage}
          loading={pagination.isFetchingNextPage}
          variant="secondary"
        >
          더 보기
        </Button>
      ) : null}
    </div>
  );
}
export function HiddenPostManager({ groupId }: { groupId: string }) {
  const [queryRef, { refetch }] = useBackgroundQuery(
    HiddenGalleryPostsDocument,
    useIsSSR()
      ? skipToken
      : { variables: { groupId, offset: 0, limit: 24 }, refetchWritePolicy: 'overwrite' },
  );
  const fallback = <Skeleton className="h-24 w-full" />;
  return (
    <Disclosure variant="card">
      <DisclosureTrigger>숨긴 게시물 관리</DisclosureTrigger>
      <div className="mt-4">
        <AsyncBoundary onRetry={refetch} fallback={fallback}>
          {queryRef ? <HiddenPosts queryRef={queryRef} /> : fallback}
        </AsyncBoundary>
      </div>
    </Disclosure>
  );
}
