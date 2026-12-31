import { useState } from 'react';

import { PenLine } from 'lucide-react';

import type { TCard } from '../card';
import { drawFortune } from '../fortune';
import { Letter } from '../letter/Letter';
import { SaveImage } from '../letter/SaveImage';
import { FortuneDialog } from '../ui/FortuneDialog';
import { RestartButton } from '../ui/RestartButton';

export function OpenedCard({ card }: { card: TCard }) {
  const [fortune] = useState(drawFortune);
  return (
    <section className="ny-pair">
      <Letter card={card} />
      <div className="ny-actions">
        <h1>복주머니도 열어보세요</h1>
        <FortuneDialog fortune={fortune}>
          <p className="ny-mission">
            <b>카드를 보낸 사람과 함께</b>
            {fortune.mission}
          </p>
        </FortuneDialog>
        <SaveImage card={card} />
        <RestartButton className="ny-primary">
          <PenLine aria-hidden />
          나도 카드 보내기
        </RestartButton>
      </div>
    </section>
  );
}
