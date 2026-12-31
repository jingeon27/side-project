import { useController } from 'react-hook-form';

import { messageLimit, type TDraft } from '../card';
import { Suggestions } from './Suggestions';

export function MessageField() {
  const {
    field,
    fieldState: { error },
  } = useController<TDraft, 'message'>({ name: 'message' });
  return (
    <div>
      <div className="ny-row">
        <label htmlFor="greeting">덕담</label>
        <Suggestions hasDraft={!!field.value} onApply={field.onChange} />
      </div>
      <textarea
        id="greeting"
        {...field}
        maxLength={messageLimit}
        rows={5}
        aria-invalid={!!error}
        placeholder="새해에 전하고 싶은 마음을 적어보세요."
      />
      <div className="ny-row ny-hint">
        {error ? <p role="alert">{error.message}</p> : <span>최대 8줄</span>}
        <span>
          {field.value.length} / {messageLimit}
        </span>
      </div>
    </div>
  );
}
