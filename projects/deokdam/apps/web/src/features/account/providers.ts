import { z } from 'zod';

export const providerSchema = z.enum(['google', 'kakao']);
export type TProvider = z.infer<typeof providerSchema>;
export const accountProviderSchema = z.enum([...providerSchema.options, 'local']);
export type TAccountProvider = z.infer<typeof accountProviderSchema>;
export const providerNames = { google: 'Google', kakao: '카카오', local: '내' } satisfies Record<
  TAccountProvider,
  string
>;
