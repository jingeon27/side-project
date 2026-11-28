'use client';

import { useCallback } from 'react';

import type { TProduct } from '@/features/shop/products';
import type { TTopic } from '@/shared/topics';

import { track } from './browser';
import { event } from './events';

const pageEvents = {
  stories: event.StoriesOpened,
  journal: event.JournalOpened,
  cards: event.CardsOpened,
  reading: event.ReadingOpened,
  login: event.LoginOpened,
} as const;

type TView =
  | { episode: string; topic: TTopic; page?: never; product?: never }
  | { episode?: undefined; topic?: undefined; page: keyof typeof pageEvents; product?: never }
  | { episode?: undefined; topic?: undefined; page: 'checkout'; product: TProduct };

export function TrackView({ episode, topic, page, product }: TView) {
  const handleView = useCallback(
    (node: HTMLSpanElement | null) => {
      const view = episode ?? product ?? page;
      if (!node || node.dataset.seen === view) return;
      node.dataset.seen = view;
      if (episode && topic) {
        const source =
          new URLSearchParams(window.location.search).get('utm_source') === 'youtube' ? 'youtube' : 'direct';
        track(event.EpisodeOpened, { episode, topic, source });
        return;
      }
      if (page === 'checkout') {
        track(event.CheckoutOpened, { product });
        return;
      }
      if (page) track(pageEvents[page], {});
    },
    [episode, topic, page, product],
  );
  return <span hidden aria-hidden ref={handleView} />;
}
