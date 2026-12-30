import { useState } from 'react';

import { Dialog } from '@base-ui/react/dialog';

import { measure } from './analytics';
import { drawFortune } from './fortune';
import { Popup } from './Popup';

export function Fortune({ onSend, hasDraft }: { hasDraft?: boolean; onSend?: (wish: string) => void }) {
  const [fortune, setFortune] = useState<ReturnType<typeof drawFortune>>();
  return (
    <Dialog.Root>
      <Dialog.Trigger
        className="ny-charm"
        onClick={() => {
          measure('fortune');
          setFortune(fortune ?? drawFortune());
        }}
      >
        <img src="/bag.webp" alt="" width="28" height="28" />
        새해 복 뽑기
      </Dialog.Trigger>
      <Popup title="올해 나에게 찾아온 복">
        {fortune && (
          <div className="ny-result">
            <img src="/bag.webp" width="132" height="132" alt="복주머니" />
            <h3>{fortune.title}</h3>
            <p>{fortune.wish}</p>
            {hasDraft && <p className="ny-hint">이 복을 보내면 쓰던 덕담이 위 문구로 바뀌어요.</p>}
            {onSend ? (
              <Dialog.Close className="ny-primary" onClick={() => onSend(fortune.wish)}>
                이 복을 카드로 보내기
              </Dialog.Close>
            ) : (
              <p className="ny-mission">
                <b>카드를 보낸 사람과 함께</b>
                {fortune.mission}
              </p>
            )}
          </div>
        )}
      </Popup>
    </Dialog.Root>
  );
}
