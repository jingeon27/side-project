import { RefreshCw } from 'lucide-react';
import { useFormContext } from 'react-hook-form';

import { measure } from '../analytics';
import type { TDesign, TDraft } from '../card';
import { navigate } from '../navigation';
import { Brand } from '../ui/Brand';
import { ChooseButton } from '../ui/ChooseButton';
import { Cover } from '../ui/Cover';
import { Header, Main } from '../ui/Layout';
import { MessageField } from './MessageField';
import { NameField } from './NameField';

export function WritePage({ design }: { design: TDesign }) {
  const { handleSubmit } = useFormContext<TDraft>();
  return (
    <>
      <Header>
        <ChooseButton design={design} aria-label="새해우체국 홈">
          <Brand />
        </ChooseButton>
      </Header>
      <Main>
        <form
          className="ny-write"
          onSubmit={handleSubmit(() => navigate('preview', design))}
          autoComplete="off"
        >
          <div className="ny-scroll">
            <div className="ny-compose">
              <div className="ny-art">
                <Cover design={design} />
                <ChooseButton design={design} className="ny-link">
                  <RefreshCw aria-hidden />
                  카드 바꾸기
                </ChooseButton>
              </div>
              <div className="ny-fields">
                <h1>새해 덕담 쓰기</h1>
                <NameField name="recipient" label="받는 사람" placeholder="누구에게 전할까요?" />
                <MessageField />
                <NameField name="sender" label="보내는 사람" placeholder="보내는 분의 이름" />
              </div>
            </div>
          </div>
          <div className="ny-bar">
            <button type="submit" className="ny-primary" onClick={() => measure('create', design)}>
              카드 완성하기
            </button>
          </div>
        </form>
      </Main>
    </>
  );
}
