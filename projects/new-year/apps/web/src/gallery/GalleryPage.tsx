import { PenLine } from 'lucide-react';

import { measure } from '../analytics';
import type { TDesign } from '../card';
import SprigIcon from '../icons/sprig.svg?react';
import { navigate } from '../navigation';
import { Brand } from '../ui/Brand';
import { Header, Main } from '../ui/Layout';
import { AllCards } from './AllCards';
import { Deck } from './Deck';
import { Dots } from './Dots';
import { SendFortune } from './SendFortune';

export function GalleryPage({ design }: { design: TDesign }) {
  const handleSelect = (next: TDesign) => {
    measure('select', next);
    navigate('gallery', next, true);
  };
  const handleWrite = () => {
    measure('write', design);
    navigate('write', design);
  };

  return (
    <>
      <Header>
        <Brand />
        <nav aria-label="새해우체국">
          <AllCards design={design} onSelect={handleSelect} />
          <SendFortune design={design} />
        </nav>
      </Header>
      <Main>
        <section className="ny-gallery" aria-label="카드 고르기">
          <div className="ny-heading">
            <h1>
              <SprigIcon aria-hidden />
              새해 덕담 카드
              <SprigIcon aria-hidden />
            </h1>
            <p>소중한 사람에게 전할 카드를 골라보세요</p>
          </div>
          <Deck design={design} onSelect={handleSelect} onWrite={handleWrite} />
          <Dots design={design} onSelect={handleSelect} />
          <button className="ny-primary" onClick={handleWrite}>
            <PenLine aria-hidden />이 카드로 덕담 쓰기
          </button>
        </section>
      </Main>
    </>
  );
}
