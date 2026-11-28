import { TrackView } from '@/shared/analytics/TrackView';
import { publicMetadata } from '@/shared/site';

import { CardStudio } from './CardStudio';

import './cards.css';

export const metadata = publicMetadata(
  '/cards',
  '덕담 만들기',
  '받을 사람과 상황을 적어 맞춤 덕담을 만들고, 내 말투로 고쳐 엽서로 보내세요.',
);

export const revalidate = 3600;

export default function CardsPage() {
  return (
    <main id="main-content" className="form-page">
      <TrackView page="cards" />
      <CardStudio />
    </main>
  );
}
