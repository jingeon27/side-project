import type { ApolloCache, ObservableQuery } from '@apollo/client';

import {
  GalleryPostsDocument,
  GroupContestDocument,
  GroupContestResultsDocument,
  GroupContestsDocument,
  MyGalleryPostsDocument,
  PostSort,
  PublicGalleryPostsDocument,
} from '@/shared/api/generated';

export const POST_FEED_QUERIES = [GalleryPostsDocument, PublicGalleryPostsDocument, MyGalleryPostsDocument];

/** 글이 목록에서 빠지거나 돌아오면 대회 참여작 수와 결과도 함께 바뀐다. */
export const POST_VISIBILITY_QUERIES = [
  ...POST_FEED_QUERIES,
  GroupContestDocument,
  GroupContestsDocument,
  GroupContestResultsDocument,
];

export function resetGalleryPosts(cache: ApolloCache) {
  cache.evict({ id: 'ROOT_QUERY', fieldName: 'galleryPostsPage' });
  cache.evict({ id: 'ROOT_QUERY', fieldName: 'publicGalleryPostsPage' });
  cache.evict({ id: 'ROOT_QUERY', fieldName: 'myGalleryPostsPage' });
  cache.gc();
}

/** 인기 목록은 서버 순위를 다시 받고, 더 읽은 최신 목록은 유지한다. */
export function refreshMonthlyPopular(query: ObservableQuery) {
  if (query.variables.sort !== PostSort.MonthlyPopular) return false;
  return query.refetch();
}
