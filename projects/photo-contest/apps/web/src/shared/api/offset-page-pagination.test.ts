import { gql, InMemoryCache } from '@apollo/client';
import { describe, expect, it } from 'vitest';

import { offsetPagePagination } from './offset-page-pagination';

const LIMIT = 3;
const FEED = gql`
  query Feed($offset: Int!, $limit: Int!) {
    feedPage(offset: $offset, limit: $limit) {
      nextOffset
      items {
        id
      }
    }
  }
`;

interface IFeedData {
  feedPage: { items: { id: string }[]; nextOffset: number | null };
}

function setup() {
  const cache = new InMemoryCache({
    typePolicies: { Query: { fields: { feedPage: offsetPagePagination([]) } } },
  });
  /** 서버의 현재 목록에서 한 페이지를 받아 캐시에 쓴다. */
  const receive = (feed: string[], offset: number) =>
    cache.writeQuery({
      query: FEED,
      variables: { offset, limit: LIMIT },
      data: {
        feedPage: {
          __typename: 'FeedPage',
          items: feed.slice(offset, offset + LIMIT).map((id) => ({ __typename: 'Post', id })),
          nextOffset: feed.length > offset + LIMIT ? offset + LIMIT : null,
        },
      },
    });
  const read = () => {
    const page = cache.readQuery<IFeedData>({
      query: FEED,
      variables: { offset: 0, limit: LIMIT },
    })?.feedPage;
    return { ids: page?.items.map(({ id }) => id).join(' '), nextOffset: page?.nextOffset };
  };
  return { receive, read };
}

const feed = ['p9', 'p8', 'p7', 'p6', 'p5', 'p4', 'p3', 'p2'];

describe('읽는 사이 바뀐 목록', () => {
  it('앞에 새 글이 생겨도 다음 페이지에 이미 본 글을 다시 보여 주지 않는다', () => {
    const { receive, read } = setup();
    receive(feed, 0);
    receive(['new', ...feed], 3);
    expect(read()).toEqual({ ids: 'p9 p8 p7 p6 p5', nextOffset: 6 });
    receive(['new', ...feed], 6);
    expect(read()).toEqual({ ids: 'p9 p8 p7 p6 p5 p4 p3 p2', nextOffset: null });
  });

  it('첫 페이지에 새 글이 들어오면 밀려난 글을 잃지 않고 이어 붙인다', () => {
    const { receive, read } = setup();
    receive(feed, 0);
    receive(feed, 3);
    receive(['n1', 'n2', ...feed], 0);
    expect(read()).toEqual({ ids: 'n1 n2 p9 p8 p7 p6 p5 p4', nextOffset: 8 });
    receive(['n1', 'n2', ...feed], 8);
    expect(read()).toEqual({ ids: 'n1 n2 p9 p8 p7 p6 p5 p4 p3 p2', nextOffset: null });
  });

  it('첫 페이지에서 빠진 글은 지우고 당겨진 만큼 다음 위치를 맞춘다', () => {
    const { receive, read } = setup();
    receive(feed, 0);
    receive(feed, 3);
    receive(feed.slice(1), 0);
    expect(read()).toEqual({ ids: 'p8 p7 p6 p5 p4', nextOffset: 5 });
    receive(feed.slice(1), 5);
    expect(read()).toEqual({ ids: 'p8 p7 p6 p5 p4 p3 p2', nextOffset: null });
  });

  it('건너뛴 글이 있는 목록은 첫 페이지를 다시 받을 때 처음부터 이어 읽는다', () => {
    const { receive, read } = setup();
    receive(feed, 0);
    // 첫 페이지의 글이 지워진 뒤 받은 다음 페이지에는 당겨진 p6이 없다.
    receive(feed.slice(1), 3);
    receive(feed.slice(1), 0);
    expect(read()).toEqual({ ids: 'p8 p7 p6', nextOffset: 3 });
  });

  it('새 글이 한 페이지보다 많으면 사이의 글을 건너뛰지 않도록 첫 페이지부터 읽는다', () => {
    const { receive, read } = setup();
    receive(feed, 0);
    receive(feed, 3);
    receive(['n1', 'n2', 'n3', 'n4', ...feed], 0);
    expect(read()).toEqual({ ids: 'n1 n2 n3', nextOffset: 3 });
  });
});
