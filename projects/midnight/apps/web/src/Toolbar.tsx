import { useEffect, useState, useSyncExternalStore } from 'react';

import { track } from './analytics';
import { Icon } from './Icon';
import type { SoundEffects } from './sound';

function subscribeFullscreen(update: () => void) {
  const handleChange = () => {
    update();
    void track('fullscreen_toggled', { enabled: Boolean(document.fullscreenElement) });
  };
  document.addEventListener('fullscreenchange', handleChange);
  return () => document.removeEventListener('fullscreenchange', handleChange);
}

export function Toolbar({ sound }: { sound: SoundEffects }) {
  const [enabled, setEnabled] = useState(false);
  const [starting, setStarting] = useState(false);
  const [notice, setNotice] = useState<{ text: string } | null>(null);
  const fullscreen = useSyncExternalStore(subscribeFullscreen, () => Boolean(document.fullscreenElement));
  const audioLabel = enabled ? '소리 끄기' : '소리 켜기';
  const screenLabel = fullscreen ? '전체 화면 종료' : '전체 화면';

  useEffect(() => {
    if (!notice) return;
    const id = window.setTimeout(() => setNotice(null), 3000);
    return () => window.clearTimeout(id);
  }, [notice]);

  const handleSound = async () => {
    setStarting(true);
    try {
      if (enabled) sound.disable();
      if (!enabled) await sound.enable();
      setEnabled(!enabled);
      void track('sound_toggled', { enabled: !enabled });
    } catch {
      setNotice({ text: '소리를 켤 수 없어요. 브라우저 설정을 확인해 주세요.' });
    } finally {
      setStarting(false);
    }
  };

  const handleFullscreen = async () => {
    try {
      if (fullscreen) return await document.exitFullscreen();
      await document.documentElement.requestFullscreen();
    } catch {
      setNotice({ text: '전체 화면으로 전환할 수 없어요.' });
    }
  };

  const handleShare = async () => {
    setNotice(null);
    const method = typeof navigator.share === 'function' ? 'native' : 'copy';
    const url = window.location.origin + window.location.pathname;
    void track('share_clicked', { method });
    try {
      if (method === 'native') await navigator.share({ title: document.title, url });
      if (method === 'copy') {
        await navigator.clipboard.writeText(url);
        setNotice({ text: '링크를 복사했어요' });
      }
      void track('share_result', { method, result: 'success' });
    } catch (error) {
      const canceled = error instanceof DOMException && error.name === 'AbortError';
      void track('share_result', { method, result: canceled ? 'cancel' : 'failure' });
      if (!canceled) setNotice({ text: '공유할 수 없어요. 주소창에서 링크를 복사해 주세요.' });
    }
  };

  return (
    <header>
      <div className="controls">
        <button
          className="control"
          type="button"
          title={audioLabel}
          aria-label={audioLabel}
          aria-pressed={enabled}
          disabled={starting}
          onClick={handleSound}
        >
          <Icon name={enabled ? 'sound' : 'muted'} />
        </button>
        {document.fullscreenEnabled && (
          <button
            className="control"
            type="button"
            title={screenLabel}
            aria-label={screenLabel}
            onClick={handleFullscreen}
          >
            <Icon name={fullscreen ? 'contract' : 'expand'} />
          </button>
        )}
        {window.location.protocol !== 'file:' && (
          <button
            className="control share"
            type="button"
            aria-label="공유하기"
            title="공유하기"
            onClick={handleShare}
          >
            <Icon name="share" />
          </button>
        )}
      </div>
      <div role="status" className="notice">
        {notice?.text}
      </div>
    </header>
  );
}
