import { useTransition } from 'react';

import { Download } from 'lucide-react';
import { toast } from 'sonner';

import { measureShare } from '../analytics';
import type { TCard } from '../card';
import { createNewYearImage } from '../postcard-image';

export function SaveImage({ card }: { card: TCard }) {
  const [saving, startSaving] = useTransition();
  const handleDownload = () => {
    measureShare('clicked', 'download', card.design);
    startSaving(async () => {
      try {
        const blob = await createNewYearImage(card);
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = '새해우체국.png';
        a.click();
        setTimeout(() => URL.revokeObjectURL(url), 30000);
        measureShare('exported', 'download', card.design);
        toast.success('카드 이미지 다운로드를 시작했어요.');
      } catch {
        toast.error('이미지를 만들지 못했어요. 다시 시도해 주세요.');
      }
    });
  };
  return (
    <button className="ny-link" disabled={saving} onClick={handleDownload}>
      <Download aria-hidden />
      {saving ? '이미지 만드는 중' : '이미지 저장'}
    </button>
  );
}
