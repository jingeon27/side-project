import { Dialog } from '@base-ui/react/dialog';
import { Sparkles } from 'lucide-react';

import { measure } from '../analytics';
import { greetings } from '../card';
import { Popup } from '../ui/Popup';

interface ISuggestionsProps {
  hasDraft: boolean;
  onApply: (message: string) => void;
}

export function Suggestions({ hasDraft, onApply }: ISuggestionsProps) {
  return (
    <Dialog.Root>
      <Dialog.Trigger className="ny-link" onClick={() => measure('suggestions')}>
        <Sparkles aria-hidden />
        추천 덕담
      </Dialog.Trigger>
      <Popup title="추천 덕담">
        {hasDraft && <p className="ny-hint">선택한 문구로 쓰던 덕담을 바꿔요.</p>}
        <div className="ny-list">
          {greetings.map((greeting) => (
            <Dialog.Close
              key={greeting.label}
              onClick={() => {
                measure('apply');
                onApply(greeting.message);
              }}
            >
              <b>{greeting.label}</b>
              {greeting.message}
            </Dialog.Close>
          ))}
        </div>
      </Popup>
    </Dialog.Root>
  );
}
