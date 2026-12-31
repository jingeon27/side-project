import Image from 'next/image';

import { getArticleThumbnail } from '@/shared/article/lib/article-thumbnails';
import type { Article } from '@/shared/article/model/types';

/** `leading` marks the first card of a list, whose image is the largest element on the first screen. */
export function ArticleThumbnail({
  article,
  leading = false,
}: {
  article: Pick<Article, 'coverImage'>;
  leading?: boolean;
}) {
  const image = getArticleThumbnail(article);
  return (
    <div className={`article-thumbnail${image.fit === 'contain' ? ' article-thumbnail--contain' : ''}`}>
      <Image
        src={image.src}
        alt=""
        fill
        sizes="(max-width: 700px) 100vw, (max-width: 1000px) 50vw, 420px"
        loading={leading ? 'eager' : 'lazy'}
        fetchPriority={leading ? 'high' : undefined}
      />
    </div>
  );
}
