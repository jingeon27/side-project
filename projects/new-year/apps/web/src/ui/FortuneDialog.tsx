import type { ReactNode } from 'react';

import { Dialog } from '@base-ui/react/dialog';

import { measure } from '../analytics';
import type { IFortune } from '../fortune';
import { Popup } from './Popup';

export function FortuneDialog({ fortune, children }: { fortune: IFortune; children: ReactNode }) {
  return (
    <Dialog.Root>
      <Dialog.Trigger className="ny-charm" onClick={() => measure('fortune')}>
        <img src="/bag.webp" alt="" width="28" height="28" />
        새해 복 뽑기
      </Dialog.Trigger>
      <Popup title="올해 나에게 찾아온 복">
        <div className="ny-result">
          <img src="/bag.webp" width="132" height="132" alt="복주머니" />
          <h3>{fortune.title}</h3>
          <p>{fortune.wish}</p>
          {children}
        </div>
      </Popup>
    </Dialog.Root>
  );
}
