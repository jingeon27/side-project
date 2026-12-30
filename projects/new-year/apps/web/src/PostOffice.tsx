import { useSyncExternalStore } from 'react';

import { Dialog } from '@base-ui/react/dialog';
import { LayoutGrid } from 'lucide-react';
import { FormProvider, useForm } from 'react-hook-form';

import { measure } from './analytics';
import { cardSchema, designs, type TCard, type TDesign } from './card';
import { Cover } from './Cover';
import { Fortune } from './FortunePouch';
import { Gallery } from './gallery/Gallery';
import { Editor } from './letter/Editor';
import { Preview, Received } from './letter/Letter';
import { locationDetails, navigate, subscribe } from './navigation';
import { Popup } from './Popup';

export type TDraft = Omit<TCard, 'design'>;

function AllCards({ design, onSelect }: { design: TDesign; onSelect: (design: TDesign) => void }) {
  return (
    <Dialog.Root>
      <Dialog.Trigger className="ny-link" aria-label="카드 모아보기" onClick={() => measure('all')}>
        <LayoutGrid aria-hidden />
        <span>카드 모아보기</span>
      </Dialog.Trigger>
      <Popup title="카드 모아보기">
        <div className="ny-options">
          {designs.map((item) => (
            <Dialog.Close key={item} aria-pressed={item === design} onClick={() => onSelect(item)}>
              <Cover design={item} />
            </Dialog.Close>
          ))}
        </div>
      </Popup>
    </Dialog.Root>
  );
}

function Brand() {
  return (
    <span className="ny-brand">
      <svg viewBox="0 0 50 42" fill="none" aria-hidden>
        <g transform="rotate(-10 23 24)" strokeLinejoin="round">
          <path d="M4 16L23 3l19 13v21H4Z" fill="#a32b20" stroke="#a32b20" strokeWidth="3" />
          <rect x="8" y="8" width="30" height="24" rx="2" fill="#fff9e5" stroke="#b73323" strokeWidth="1.5" />
          <path d="M23 23.5c-3-3-7-5-7-8.5a4 4 0 0 1 7-2 4 4 0 0 1 7 2c0 3.5-4 5.5-7 8.5Z" fill="#d9432c" />
          <path d="m3.2 15 20 13L43 15v21Q43 38 41 38H5Q3 38 3 36Z" fill="#ce422c" />
          <path d="M4 37 21 24q2-1.5 4 0l17 13" stroke="#fff0c5" strokeWidth="1.3" fill="#da4a32" />
        </g>
        <path d="m40 1 1.8 5.1L47 8l-5.2 1.7L40 15l-1.7-5.3L33 8l5.3-1.9Z" fill="#cf9330" />
      </svg>
      새해우체국
    </span>
  );
}

export function PostOffice() {
  const href = useSyncExternalStore(subscribe, () => window.location.href);
  const { design, step, fragment } = locationDetails(href);
  const form = useForm<TDraft>({ defaultValues: { recipient: '', sender: '', message: '' } });
  const handleSelect = (next: TDesign) => {
    measure('select', next);
    navigate('gallery', next, true);
  };
  const handleGallery = () => {
    measure('choose', design);
    navigate('gallery', design);
  };
  const handleRestart = () => {
    measure('restart');
    form.reset();
    navigate('gallery', designs[0]);
  };
  const preview = step === 'preview' && cardSchema.safeParse({ ...form.getValues(), design });
  const writing = !fragment && (step === 'write' || (preview && !preview.success));
  const choosing = !fragment && !writing && !preview;

  function screen() {
    if (fragment) return <Received key={fragment} fragment={fragment} onRestart={handleRestart} />;
    if (preview && preview.success) return <Preview card={preview.data} onRestart={handleRestart} />;
    if (writing) return <Editor design={design} onChoose={handleGallery} />;
    return <Gallery design={design} onSelect={handleSelect} />;
  }

  return (
    <div className="ny-office">
      <header className="ny-header">
        <button className="skip-link" onClick={() => document.getElementById('main-content')?.focus()}>
          본문으로 건너뛰기
        </button>
        {choosing ? (
          <Brand />
        ) : (
          <button aria-label="새해우체국 홈" onClick={fragment ? handleRestart : handleGallery}>
            <Brand />
          </button>
        )}
        <nav aria-label="새해우체국">
          {choosing && <AllCards design={design} onSelect={handleSelect} />}
          {choosing && (
            <Fortune
              hasDraft={!!form.getValues('message').trim()}
              onSend={(wish) => {
                measure('send-fortune', design);
                form.setValue('message', wish);
                form.clearErrors('message');
                navigate('write', design);
              }}
            />
          )}
        </nav>
      </header>
      <main id="main-content" tabIndex={-1}>
        <FormProvider {...form}>{screen()}</FormProvider>
      </main>
    </div>
  );
}
