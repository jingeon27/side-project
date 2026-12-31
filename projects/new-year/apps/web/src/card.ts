import { z } from 'zod';

export const designs = ['sheep', 'blossom', 'pouch', 'sunrise', 'crane'] as const;
export type TDesign = (typeof designs)[number];

export const nameLimit = 12;
export const messageLimit = 120;

const singleLine = (text: string) => !/[\p{Cc}\p{Cs}\p{Zl}\p{Zp}]/u.test(text);
const nameSchema = z
  .string()
  .max(nameLimit, '이름은 12자까지 적을 수 있어요.')
  .refine(singleLine, '이름을 한 줄로 적어 주세요.')
  .trim();

export const cardSchema = z.strictObject({
  design: z.enum(designs),
  recipient: nameSchema,
  sender: nameSchema,
  message: z
    .string()
    .overwrite((text) => text.replace(/\r\n?/g, '\n'))
    .max(messageLimit, '덕담은 120자까지 적을 수 있어요.')
    .refine((text) => singleLine(text.replaceAll('\n', '')), '덕담에 표시할 수 없는 문자가 있어요.')
    .trim()
    .min(1, '덕담을 적어 주세요.')
    .refine((text) => text.split('\n').length <= 8, '덕담은 8줄까지 적을 수 있어요.'),
});

export type TCard = z.infer<typeof cardSchema>;

export const draftSchema = cardSchema.omit({ design: true });

export type TDraft = z.infer<typeof draftSchema>;

export const greetings = [
  { label: '친구', message: '올해도 별일 아닌 얘기로 한참 웃자.\n새해 첫 수다는 언제가 좋아?' },
  { label: '가족', message: '올해는 다 같이 밥 먹는 날이 더 많았으면 좋겠어요.\n늘 고맙고 사랑해요.' },
  {
    label: '직장',
    message:
      '지난 한 해 함께 고민해 주셔서 든든했습니다.\n새해에도 건강하시고 반가운 소식 가득하시길 바랍니다.',
  },
  { label: '연인', message: '올해 달력에도 우리 약속을 하나씩 채워 가자.\n너와 함께 맞는 새해라 더 설레.' },
  {
    label: '누구에게나',
    message: '새해엔 마음에 품어 둔 소원이 하나씩 이루어지고\n웃으며 잠드는 밤이 많아지길 바라요.',
  },
] as const satisfies readonly { label: string; message: string }[];

// The Kakao feed repeats the URL in several fields. Bound the size even for full Korean letters.
// Keep these wire IDs stable if the gallery is reordered.
const coverIds = { sheep: 1, blossom: 2, pouch: 3, sunrise: 4, crane: 5 } as const satisfies Record<
  TDesign,
  number
>;
const prefix = '#card=2.';
const legacyPrefix = '#card=1.';
const headerLength = 4;

function encodeLetter(card: TCard): Uint8Array {
  const text = card.recipient + card.sender + card.message;
  const bytes = new Uint8Array(headerLength + text.length * 2);
  bytes.set([coverIds[card.design], card.recipient.length, card.sender.length, card.message.length]);
  const view = new DataView(bytes.buffer);
  // Lengths and indices are UTF-16 code units, just like the form's maxLength.
  text.split('').forEach((unit, index) => view.setUint16(headerLength + index * 2, unit.charCodeAt(0)));
  return bytes;
}

function decodeLetter(bytes: Uint8Array) {
  if (bytes.length < headerLength) return null;
  const [id, recipientLength, senderLength, messageLength] = bytes;
  if (recipientLength === undefined || senderLength === undefined || messageLength === undefined) return null;
  const end = recipientLength + senderLength;
  if (bytes.length !== headerLength + (end + messageLength) * 2) return null;
  const text = new TextDecoder('utf-16be', { fatal: true, ignoreBOM: true }).decode(
    bytes.subarray(headerLength),
  );
  return {
    design: designs.find((design) => coverIds[design] === id),
    recipient: text.slice(0, recipientLength),
    sender: text.slice(recipientLength, end),
    message: text.slice(end),
  };
}

export function cardLink(card: TCard, origin: string): string {
  const bytes = encodeLetter(cardSchema.parse(card));
  const payload = btoa(String.fromCharCode(...bytes))
    .replaceAll('+', '-')
    .replaceAll('/', '_')
    .replace(/=+$/, '');
  const url = new URL('/c/' + card.design + '/', origin);
  url.hash = prefix + payload;
  return url.href;
}

export function readCard(hash: string): TCard | null {
  const legacy = hash.startsWith(legacyPrefix);
  if (hash.length > 1024 || (!legacy && !hash.startsWith(prefix))) return null;
  const payload = hash.slice(prefix.length);
  if (!/^[A-Za-z0-9_-]+$/.test(payload)) return null;

  try {
    const binary = atob(payload.replaceAll('-', '+').replaceAll('_', '/'));
    const bytes = Uint8Array.from(binary, (character) => character.charCodeAt(0));
    const decoded: unknown = legacy
      ? JSON.parse(new TextDecoder('utf-8', { fatal: true }).decode(bytes))
      : decodeLetter(bytes);
    const parsed = cardSchema.safeParse(decoded);
    return parsed.success ? parsed.data : null;
  } catch (error) {
    if (error instanceof DOMException || error instanceof TypeError || error instanceof SyntaxError)
      return null;
    throw error;
  }
}
