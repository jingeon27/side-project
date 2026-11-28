import { queryOptions } from '@tanstack/react-query';
import { z } from 'zod';

const sessionStatus = z.object({ signedIn: z.boolean() }).strict();

export const sessionQuery = queryOptions({
  queryKey: ['account', 'session'],
  queryFn: async ({ signal }) => {
    const response = await fetch('/api/auth/status', { cache: 'no-store', signal });
    if (!response.ok) throw new Error('Could not check session');
    return sessionStatus.parse(await response.json());
  },
});
