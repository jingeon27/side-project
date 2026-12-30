import { Dialog } from '@base-ui/react/dialog';
import { RefreshCw, Sparkles } from 'lucide-react';
import { useFormContext, useWatch } from 'react-hook-form';

import { measure } from '../analytics';
import { cardSchema, greetings, messageLimit, nameLimit, type TDesign } from '../card';
import { Cover } from '../Cover';
import { navigate } from '../navigation';
import { Popup } from '../Popup';
import type { TDraft } from '../PostOffice';

function Suggestions() {
  const { setValue, clearErrors, getValues } = useFormContext<TDraft>();
  return (
    <Dialog.Root>
      <Dialog.Trigger className="ny-link" onClick={() => measure('suggestions')}>
        <Sparkles aria-hidden />
        추천 덕담
      </Dialog.Trigger>
      <Popup title="추천 덕담">
        {getValues('message') && <p className="ny-hint">선택한 문구로 쓰던 덕담을 바꿔요.</p>}
        <div className="ny-list">
          {greetings.map((g) => (
            <Dialog.Close
              key={g.label}
              onClick={() => {
                measure('apply');
                setValue('message', g.message, { shouldDirty: true });
                clearErrors('message');
              }}
            >
              <b>{g.label}</b>
              {g.message}
            </Dialog.Close>
          ))}
        </div>
      </Popup>
    </Dialog.Root>
  );
}

export function Editor({ design, onChoose }: { design: TDesign; onChoose: () => void }) {
  const {
    register,
    handleSubmit,
    setError,
    control,
    formState: { errors },
  } = useFormContext<TDraft>();
  const message = useWatch({ control, name: 'message' });
  const handleCreate = handleSubmit((draft) => {
    measure('create', design);
    const result = cardSchema.safeParse({ ...draft, design });
    if (!result.success) {
      const issue = result.error.issues[0];
      const field = issue?.path[0];
      if (field === 'recipient' || field === 'sender' || field === 'message')
        setError(field, { message: issue?.message }, { shouldFocus: true });
      return;
    }
    navigate('preview', design);
  });

  return (
    <form className="ny-write" onSubmit={handleCreate} autoComplete="off">
      <div className="ny-scroll">
        <div className="ny-compose">
          <div className="ny-art">
            <Cover design={design} />
            <button className="ny-link" type="button" onClick={onChoose}>
              <RefreshCw aria-hidden />
              카드 바꾸기
            </button>
          </div>
          <div className="ny-fields">
            <h1>새해 덕담 쓰기</h1>
            <label>
              받는 사람 <small>선택</small>
              <input {...register('recipient')} maxLength={nameLimit} placeholder="누구에게 전할까요?" />
            </label>
            {errors.recipient && <p role="alert">{errors.recipient.message}</p>}
            <div>
              <div className="ny-row">
                <label htmlFor="greeting">덕담</label>
                <Suggestions />
              </div>
              <textarea
                id="greeting"
                {...register('message')}
                maxLength={messageLimit}
                rows={5}
                aria-invalid={!!errors.message}
                placeholder="새해에 전하고 싶은 마음을 적어보세요."
              />
              <div className="ny-row ny-hint">
                {errors.message ? <p role="alert">{errors.message.message}</p> : <span>최대 8줄</span>}
                <span>
                  {message.length} / {messageLimit}
                </span>
              </div>
            </div>
            <label>
              보내는 사람 <small>선택</small>
              <input {...register('sender')} maxLength={nameLimit} placeholder="보내는 분의 이름" />
            </label>
            {errors.sender && <p role="alert">{errors.sender.message}</p>}
          </div>
        </div>
      </div>
      <div className="ny-bar">
        <button type="submit" className="ny-primary">
          카드 완성하기
        </button>
      </div>
    </form>
  );
}
