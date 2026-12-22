import { z } from 'zod';

/** 확인 단어는 화면 언어를 따른다. 한글 자판이 없어도 입력할 수 있어야 한다. */
export function deleteAccountSchema(word: string) {
  return z.object({
    confirmation: z
      .string()
      .refine(
        (value) => value.trim().toLowerCase() === word.toLowerCase(),
        "계속하려면 '탈퇴'를 입력해 주세요.",
      ),
  });
}
