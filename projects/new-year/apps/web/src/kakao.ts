import { cardLink, readCard, type TDesign } from './card';

interface ILink {
  webUrl: string;
  mobileWebUrl: string;
}

interface IKakao {
  init: (key: string) => void;
  isInitialized: () => boolean;
  Share?: {
    sendDefault: (feed: {
      objectType: 'feed';
      content: {
        title: string;
        description: string;
        imageUrl: string;
        imageWidth: number;
        imageHeight: number;
        link: ILink;
      };
      buttonTitle: string;
    }) => void;
  };
}

// Only use a client initialized here, never a key supplied by another script on the page.
const clients = new WeakMap<Window, Promise<boolean> | IKakao>();

type TStatus = 'preparing' | 'ready' | 'unavailable';
let status: TStatus = 'unavailable';
const listeners = new Set<() => void>();

function updateStatus(next: TStatus) {
  status = next;
  listeners.forEach((notify) => notify());
}

async function load(key: string): Promise<boolean> {
  const script = document.createElement('script');
  try {
    await new Promise<void>((resolve, reject) => {
      script.src = 'https://t1.kakaocdn.net/kakao_js_sdk/2.8.5/kakao.min.js';
      script.integrity = 'sha384-v6JKY3z4FUkWq21oZDHZe74YvuPk/WUrVLrDHTBojHXClOSa3iXy7sCXPY1jkFbj';
      script.crossOrigin = 'anonymous';
      script.referrerPolicy = 'no-referrer';
      const timeout = setTimeout(reject, 8000);
      script.onload = () => {
        clearTimeout(timeout);
        resolve();
      };
      script.onerror = () => {
        clearTimeout(timeout);
        reject();
      };
      try {
        document.head.append(script);
      } catch (error) {
        clearTimeout(timeout);
        reject(error);
      }
    });
    const sdk = (window as Window & { Kakao?: IKakao }).Kakao;
    if (sdk && !sdk.isInitialized()) {
      sdk.init(key);
      if (sdk.isInitialized() && typeof sdk.Share?.sendDefault === 'function') {
        clients.set(window, sdk);
        return true;
      }
    }
  } catch {
    // Script blocking, timeouts and failed initialization leave the usual share options available.
  } finally {
    script.onload = null;
    script.onerror = null;
    script.remove();
  }
  return false;
}

export async function initializeKakao(): Promise<boolean> {
  const key = import.meta.env.VITE_KAKAO_JAVASCRIPT_KEY?.trim();
  if (!key || typeof window === 'undefined' || window.location.protocol !== 'https:') return false;
  const existing = clients.get(window);
  if (existing instanceof Promise) return existing;
  if (existing) return true;
  const pending = load(key);
  clients.set(window, pending);
  const initialized = await pending;
  if (!initialized) clients.delete(window);
  return initialized;
}

async function prepare() {
  updateStatus('preparing');
  updateStatus((await initializeKakao()) ? 'ready' : 'unavailable');
}

// Showing the share options loads the SDK, and showing them again retries after a failure.
export function subscribeKakao(notify: () => void) {
  listeners.add(notify);
  void prepare();
  return () => {
    listeners.delete(notify);
  };
}

export const kakaoStatus = () => status;

// sendDefault must run in the click handler. It does not report delivery or cancellation.
export function shareKakao(design: TDesign, url: string): boolean {
  if (typeof window === 'undefined') return false;
  const sdk = clients.get(window);
  if (!sdk || sdk instanceof Promise) return false;
  try {
    if (!sdk.isInitialized() || !sdk.Share) return false;
    const card = readCard(new URL(url).hash);
    if (card?.design !== design || cardLink(card, window.location.origin) !== url) return false;
    const link = { webUrl: url, mobileWebUrl: url };
    sdk.Share.sendDefault({
      objectType: 'feed',
      content: {
        title: '새해 덕담 카드가 도착했어요',
        description: '봉투를 열고 새해 덕담과 복주머니를 확인해 보세요.',
        imageUrl: new URL(`/images/new-year/${design}-preview.jpg`, window.location.origin).href,
        imageWidth: 1200,
        imageHeight: 630,
        link,
      },
      // The default button inherits content.link. Repeating the URL can exceed Kakao's mobile limit.
      buttonTitle: '카드 열어보기',
    });
    return true;
  } catch {
    updateStatus('unavailable');
    return false;
  }
}
