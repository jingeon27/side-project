import { Dialog } from '@base-ui/react/dialog';
import { LayoutGrid } from 'lucide-react';

import { measure } from '../analytics';
import { designs, type TDesign } from '../card';
import { Cover } from '../ui/Cover';
import { Popup } from '../ui/Popup';

export function AllCards({ design, onSelect }: { design: TDesign; onSelect: (design: TDesign) => void }) {
  return (
    <Dialog.Root>
      <Dialog.Trigger className="ny-link" aria-label="카드 모아보기" onClick={() => measure('all')}>
        <LayoutGrid aria-hidden />
        <span>카드 모아보기</span>
      </Dialog.Trigger>
      <Popup title="카드 모아보기">
        <div className="ny-options">
          {designs.map((item) => (
            <Dialog.Close key={item} aria-pressed={item === design} onClick={() => onSelect(item)}>
              <Cover design={item} />
            </Dialog.Close>
          ))}
        </div>
      </Popup>
    </Dialog.Root>
  );
}
