import { readFileSync } from 'node:fs';
import { Readable } from 'node:stream';

import { defineConfig, type PreviewServer, type ViteDevServer } from 'vite';

import { localDatabase } from './src/local-db';
import { handleApi } from './src/server';

function configureApi(server: ViteDevServer | PreviewServer) {
  const db = localDatabase();
  server.httpServer?.once('close', db.close);
  server.middlewares.use(async (req, res, next) => {
    if (!req.url?.startsWith('/api/')) return next();
    try {
      const request = new Request(new URL(req.url, 'http://' + req.headers.host), {
        method: req.method,
        headers: new Headers(req.headers as Record<string, string>),
        ...(req.method === 'POST'
          ? { body: Readable.toWeb(req) as ReadableStream<Uint8Array>, duplex: 'half' as const }
          : {}),
      });
      const result = await handleApi(request, db);
      res.writeHead(result.status, Object.fromEntries(result.headers));
      res.end(await result.text());
    } catch (error) {
      next(error);
    }
  });
}

export default defineConfig(({ isSsrBuild, mode }) => ({
  plugins: [
    // Native insets are handled by GameActivity. WebView 103 predates container units.
    mode === 'android' && {
      name: 'fruit-tide-webview-units',
      enforce: 'pre',
      transform(source, id) {
        if (!id.endsWith('/src/style.css')) return;
        const fallback = readFileSync(new URL('./src/webview.css', import.meta.url), 'utf8');
        return (source + '\n' + fallback).replace(/(-?[\d.]+)cqw/g, 'calc($1 * var(--field-width) / 100)');
      },
    },
    { name: 'fruit-tide-local-api', configureServer: configureApi, configurePreviewServer: configureApi },
  ],
  build: isSsrBuild
    ? {
        outDir: 'dist/server',
        copyPublicDir: false,
        rollupOptions: { output: { entryFileNames: 'index.js' } },
        target: 'es2022',
      }
    : { outDir: 'dist/client' },
}));
