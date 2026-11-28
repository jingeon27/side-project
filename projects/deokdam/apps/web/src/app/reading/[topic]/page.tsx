import Link from 'next/link';
import { notFound } from 'next/navigation';

import { PersonalReading } from '@/features/reading/PersonalReading';
import { TrackView } from '@/shared/analytics/TrackView';
import { publicMetadata } from '@/shared/site';
import { topics, topicSchema } from '@/shared/topics';

export const metadata = publicMetadata(
  '/reading',
  '생년월일로 보는 AI 사주 풀이',
  '생년월일과 태어난 시각으로 네 기둥을 읽고, 취업 준비와 자녀 응원, 대입 고민에 맞는 풀이와 오늘 해볼 일을 확인하세요.',
);

export const revalidate = 3600;
export function generateStaticParams() {
  return [];
}

export default async function ReadingPage({ params }: PageProps<'/reading/[topic]'>) {
  const input = topicSchema.safeParse((await params).topic);
  if (!input.success) notFound();
  const topic = input.data;
  const adUnit = process.env.DEOKDAM_REWARDED_AD_UNIT?.trim();

  return (
    <main id="main-content" className="site-width reading-width inner-page form-page">
      <TrackView page="reading" />
      <PersonalReading key={topic} topic={topic} adUnit={adUnit || undefined}>
        <nav className="topic-tabs" aria-label="풀이 유형">
          {topicSchema.options.map((option) => (
            <Link
              href={'/reading?topic=' + option}
              key={option}
              aria-current={topic === option ? 'page' : undefined}
            >
              {topics[option].label}
            </Link>
          ))}
        </nav>
      </PersonalReading>
    </main>
  );
}
