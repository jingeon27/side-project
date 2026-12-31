import { expect, it } from 'vitest';

import { translate } from '@/shared/i18n';

import { deleteAccountSchema } from './settings.schema';

it.each([
  ['ko', '탈퇴'],
  ['en', 'delete '],
  ['ja', '退会'],
] as const)('asks for a word the %s keyboard can type before deleting an account', (locale, typed) => {
  const word = translate(locale, '탈퇴');
  const schema = deleteAccountSchema(word);
  expect(schema.safeParse({ confirmation: typed }).success).toBe(true);
  expect(schema.safeParse({ confirmation: '' }).success).toBe(false);
  expect(translate(locale, "계속하려면 '탈퇴'를 입력해 주세요")).toContain(word);
});
