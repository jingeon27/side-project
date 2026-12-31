import { afterEach, describe, expect, it, vi } from 'vitest';

import { cardLink } from './card';
import { initializeKakao, kakaoStatus, shareKakao, subscribeKakao } from './kakao';

const origin = 'https://cards.example';
const url = cardLink({ design: 'pouch', recipient: '다솜', sender: '누리', message: '함께 웃자!' }, origin);

function browser(key = 'test-key') {
  vi.stubEnv('VITE_KAKAO_JAVASCRIPT_KEY', key);
  const sdk = {
    init: vi.fn(),
    isInitialized: vi.fn(() => sdk.init.mock.calls.length > 0),
    Share: { sendDefault: vi.fn() },
  };
  const script = {
    remove: vi.fn(),
    onload: null as null | (() => void),
    onerror: null as null | (() => void),
  };
  const append = vi.fn();
  vi.stubGlobal('window', { location: new URL(origin), Kakao: sdk });
  vi.stubGlobal('document', { createElement: () => script, head: { append } });
  return { sdk, script, append };
}

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
});

describe('Kakao share', () => {
  it('skips third-party loading and sharing without a configured key', async () => {
    const { append, sdk } = browser('  ');
    expect(await initializeKakao()).toBe(false);
    expect(shareKakao('pouch', url)).toBe(false);
    expect(append).not.toHaveBeenCalled();
    expect(sdk.Share.sendDefault).not.toHaveBeenCalled();
  });

  it('loads the pinned script once and submits the card only on an explicit share', async () => {
    const { sdk, script, append } = browser();
    const first = initializeKakao();
    const second = initializeKakao();
    expect(append).toHaveBeenCalledExactlyOnceWith(
      expect.objectContaining({
        src: 'https://t1.kakaocdn.net/kakao_js_sdk/2.8.5/kakao.min.js',
        integrity: expect.stringMatching(/^sha384-/),
        crossOrigin: 'anonymous',
        referrerPolicy: 'no-referrer',
      }),
    );
    expect(shareKakao('pouch', url)).toBe(false);
    script.onload?.();
    expect(await Promise.all([first, second])).toEqual([true, true]);
    expect(sdk.init).toHaveBeenCalledExactlyOnceWith('test-key');
    expect(sdk.Share.sendDefault).not.toHaveBeenCalled();
    expect(shareKakao('pouch', url)).toBe(true);
    const link = { webUrl: url, mobileWebUrl: url };
    expect(sdk.Share.sendDefault).toHaveBeenCalledExactlyOnceWith({
      objectType: 'feed',
      content: {
        title: '새해 덕담 카드가 도착했어요',
        description: expect.not.stringMatching(/다솜|누리|함께 웃자/),
        imageUrl: origin + '/images/new-year/pouch-preview.jpg',
        imageWidth: 1200,
        imageHeight: 630,
        link,
      },
      buttonTitle: '카드 열어보기',
    });
  });

  it('recovers after a blocked script and a timeout without reusing a foreign client', async () => {
    vi.useFakeTimers();
    const { script, sdk } = browser();
    const blocked = initializeKakao();
    script.onerror?.();
    expect(await blocked).toBe(false);
    const stalled = initializeKakao();
    await vi.runAllTimersAsync();
    expect(await stalled).toBe(false);
    expect(script.remove).toHaveBeenCalledTimes(2);
    expect(script.onload).toBeNull();
    sdk.isInitialized.mockReturnValue(true);
    const foreign = initializeKakao();
    script.onload?.();
    expect(await foreign).toBe(false);
    expect(sdk.init).not.toHaveBeenCalled();
    expect(shareKakao('pouch', url)).toBe(false);
  });

  it('can retry after script insertion or SDK initialization fails', async () => {
    const { script, sdk, append } = browser();
    append.mockImplementationOnce(() => {
      throw new Error('Blocked');
    });
    expect(await initializeKakao()).toBe(false);
    sdk.init.mockImplementationOnce(() => {
      throw new Error('Unavailable');
    });
    const failed = initializeKakao();
    script.onload?.();
    expect(await failed).toBe(false);
    expect(shareKakao('pouch', url)).toBe(false);
    sdk.init.mockClear();
    const retry = initializeKakao();
    script.onload?.();
    expect(await retry).toBe(true);
    expect(shareKakao('pouch', url)).toBe(true);
  });

  it('rejects unrelated, incomplete, or mismatched links and handles SDK refusal', async () => {
    const { script, sdk } = browser();
    const ready = initializeKakao();
    script.onload?.();
    expect(await ready).toBe(true);
    expect(shareKakao('pouch', url.replace(origin, 'https://other.example'))).toBe(false);
    expect(shareKakao('pouch', url.replace('#', '?private=1#'))).toBe(false);
    expect(shareKakao('pouch', url.slice(0, -10))).toBe(false);
    expect(shareKakao('crane', url)).toBe(false);
    expect(sdk.Share.sendDefault).not.toHaveBeenCalled();
    sdk.Share.sendDefault.mockImplementation(() => {
      throw new Error('Unavailable');
    });
    expect(shareKakao('pouch', url)).toBe(false);
  });

  it('reports SDK progress and a refused share to subscribers, then recovers on the next visit', async () => {
    const { script, sdk } = browser();
    const seen: string[] = [];
    const leave = subscribeKakao(() => seen.push(kakaoStatus()));
    expect(seen).toEqual(['preparing']);
    script.onload?.();
    await vi.waitFor(() => expect(seen).toEqual(['preparing', 'ready']));
    sdk.Share.sendDefault.mockImplementationOnce(() => {
      throw new Error('Blocked popup');
    });
    expect(shareKakao('pouch', url)).toBe(false);
    expect(seen).toEqual(['preparing', 'ready', 'unavailable']);
    leave();

    const leaveAgain = subscribeKakao(vi.fn());
    await vi.waitFor(() => expect(kakaoStatus()).toBe('ready'));
    expect(shareKakao('pouch', url)).toBe(true);
    expect(seen).toHaveLength(3);
    leaveAgain();
  });

  it('reports sharing as unavailable without a configured key', async () => {
    browser('');
    const leave = subscribeKakao(vi.fn());
    await vi.waitFor(() => expect(kakaoStatus()).toBe('unavailable'));
    leave();
  });
});
