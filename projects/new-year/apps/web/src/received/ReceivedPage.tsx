import { useState } from 'react';

import { readCard, type TCard } from '../card';
import { Brand } from '../ui/Brand';
import { Header, Main } from '../ui/Layout';
import { RestartButton } from '../ui/RestartButton';
import { Envelope } from './Envelope';
import { OpenedCard } from './OpenedCard';

function BrokenLink() {
  return (
    <section className="ny-arrival">
      <h1>카드를 열 수 없어요</h1>
      <p>보내신 분께 전체 링크를 다시 요청해 주세요.</p>
      <RestartButton className="ny-primary">새 카드 만들기</RestartButton>
    </section>
  );
}

function ReceivedCard({ card }: { card: TCard }) {
  const [opened, setOpened] = useState(false);
  if (!opened) return <Envelope card={card} onOpen={() => setOpened(true)} />;
  return <OpenedCard card={card} />;
}

export function ReceivedPage({ fragment }: { fragment: string }) {
  const card = readCard(fragment);
  return (
    <>
      <Header>
        <RestartButton aria-label="새해우체국 홈">
          <Brand />
        </RestartButton>
      </Header>
      <Main>{card ? <ReceivedCard card={card} /> : <BrokenLink />}</Main>
    </>
  );
}
