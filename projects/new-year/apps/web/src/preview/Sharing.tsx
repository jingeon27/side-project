import { useState } from 'react';

import { toast } from 'sonner';

import { measureShare } from '../analytics';
import { cardLink, type TCard } from '../card';
import { ShareOptions } from './ShareOptions';

export function Sharing({ card }: { card: TCard }) {
  const [copyBlocked, setCopyBlocked] = useState(false);
  const url = cardLink(card, location.origin);
  const handleCopy = async () => {
    measureShare('clicked', 'link', card.design);
    try {
      await navigator.clipboard.writeText(url);
      measureShare('exported', 'link', card.design);
      setCopyBlocked(false);
      toast.success('카드 링크를 복사했어요. 카카오톡 대화방에 붙여 넣으세요.');
    } catch {
      setCopyBlocked(true);
    }
  };
  return (
    <>
      <p className="ny-hint">링크가 있는 사람은 누구나 카드를 읽을 수 있어요.</p>
      <ShareOptions design={card.design} url={url} onCopy={handleCopy} />
      {copyBlocked && (
        <label className="ny-hint" role="status">
          아래 링크를 선택해 직접 복사해 주세요.
          <input value={url} readOnly onFocus={(e) => e.currentTarget.select()} />
        </label>
      )}
    </>
  );
}
