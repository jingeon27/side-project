import type { ReactNode } from 'react';

import type { UseFormRegisterReturn } from 'react-hook-form';

export function MessageDraft({
  field,
  initial,
  ready,
  children,
}: {
  field: UseFormRegisterReturn;
  initial: string;
  ready: boolean;
  children?: ReactNode;
}) {
  return (
    <div className="postcard-editor">
      <label htmlFor="message-draft">내 말투로 바꿔 보내기</label>
      <textarea
        key={field.name}
        id="message-draft"
        defaultValue={initial}
        readOnly={!ready}
        {...field}
        maxLength={240}
        rows={2}
      />
      {children}
    </div>
  );
}
