import { Heart } from 'lucide-react';

import { measure } from '../analytics';
import type { TCard } from '../card';
import { Cover } from '../ui/Cover';

export function Envelope({ card, onOpen }: { card: TCard; onOpen: () => void }) {
  const handleOpen = () => {
    measure('open', card.design);
    onOpen();
  };
  return (
    <section className="ny-arrival">
      <h1>{card.recipient && <span>{card.recipient}에게</span>}새해 카드가 도착했어요</h1>
      <button className="ny-open" onClick={handleOpen}>
        <span className="ny-envelope" aria-hidden>
          <Cover design={card.design} />
          <span>
            <Heart fill="currentColor" />
          </span>
        </span>
        <span className="ny-primary">카드 열어보기</span>
      </button>
    </section>
  );
}
