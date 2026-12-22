'use client';

import { ErrorScreen } from '@/shared/ui/ErrorScreen';

export default function RouteError({ retry: onRetry }: { retry: () => void }) {
  return <ErrorScreen onRetry={onRetry} />;
}
