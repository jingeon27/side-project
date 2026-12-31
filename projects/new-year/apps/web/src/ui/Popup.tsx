import type { ReactNode } from 'react';

import { Dialog } from '@base-ui/react/dialog';
import { X } from 'lucide-react';

export function Popup({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Dialog.Portal>
      <Dialog.Backdrop className="ny-backdrop" />
      <Dialog.Popup className="ny-dialog">
        <Dialog.Title>{title}</Dialog.Title>
        <Dialog.Close className="ny-close" aria-label="닫기">
          <X aria-hidden />
        </Dialog.Close>
        {children}
      </Dialog.Popup>
    </Dialog.Portal>
  );
}
