import { useEffect, useEffectEvent, useRef } from 'react';

import { ChevronLeft, ChevronRight, PenLine } from 'lucide-react';

import { measure } from '../analytics';
import { designs, type TDesign } from '../card';
import { Cover, covers } from '../Cover';
import { navigate } from '../navigation';

function Sprig() {
  return (
    <svg aria-hidden viewBox="0 0 66 42" fill="#c98933">
      <path
        d="M2 37Q31 31 56 10M14 34Q21 30 22 17M31 27l18 1"
        stroke="#a57942"
        strokeWidth="1.6"
        fill="none"
        strokeLinecap="round"
      />
      <path
        d="M17 33Q6 31 5 24q10-1 12 9M27 30Q35 33 43 31q-9 10-16-1M41 21Q46 11 36 7q-3 9 5 14"
        fill="#78845a"
      />
      <circle cx="22" cy="17" r="4.5" fill="#d4462f" />
      <circle cx="50" cy="27" r="3.5" fill="#bc3828" />
      <g fill="#cb4130">
        {[0, 72, 144, 216, 288].map((a) => (
          <circle key={a} cx="54" cy="6" r="5" transform={'rotate(' + a + ' 54 12)'} />
        ))}
      </g>
      <circle cx="54" cy="12" r="4" fill="#ffd987" />
      <circle cx="54" cy="12" r="1.7" />
      <path d="m8 6 1.4 4.6L14 12l-4.6 1.4L8 18l-1.5-4.6L2 12l4.5-1.4Z" />
    </svg>
  );
}

export function Gallery({ design, onSelect }: { design: TDesign; onSelect: (design: TDesign) => void }) {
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
  const handleBegin = () => {
    measure('write', design);
    navigate('write', design);
  };

  return (
    <section className="ny-gallery" aria-label="카드 고르기">
      <div className="ny-heading">
        <h1>
          <Sprig />
          새해 덕담 카드
          <Sprig />
        </h1>
        <p>소중한 사람에게 전할 카드를 골라보세요</p>
      </div>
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
          return (
            <button
              key={item}
              data-position={position}
              className="ny-slide"
              aria-hidden={Math.abs(position) > 1}
              tabIndex={position === 0 ? 0 : -1}
              aria-label={position === 0 ? covers[item] + ' 카드에 쓰기' : covers[item] + ' 카드 선택'}
              onClick={() => (position === 0 ? handleBegin() : onSelect(item))}
            >
              <Cover design={item} featured={position === 0} />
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
      <div className="ny-dots">
        <span className="sr" aria-live="polite">
          {selected + 1} / {designs.length} {covers[design]}
        </span>
        {designs.map((item, i) => (
          <button
            key={item}
            aria-label={i + 1 + '번 카드 ' + covers[item]}
            aria-pressed={item === design}
            onClick={() => onSelect(item)}
          />
        ))}
      </div>
      <button className="ny-primary" onClick={handleBegin}>
        <PenLine aria-hidden />이 카드로 덕담 쓰기
      </button>
    </section>
  );
}
