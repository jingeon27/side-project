import { toast } from 'sonner';

import { measureShare } from '../analytics';
import type { TDesign } from '../card';
import TalkIcon from '../icons/talk.svg?react';
import { shareKakao } from '../kakao';

export function KakaoButton({ design, url, ready }: { design: TDesign; url: string; ready: boolean }) {
  const handleShare = () => {
    measureShare('clicked', 'kakao', design);
    if (!shareKakao(design, url)) toast.error('카카오톡을 열지 못했어요. 링크를 복사해 보내 주세요.');
  };
  return (
    <button className="ny-primary ny-kakao" disabled={!ready} onClick={handleShare}>
      <TalkIcon aria-hidden />
      {ready ? '카카오톡으로 보내기' : '카카오톡 공유 준비 중'}
    </button>
  );
}
