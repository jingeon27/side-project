import { TrackView } from '@/shared/analytics/TrackView';
import { publicMetadata } from '@/shared/site';

import { CardStudio } from './CardStudio';

import './cards.css';

export const metadata = publicMetadata(
  '/cards',
  '덕담 만들기',
  '상황에 맞는 덕담 문장을 고르고 내 말투로 고쳐 엽서로 보내세요.',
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
