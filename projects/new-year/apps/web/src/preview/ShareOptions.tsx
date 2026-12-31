import { useSyncExternalStore } from 'react';

import { Link2 } from 'lucide-react';

import type { TDesign } from '../card';
import { kakaoStatus, subscribeKakao } from '../kakao';
import { DeviceShareButton } from './DeviceShareButton';
import { KakaoButton } from './KakaoButton';

interface IShareOptionsProps {
  design: TDesign;
  url: string;
  onCopy: () => void;
}

export function ShareOptions({ design, url, onCopy }: IShareOptionsProps) {
  const kakao = useSyncExternalStore(subscribeKakao, kakaoStatus);
  const shareable = typeof navigator.share === 'function';

  if (kakao !== 'unavailable')
    return (
      <>
        <KakaoButton design={design} url={url} ready={kakao === 'ready'} />
        <div className="ny-tools">
          <button className="ny-link" onClick={onCopy}>
            <Link2 aria-hidden />
            링크 복사하기
          </button>
          {shareable && (
            <DeviceShareButton className="ny-link" design={design} url={url}>
              다른 앱 공유
            </DeviceShareButton>
          )}
        </div>
      </>
    );
  if (shareable)
    return (
      <>
        <DeviceShareButton className="ny-primary" design={design} url={url}>
          카드 공유하기
        </DeviceShareButton>
        <p className="ny-hint">공유 메뉴에서 카카오톡을 선택해 주세요.</p>
        <div className="ny-tools">
          <button className="ny-link" onClick={onCopy}>
            <Link2 aria-hidden />
            링크 복사하기
          </button>
        </div>
      </>
    );
  return (
    <button className="ny-primary" onClick={onCopy}>
      <Link2 aria-hidden />
      카카오톡용 링크 복사하기
    </button>
  );
}
