import type { FieldPolicy, Reference } from '@apollo/client/cache';

interface IOffsetPageStore {
  items: readonly Reference[];
  nextOffset: number | null;
}

/** 같은 항목은 처음 나온 자리에만 남긴다. id가 없어 참조로 저장하지 않은 항목은 모두 남긴다. */
function uniqueItems(items: readonly Reference[]) {
  const refs = new Set<string>();
  return items.filter((item) => {
    if (!item.__ref) return true;
    if (refs.has(item.__ref)) return false;
    refs.add(item.__ref);
    return true;
  });
}

/**
 * 첫 페이지를 다시 받는 동안 목록이 밀리거나 당겨졌으면, 새 첫 페이지의 마지막 항목 뒤부터 이어 붙인다.
 * 그 항목이 기존 목록에 없으면 사이에 빠진 항목을 알 수 없으므로 새 첫 페이지부터 다시 읽게 한다.
 */
function mergeFirstPage(existing: IOffsetPageStore, incoming: IOffsetPageStore) {
  const last = incoming.items.at(-1);
  if (!last?.__ref || incoming.nextOffset === null) return incoming;
  const lastIndex = existing.items.findIndex((item) => item.__ref === last.__ref);
  if (lastIndex === -1) return incoming;
  const items = uniqueItems([...incoming.items, ...existing.items.slice(lastIndex + 1)]);
  if (items.length === incoming.items.length) return incoming;
  return { ...incoming, items, nextOffset: existing.nextOffset === null ? null : items.length };
}

export function offsetPagePagination(keyArgs: string[]): FieldPolicy<IOffsetPageStore> {
  return {
    keyArgs,
    // 읽는 사이 앞에 새 항목이 생기면 다음 페이지가 이미 받은 항목으로 시작한다.
    // offset 자리는 그대로 두고 보여 줄 때만 겹친 항목을 뺀다.
    read(existing) {
      if (!existing) return existing;
      const items = uniqueItems(existing.items);
      return items.length === existing.items.length ? existing : { ...existing, items };
    },
    merge(existing, incoming, { args }) {
      const offset = typeof args?.offset === 'number' ? args.offset : 0;
      if (existing && offset === 0) return mergeFirstPage(existing, incoming);
      const end = offset + incoming.items.length;
      const items = existing?.items.slice(0, incoming.nextOffset === null ? end : undefined) ?? [];
      incoming.items.forEach((item, index) => {
        items[offset + index] = item;
      });
      // 이미 뒤 페이지가 캐시에 있으면 그 페이지가 받은 다음 offset을 사용한다.
      const nextOffset = existing && end < items.length ? existing.nextOffset : incoming.nextOffset;
      return { ...incoming, items, nextOffset };
    },
  };
}
