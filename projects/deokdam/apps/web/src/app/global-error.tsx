'use client';

import { ErrorScreen } from '@/shared/ui/ErrorScreen';

import './globals.css';

/** Replaces the root layout when the layout itself fails, so it renders html and body. */
export default function GlobalError({ retry: onRetry }: { retry: () => void }) {
  return (
    <html lang="ko">
      <body>
        <title>덕담집</title>
        <ErrorScreen onRetry={onRetry} />
      </body>
    </html>
  );
}
