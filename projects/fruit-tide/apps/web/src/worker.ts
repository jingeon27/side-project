import html from '../dist/client/index.html?raw';
import { handleApi, type IDatabase } from './server';

interface IBindings {
  DB: IDatabase;
  ASSETS?: { fetch(request: Request): Promise<Response> };
}

export default {
  async fetch(request: Request, env: IBindings) {
    const { pathname } = new URL(request.url);
    if (pathname.startsWith('/api/')) return handleApi(request, env.DB);
    if (pathname === '/' || pathname === '/index.html') {
      return new Response(html, {
        headers: { 'content-type': 'text/html; charset=utf-8', 'cache-control': 'no-cache' },
      });
    }
    return env.ASSETS?.fetch(request) ?? new Response('Not found', { status: 404 });
  },
};
