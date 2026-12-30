import { designs, type TDesign } from './card';

export type TStep = 'gallery' | 'write' | 'preview';

// Keep only the public cover and step in history. A received letter lives entirely in its fragment.
export function subscribe(notify: () => void) {
  window.addEventListener('popstate', notify);
  window.addEventListener('hashchange', notify);
  window.addEventListener('new-year-location', notify);
  return () => {
    window.removeEventListener('popstate', notify);
    window.removeEventListener('hashchange', notify);
    window.removeEventListener('new-year-location', notify);
  };
}

export function locationDetails(href: string) {
  const url = new URL(href);
  const selection = url.searchParams.get('design');
  return {
    design: designs.find((design) => design === selection) ?? designs[0],
    step: url.searchParams.get('step'),
    fragment: url.hash.startsWith('#card=') ? url.hash : '',
  };
}

export function navigate(step: TStep, design: TDesign, replace = false) {
  const url = new URL(window.location.href);
  url.pathname = '/';
  if (url.hash.startsWith('#card=')) url.hash = '';
  if (step === 'gallery') url.searchParams.delete('step');
  if (step !== 'gallery') url.searchParams.set('step', step);
  url.searchParams.set('design', design);
  if (replace) window.history.replaceState(null, '', url);
  if (!replace) window.history.pushState(null, '', url);
  window.dispatchEvent(new Event('new-year-location'));
}
