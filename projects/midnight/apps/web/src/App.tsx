import { useEffect, useLayoutEffect, useRef, useState, useSyncExternalStore } from 'react';

import dayjs from 'dayjs';

import { track } from './analytics';
import { getCountdown, getPreviewCountdown } from './countdown';
import { Display } from './Display';
import { Fireworks } from './fireworks';
import { Icon } from './Icon';
import { SoundEffects } from './sound';
import { Toolbar } from './Toolbar';

function subscribeClock(update: () => void) {
  const id = window.setInterval(update, 100);
  document.addEventListener('visibilitychange', update);
  window.addEventListener('pageshow', update);
  return () => {
    window.clearInterval(id);
    document.removeEventListener('visibilitychange', update);
    window.removeEventListener('pageshow', update);
  };
}

// Keep the real clock and the preview on their own second boundaries, even after a suspended tab.
function latestTick(start: number | null) {
  const now = dayjs().valueOf();
  const live = now - (now % 1000);
  if (start === null) return live;
  return Math.max(live, now - ((now - start) % 1000));
}

export function App() {
  const [sound] = useState(() => new SoundEffects());
  const [start, setStart] = useState<number | null>(null);
  const host = useRef<HTMLButtonElement>(null);
  const dial = useRef<HTMLDivElement>(null);
  const sky = useRef<Fireworks | null>(null);
  const now = useSyncExternalStore(subscribeClock, () => latestTick(start));
  const live = getCountdown(now);
  const canPreview = live.remainingSeconds > 10;
  const preview = start !== null && canPreview && now - start < 16_000;
  const time = preview ? getPreviewCountdown(now, start) : live;
  const { year, celebrating, remainingSeconds } = time;

  useEffect(() => () => sound.disable(), [sound]);

  useEffect(() => {
    if (celebrating) void track('celebration_viewed', { year, preview });
  }, [celebrating, year, preview]);

  useEffect(() => {
    if (remainingSeconds > 0 && remainingSeconds <= 10) sound.tick();
  }, [remainingSeconds, sound]);

  useEffect(() => {
    if (start === null) return;
    const finish = () => {
      void track('preview_ended', { reason: 'finished' });
      setStart(null);
    };
    const cancel = (event: KeyboardEvent) => {
      if (event.key !== 'Escape') return;
      void track('preview_ended', { reason: 'cancel' });
      setStart(null);
    };
    const lifetime = window.setTimeout(finish, preview ? Math.max(0, start + 16_000 - dayjs().valueOf()) : 0);
    window.addEventListener('keydown', cancel);
    return () => {
      window.removeEventListener('keydown', cancel);
      window.clearTimeout(lifetime);
    };
  }, [start, preview]);

  useLayoutEffect(() => {
    if (!host.current || !dial.current) return;
    const scene = new Fireworks(host.current, dial.current, sound);
    sky.current = scene;
    return () => {
      scene.dispose();
      sky.current = null;
    };
  }, [sound]);

  useLayoutEffect(() => {
    sky.current?.setCountdown(remainingSeconds);
  }, [remainingSeconds]);

  const handlePreview = () => {
    if (preview) {
      void track('preview_ended', { reason: 'cancel' });
      setStart(null);
      return;
    }
    void track('preview_started', { year });
    setStart(dayjs().valueOf());
  };

  return (
    <main className={celebrating ? 'scene celebrating' : 'scene'}>
      <button
        type="button"
        aria-label="폭죽 터뜨리기"
        className="sky"
        ref={host}
        onClick={(event) => {
          const bounds = event.currentTarget.getBoundingClientRect();
          const keypress = event.detail === 0;
          const x = keypress ? 0.15 + Math.random() * 0.7 : (event.clientX - bounds.left) / bounds.width;
          const y = keypress ? 0.22 : (event.clientY - bounds.top) / bounds.height;
          sky.current?.launch(x, y);
          void track('firework_launched', { preview });
        }}
      />
      <Toolbar sound={sound} />
      <div className="center" ref={dial}>
        <Display time={time} preview={preview} />
        {canPreview && (
          <button className="control preview" type="button" onClick={handlePreview}>
            <Icon name={preview ? 'close' : 'play'} />
            {preview ? '미리보기 종료' : '10초 미리보기'}
          </button>
        )}
      </div>
      <footer>
        <div className="location">
          <span className="signal" />
          <time>{time.clock}</time> <span>KST</span>
        </div>
        <div className="hint">
          <Icon name="flare" />
          화면을 눌러 불꽃을 터뜨려 보세요
        </div>
      </footer>
    </main>
  );
}
