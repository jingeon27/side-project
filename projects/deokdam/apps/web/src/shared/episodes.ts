import episodesData from './episodes.json' with { type: 'json' };
import { siteOrigin } from './site.ts';
import type { TTopic } from './topics';

interface IEpisode {
  slug: string;
  title: string;
  topic: TTopic;
  hook: string;
  description: string;
  action: string;
  message: string;
  alternative: string;
  image?: string;
  postcardImage?: string;
  youtubeVideoId?: string;
}

export const episodes = episodesData as readonly IEpisode[];

export function findEpisode(slug: string) {
  return episodes.find((episode) => episode.slug === slug);
}

export function episodePostcardImage(episode: IEpisode | undefined) {
  return episode?.postcardImage ?? episode?.image;
}

export function episodePath(slug: string) {
  return '/cards/' + slug;
}

export function episodeShareUrl(slug: string) {
  return new URL(episodePath(slug), siteOrigin).href;
}
