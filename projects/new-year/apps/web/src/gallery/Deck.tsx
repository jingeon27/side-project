import { useEffect, useEffectEvent, useRef } from 'react';

import { ChevronLeft, ChevronRight } from 'lucide-react';

import { designs, type TDesign } from '../card';
import { Cover, covers } from '../ui/Cover';

interface IDeckProps {
  design: TDesign;
  onSelect: (design: TDesign) => void;
  onWrite: () => void;
}

export function Deck({ design, onSelect, onWrite }: IDeckProps) {
  const selected = designs.indexOf(design);
  const touch = useRef<React.Touch | null>(null);
  const handleMove = (delta: number) =>
    onSelect(designs[(selected + delta + designs.length) % designs.length] ?? designs[0]);
  const handleKey = useEffectEvent((e: KeyboardEvent) => {
    if (e.defaultPrevented || e.altKey || e.metaKey || e.ctrlKey || document.querySelector('[role="dialog"]'))
      return;
    if (e.key === 'ArrowLeft') handleMove(-1);
    if (e.key === 'ArrowRight') handleMove(1);
  });
  useEffect(() => {
    const handlePress = (event: KeyboardEvent) => handleKey(event);
    window.addEventListener('keydown', handlePress);
    return () => window.removeEventListener('keydown', handlePress);
  }, []);

  return (
    <div
      className="ny-deck"
      onTouchStart={(e) => {
        touch.current = e.touches.item(0);
      }}
      onTouchEnd={(e) => {
        const end = e.changedTouches.item(0);
        const start = touch.current;
        touch.current = null;
        if (!start || !end) return;
        const delta = end.clientX - start.clientX;
        if (Math.abs(delta) > 35 && Math.abs(delta) > Math.abs(end.clientY - start.clientY))
          handleMove(delta < 0 ? 1 : -1);
      }}
    >
      {designs.map((item, i) => {
        const position = ((i - selected + designs.length + 2) % designs.length) - 2;
        const current = position === 0;
        return (
          <button
            key={item}
            data-position={position}
            className="ny-slide"
            aria-hidden={Math.abs(position) > 1}
            tabIndex={current ? 0 : -1}
            aria-label={covers[item] + (current ? ' 카드에 쓰기' : ' 카드 선택')}
            onClick={() => (current ? onWrite() : onSelect(item))}
          >
            <Cover design={item} featured={current} />
          </button>
        );
      })}
      <button className="ny-prev" aria-label="이전 카드" onClick={() => handleMove(-1)}>
        <ChevronLeft />
      </button>
      <button className="ny-next" aria-label="다음 카드" onClick={() => handleMove(1)}>
        <ChevronRight />
      </button>
    </div>
  );
}
