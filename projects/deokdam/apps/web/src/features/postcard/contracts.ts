import { z } from 'zod';

export const recipientLimit = 30;
export const situationLimit = 180;
export const customPostcardTitle = '오늘의 덕담';
export const customPostcardSource = { surface: 'cards', source: 'custom' } as const;

export const postcardPromptSchema = z
  .object({
    recipient: z.string().trim().min(1, '받을 사람을 적어 주세요.').max(recipientLimit),
    situation: z.string().trim().min(1, '어떤 상황인지 적어 주세요.').max(situationLimit),
  })
  .strict();

export type TPostcardPrompt = z.infer<typeof postcardPromptSchema>;

export const postcardDraftSchema = z.object({ message: z.string().trim().min(1).max(240) }).strict();
