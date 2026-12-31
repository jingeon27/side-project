import { useLayoutEffect } from 'react';

import { PenLine } from 'lucide-react';
import { useFormContext } from 'react-hook-form';

import { measure } from '../analytics';
import { cardSchema, type TDesign, type TDraft } from '../card';
import { Letter } from '../letter/Letter';
import { SaveImage } from '../letter/SaveImage';
import { navigate } from '../navigation';
import { Brand } from '../ui/Brand';
import { ChooseButton } from '../ui/ChooseButton';
import { Header, Main } from '../ui/Layout';
import { RestartButton } from '../ui/RestartButton';
import { Sharing } from './Sharing';

// The draft lives in memory, so a reload or going back after a restart opens this step without one.
function MissingDraft({ design }: { design: TDesign }) {
  useLayoutEffect(() => navigate('write', design, true), [design]);
  return null;
}

export function PreviewPage({ design }: { design: TDesign }) {
  const { getValues } = useFormContext<TDraft>();
  const { data: card } = cardSchema.safeParse({ ...getValues(), design });
  if (!card) return <MissingDraft design={design} />;
  const handleEdit = () => {
    measure('edit', design);
    navigate('write', design);
  };

  return (
    <>
      <Header>
        <ChooseButton design={design} aria-label="새해우체국 홈">
          <Brand />
        </ChooseButton>
      </Header>
      <Main>
        <section className="ny-pair ny-complete">
          <Letter card={card} />
          <div className="ny-actions">
            <h1>카드가 완성됐어요</h1>
            <Sharing card={card} />
            <div className="ny-tools">
              <SaveImage card={card} />
              <button className="ny-link" onClick={handleEdit}>
                <PenLine aria-hidden />
                수정하기
              </button>
            </div>
            <RestartButton className="ny-again">새 카드 만들기</RestartButton>
          </div>
        </section>
      </Main>
    </>
  );
}
