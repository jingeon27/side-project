import type { ReactNode } from 'react';

import { Share2 } from 'lucide-react';
import { toast } from 'sonner';

import { measureShare } from '../analytics';
import type { TDesign } from '../card';

interface IDeviceShareButtonProps {
  className: string;
  design: TDesign;
  url: string;
  children: ReactNode;
}

export function DeviceShareButton({ className, design, url, children }: IDeviceShareButtonProps) {
  const handleShare = async () => {
    measureShare('clicked', 'share', design);
    try {
      await navigator.share({ title: '새해우체국', url });
      measureShare('exported', 'share', design);
    } catch (error) {
      if (error instanceof Error && error.name === 'AbortError') return;
      toast.error('공유 창을 열 수 없어요. 링크를 복사해 주세요.');
    }
  };
  return (
    <button className={className} onClick={handleShare}>
      <Share2 aria-hidden />
      {children}
    </button>
  );
}
