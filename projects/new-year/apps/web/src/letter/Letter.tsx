import type { TCard } from '../card';
import { Cover } from '../ui/Cover';

export function Letter({ card }: { card: TCard }) {
  return (
    <article className="ny-letter">
      <Cover design={card.design} featured />
      <div className="ny-paper">
        <div className="ny-rule" aria-hidden>
          ✦
        </div>
        {card.recipient && (
          <p>
            <i>To.</i> {card.recipient}
          </p>
        )}
        <p dir="auto">{card.message}</p>
        {card.sender && (
          <p className="ny-from">
            <i>From.</i> {card.sender}
          </p>
        )}
      </div>
    </article>
  );
}
