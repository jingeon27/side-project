import Image from 'next/image';
import { notFound } from 'next/navigation';

import { ArrowUpRight } from 'lucide-react';

import { ShortsPlayer } from '@/features/shorts/ShortsPlayer';
import { shortsPlaylist } from '@/features/shorts/source';
import { TrackView } from '@/shared/analytics/TrackView';
import { episodePath, episodes } from '@/shared/episodes';
import { publicMetadata } from '@/shared/site';
import { topics } from '@/shared/topics';
import { SiteFooter } from '@/shared/ui/SiteFooter';

import '../stories.css';

export const metadata = publicMetadata(
  '/stories',
  '이야기 속 오늘의 덕',
  '취업과 입시를 기다리는 사람들의 창작 쇼츠를 보고, 이야기 속 한마디를 나만의 덕담 엽서로 만들어 보세요.',
);

const channelShortsPlaylist = 'PLdR732KbVakE';

export const revalidate = 3600;
export function generateStaticParams() {
  return [];
}

export default async function StoriesPage({ params }: PageProps<'/stories/[collection]'>) {
  if ((await params).collection !== 'shorts') notFound();
  const playlist = shortsPlaylist(process.env.DEOKDAM_SHORTS_PLAYLIST_ID ?? channelShortsPlaylist);
  const heading = (
    <div className="stories-heading">
      <p className="label">덕담집 사주극장</p>
      <h1>이야기 속 오늘의 덕</h1>
      <p>취업과 입시를 기다리는 사람들의 창작 상황극</p>
    </div>
  );

  return (
    <>
      <TrackView page="stories" />
      <main id="main-content" className="site-width stories-page">
        <header className="stories-masthead">
          {playlist ? (
            <ShortsPlayer source={playlist} title="쇼츠 모아보기">
              {heading}
            </ShortsPlayer>
          ) : (
            heading
          )}
        </header>
        <ul className="stories-gallery" aria-label="공개 이야기">
          {/* Keep a separate document head when opening a published episode. */}
          {episodes.map((episode, index) => (
            <li key={episode.slug}>
              <a className="stories-card" href={episodePath(episode.slug)} aria-label={episode.title}>
                {episode.image && (
                  <div className="stories-art">
                    <Image
                      src={episode.image}
                      alt=""
                      fill
                      sizes={
                        index === 0
                          ? '(max-width: 640px) calc(100vw - 42px), (max-width: 1240px) 46vw, 565px'
                          : '(max-width: 640px) 100px, (max-width: 1240px) 46vw, 565px'
                      }
                    />
                  </div>
                )}
                <div className="stories-caption">
                  <span className="story-topic" data-topic={episode.topic}>
                    {topics[episode.topic].label}
                  </span>
                  <h2>{episode.title}</h2>
                  <p>{episode.action}</p>
                  <ArrowUpRight aria-hidden size={19} />
                </div>
              </a>
            </li>
          ))}
        </ul>
      </main>
      <SiteFooter />
    </>
  );
}
