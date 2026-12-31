import { useState } from 'react';

import { Dialog } from '@base-ui/react/dialog';
import { useFormContext } from 'react-hook-form';

import { measure } from '../analytics';
import type { TDesign, TDraft } from '../card';
import { drawFortune } from '../fortune';
import { navigate } from '../navigation';
import { FortuneDialog } from '../ui/FortuneDialog';

export function SendFortune({ design }: { design: TDesign }) {
  const [fortune] = useState(drawFortune);
  const { clearErrors, getValues, setValue } = useFormContext<TDraft>();
  const handleSend = () => {
    measure('send-fortune', design);
    setValue('message', fortune.wish);
    clearErrors('message');
    navigate('write', design);
  };
  return (
    <FortuneDialog fortune={fortune}>
      {getValues('message').trim() && (
        <p className="ny-hint">이 복을 보내면 쓰던 덕담이 위 문구로 바뀌어요.</p>
      )}
      <Dialog.Close className="ny-primary" onClick={handleSend}>
        이 복을 카드로 보내기
      </Dialog.Close>
    </FortuneDialog>
  );
}
