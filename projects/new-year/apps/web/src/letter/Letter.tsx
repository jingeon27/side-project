import { useEffect, useState } from 'react';

import { Download, Heart, Link2, PenLine, Share2 } from 'lucide-react';
import { toast } from 'sonner';

import { measure, measureShare } from '../analytics';
import { cardLink, readCard, type TCard } from '../card';
import { Cover } from '../Cover';
import { Fortune } from '../FortunePouch';
import { initializeKakao, shareKakao } from '../kakao';
import { navigate } from '../navigation';
import { createNewYearImage } from '../postcard-image';

function Letter({ card }: { card: TCard }) {
  return (
    <article className="ny-letter">
      <Cover design={card.design} featured />
      <div className="ny-paper">
        <div className="ny-rule" aria-hidden>
          ✦
        </div>
        {card.recipient && (
          <p>
            <i>To.</i> {card.recipient}
          </p>
        )}
        <p dir="auto">{card.message}</p>
        {card.sender && (
          <p className="ny-from">
            <i>From.</i> {card.sender}
          </p>
        )}
      </div>
    </article>
  );
}

function SaveImage({ card }: { card: TCard }) {
  const [saving, setSaving] = useState(false);
  const handleDownload = async () => {
    measureShare('clicked', 'download', card.design);
    setSaving(true);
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
    } finally {
      setSaving(false);
    }
  };
  return (
    <button className="ny-link" disabled={saving} onClick={handleDownload}>
      <Download aria-hidden />
      {saving ? '이미지 만드는 중' : '이미지 저장'}
    </button>
  );
}

function TalkIcon() {
  return (
    <svg aria-hidden viewBox="0 0 32 32" fill="currentColor">
      <path d="M16 3C7.7 3 1 8.2 1 14.6c0 4.1 2.9 7.7 7.3 9.8L6.6 30c-.1.5.3.8.8.5l7.1-4.4 1.5.1c8.3 0 15-5.2 15-11.6S24.3 3 16 3Z" />
    </svg>
  );
}

function Sharing({ card }: { card: TCard }) {
  const [manual, setManual] = useState(false);
  const url = cardLink(card, location.origin);
  const [kakao, setKakao] = useState<boolean | undefined>();
  useEffect(() => {
    const session = new AbortController();
    async function prepare() {
      const ready = await initializeKakao();
      if (!session.signal.aborted) setKakao(ready);
    }
    void prepare();
    return () => session.abort();
  }, []);
  const handleKakao = () => {
    measureShare('clicked', 'kakao', card.design);
    if (!shareKakao(card.design, url)) {
      setKakao(false);
      toast.error('카카오톡을 열지 못했어요. 링크를 복사해 보내 주세요.');
    }
  };
  const handleCopy = async () => {
    measureShare('clicked', 'link', card.design);
    try {
      await navigator.clipboard.writeText(url);
      measureShare('exported', 'link', card.design);
      setManual(false);
      toast.success('카드 링크를 복사했어요. 카카오톡 대화방에 붙여 넣으세요.');
    } catch {
      setManual(true);
    }
  };
  const handleShare = async () => {
    measureShare('clicked', 'share', card.design);
    try {
      await navigator.share({ title: '새해우체국', url });
      measureShare('exported', 'share', card.design);
    } catch (error) {
      if (error instanceof Error && error.name === 'AbortError') return;
      toast.error('공유 창을 열 수 없어요. 링크를 복사해 주세요.');
    }
  };
  const native = typeof navigator.share === 'function';
  return (
    <>
      <p className="ny-hint">링크가 있는 사람은 누구나 카드를 읽을 수 있어요.</p>
      {kakao !== false && (
        <button className="ny-primary ny-kakao" disabled={!kakao} onClick={handleKakao}>
          <TalkIcon />
          {kakao ? '카카오톡으로 보내기' : '카카오톡 공유 준비 중'}
        </button>
      )}
      {native && kakao === false && (
        <>
          <button className="ny-primary" onClick={handleShare}>
            <Share2 aria-hidden />
            카드 공유하기
          </button>
          <p className="ny-hint">공유 메뉴에서 카카오톡을 선택해 주세요.</p>
        </>
      )}
      {native || kakao !== false ? (
        <div className="ny-tools">
          <button className="ny-link" onClick={handleCopy}>
            <Link2 aria-hidden />
            링크 복사하기
          </button>
          {native && kakao !== false && (
            <button className="ny-link" onClick={handleShare}>
              <Share2 aria-hidden />
              다른 앱 공유
            </button>
          )}
        </div>
      ) : (
        <button className="ny-primary" onClick={handleCopy}>
          <Link2 aria-hidden />
          카카오톡용 링크 복사하기
        </button>
      )}
      {manual && (
        <label className="ny-hint" role="status">
          아래 링크를 선택해 직접 복사해 주세요.
          <input value={url} readOnly onFocus={(e) => e.currentTarget.select()} />
        </label>
      )}
    </>
  );
}

export function Preview({ card, onRestart }: { card: TCard; onRestart: () => void }) {
  return (
    <section className="ny-pair ny-complete">
      <Letter card={card} />
      <div className="ny-actions">
        <h1>카드가 완성됐어요</h1>
        <Sharing card={card} />
        <div className="ny-tools">
          <SaveImage card={card} />
          <button
            className="ny-link"
            onClick={() => {
              measure('edit', card.design);
              navigate('write', card.design);
            }}
          >
            <PenLine aria-hidden />
            수정하기
          </button>
        </div>
        <button className="ny-again" onClick={onRestart}>
          새 카드 만들기
        </button>
      </div>
    </section>
  );
}

export function Received({ fragment, onRestart }: { fragment: string; onRestart: () => void }) {
  const [opened, setOpened] = useState(false);
  const card = readCard(fragment);
  if (!card)
    return (
      <section className="ny-arrival">
        <h1>카드를 열 수 없어요</h1>
        <p>보내신 분께 전체 링크를 다시 요청해 주세요.</p>
        <button className="ny-primary" onClick={onRestart}>
          새 카드 만들기
        </button>
      </section>
    );
  if (!opened)
    return (
      <section className="ny-arrival">
        <h1>{card.recipient && <span>{card.recipient}에게</span>}새해 카드가 도착했어요</h1>
        <button
          className="ny-open"
          onClick={() => {
            measure('open', card.design);
            setOpened(true);
          }}
        >
          <span className="ny-envelope" aria-hidden>
            <Cover design={card.design} />
            <span>
              <Heart fill="currentColor" />
            </span>
          </span>
          <span className="ny-primary">카드 열어보기</span>
        </button>
      </section>
    );
  return (
    <section className="ny-pair">
      <Letter card={card} />
      <div className="ny-actions">
        <h1>복주머니도 열어보세요</h1>
        <Fortune />
        <SaveImage card={card} />
        <button className="ny-primary" onClick={onRestart}>
          <PenLine aria-hidden />
          나도 카드 보내기
        </button>
      </div>
    </section>
  );
}
