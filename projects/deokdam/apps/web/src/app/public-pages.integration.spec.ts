import request from 'supertest';
import { describe, expect, it } from 'vitest';

const origin = new URL(process.env.DEOKDAM_TEST_ORIGIN ?? 'http://127.0.0.1:3469');
if (origin.protocol !== 'http:' || origin.hostname !== '127.0.0.1') {
  throw new Error('DEOKDAM_TEST_ORIGIN must identify an isolated loopback web server');
}
const server = request(origin.origin);
const pages = [
  ['/stories', '이야기 속 오늘의 덕'],
  ['/cards', '덕담 문장 고르기'],
  ['/reading', '지원했는데 답장이 없어요'],
  ['/reading?topic=parent', '아이에게 무슨 말을 할지 모르겠어요'],
  ['/reading?topic=admission', '성적 발표가 신경 쓰여요'],
  ['/shop', '다음 한 곳에 지원하기까지 7일'],
  ['/shop?topic=parent', '결과를 기다리는 부모의 7일'],
] as const;

describe('production public pages', () => {
  it.each(pages)('shares the cached HTML for %s across cookies and tracking links', async (url, content) => {
    const first = await server.get(url).expect(200);
    expect(first.text).toContain(content);
    expect(first.headers['cache-control']).toMatch(/\bs-maxage=3600\b/);
    expect(first.headers['set-cookie']).toBeUndefined();
    const tracked = new URL(url, origin);
    tracked.searchParams.set('utm_source', 'youtube');
    tracked.searchParams.set('utm_campaign', 'cache-test');
    for (const cookie of ['deokdam.session=cache-test-a', 'deokdam.session=cache-test-b', '']) {
      const cached = await server
        .get(tracked.pathname + tracked.search)
        .set('Cookie', cookie)
        .expect(200)
        .expect('x-nextjs-cache', 'HIT');
      expect(cached.text).toBe(first.text);
      expect(cached.headers['set-cookie']).toBeUndefined();
    }
  });

  it.each(['/reading', '/shop'])('uses the default topic at %s for an unknown topic', async (path) => {
    const original = await server.get(path).expect(200);
    const unknown = await server.get(path).query({ topic: 'unknown', utm_source: 'youtube' }).expect(200);
    expect(unknown.text).toBe(original.text);
    expect(unknown.headers['x-nextjs-cache']).toBe('HIT');
  });

  it('uses the runtime playlist and hides checkout when payments are disabled', async () => {
    const stories = await server.get('/stories').expect(200);
    expect(stories.text).toContain(process.env.DEOKDAM_SHORTS_PLAYLIST_ID ?? 'PLdeokdam-test-playlist00');
    const shop = await server.get('/shop?topic=parent').expect(200);
    expect(shop.text).toContain('결제 준비 중이에요');
    expect(shop.text).not.toContain('구매 계속하기');
    const checkout = await server.get('/shop/checkout?topic=parent').expect(307);
    expect(checkout.headers.location).toBe('/shop?topic=parent');
    expect(checkout.headers['cache-control']).toContain('no-store');
  });
});

describe('production account pages', () => {
  it('returns only the session status and never caches it', async () => {
    const anonymous = await server
      .get('/api/auth/status')
      .expect(200)
      .expect('cache-control', 'private, no-store');
    expect(anonymous.body).toEqual({ signedIn: false });
    expect(anonymous.headers['set-cookie']).toBeUndefined();
    const stale = await server.get('/api/auth/status').set('Cookie', 'deokdam.session=stale').expect(200);
    expect(stale.body).toEqual({ signedIn: false });
    expect(stale.headers['x-nextjs-cache']).toBeUndefined();
  });
  it.each(['/login', '/journal', '/shop/orders', '/shop/checkout?topic=parent'])(
    'keeps %s out of shared caches',
    async (path) => {
      const response = await server.get(path).expect(path === '/login' ? 200 : 307);
      expect(response.headers['cache-control']).toContain('private');
      expect(response.headers['cache-control']).toContain('no-store');
    },
  );

  it.each(['/api/journal', '/api/journal?today=1', '/api/orders'])('keeps %s private', async (path) => {
    await server.get(path).expect(401).expect('cache-control', 'private, no-store');
  });
});
