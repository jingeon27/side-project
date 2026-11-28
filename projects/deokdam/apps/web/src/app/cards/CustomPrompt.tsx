'use client';

import { useFormContext, useWatch } from 'react-hook-form';

import { Button } from '@side/design-system/ui/button';

import type { ICardForm } from '@/features/postcard/card-form';
import { recipientLimit, situationLimit } from '@/features/postcard/contracts';
import type { usePostcardGeneration } from '@/features/postcard/use-postcard-generation';

export function CustomPrompt({
  generation,
  showButton,
}: {
  generation: ReturnType<typeof usePostcardGeneration>;
  showButton: boolean;
}) {
  const form = useFormContext<ICardForm>();
  const { formState } = form;
  const custom = useWatch({ control: form.control, name: 'drafts.custom' });
  return (
    <section className="custom-card-prompt" aria-labelledby="custom-card-heading">
      <h2 id="custom-card-heading">맞춤 덕담</h2>
      <div className="reading-field">
        <label className="field-label" htmlFor="postcard-recipient">
          받을 사람
        </label>
        <input
          id="postcard-recipient"
          placeholder="예시: 친구, 엄마, 직장 선배"
          autoComplete="off"
          onKeyDown={(change) => {
            if (change.key !== 'Enter' || change.nativeEvent.isComposing) return;
            change.preventDefault();
            generation.handleBegin();
          }}
          maxLength={recipientLimit}
          aria-invalid={Boolean(formState.errors.recipient)}
          aria-describedby={formState.errors.recipient ? 'postcard-recipient-error' : undefined}
          {...form.register('recipient')}
        />
        {formState.errors.recipient && (
          <p className="error-text" id="postcard-recipient-error" role="alert">
            {formState.errors.recipient.message}
          </p>
        )}
      </div>
      <div className="reading-field">
        <label className="field-label" htmlFor="postcard-situation">
          전하고 싶은 상황
        </label>
        <textarea
          id="postcard-situation"
          placeholder="예시: 첫 면접을 앞둔 친구에게 연습을 도와주겠다고 말하고 싶어요."
          rows={3}
          maxLength={situationLimit}
          aria-invalid={Boolean(formState.errors.situation)}
          aria-describedby={formState.errors.situation ? 'postcard-situation-error' : undefined}
          {...form.register('situation')}
        />
        {formState.errors.situation && (
          <p className="error-text" id="postcard-situation-error" role="alert">
            {formState.errors.situation.message}
          </p>
        )}
      </div>
      <p className="small-muted">
        이름 대신 관계나 호칭을 적어도 돼요. 이 내용은 덕담집의 내부 AI가 문구를 쓸 때만 사용해요.
      </p>
      <div className="custom-card-actions">
        {showButton && (
          <Button
            type="button"
            variant="secondary"
            disabled={!formState.isReady}
            loading={generation.pending}
            onClick={generation.handleBegin}
          >
            {custom ? '맞춤 문구 다시 만들기' : '맞춤 문구 만들기'}
          </Button>
        )}
        {generation.pending && (
          <Button type="button" variant="ghost" onClick={generation.handleCancel}>
            생성 취소
          </Button>
        )}
      </div>
      {generation.pending && (
        <p className="small-muted" role="status">
          맞춤 문구를 쓰고 있어요.
        </p>
      )}
      {generation.error && (
        <p className="error-text" role="alert">
          {generation.error}
        </p>
      )}
    </section>
  );
}
