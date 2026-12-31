import { describe, expect, it } from 'vitest';

import { cardLink, cardSchema, designs, greetings, readCard, type TCard } from './card';

const card = {
  design: 'sheep',
  recipient: '우리 가족',
  sender: '수진',
  message: '새해엔 🌅\n\n우리  더 자주 만나요! ❤️',
} satisfies TCard;

describe('New Year card links', () => {
  it.each(designs)('round-trips %s without putting personal data in requests', (design) => {
    const original = { ...card, design };
    const url = new URL(cardLink(original, 'https://example.com/cards?source=home#test'));
    expect(url.pathname).toBe('/c/' + design + '/');
    expect(url.search).toBe('');
    expect(url.hash).toMatch(/^#card=2\.[\w-]+$/);
    expect(readCard(url.hash)).toEqual(original);
  });

  it('opens previously issued v1 links with the original text and cover', () => {
    const old = Buffer.from(JSON.stringify(card)).toString('base64url');
    expect(readCard('#card=1.' + old)).toEqual(card);
  });

  it.each(designs)('bounds the largest mobile share link for %s and rejects a truncated letter', (design) => {
    const longest = {
      ...card,
      design,
      sender: '나'.repeat(12),
      recipient: '너'.repeat(12),
      message: '복'.repeat(120),
    };
    const url = new URL(cardLink(longest, 'https://saehae-post.observantsun5.chatgpt.site'));
    expect(url.href.length).toBeLessThanOrEqual(465);
    expect(readCard(url.hash)).toEqual(longest);
    expect(readCard(url.hash.slice(0, -1))).toBeNull();
    expect(readCard(url.hash + 'AA')).toBeNull();
  });

  it('preserves emoji pairs and line breaks at the field boundaries', () => {
    const emoji = { ...card, sender: '🐏'.repeat(6), recipient: '🌅', message: '🌟\n새해 복 많이 받아!' };
    expect(readCard(new URL(cardLink(emoji, 'https://example.com')).hash)).toEqual(emoji);
  });

  it('keeps names optional and preserves line breaks inside a greeting', () => {
    expect(
      cardSchema.parse({ ...card, sender: '', recipient: ' ', message: ' 안녕\r\n\r\n  친구야 ' }),
    ).toEqual({
      ...card,
      sender: '',
      recipient: '',
      message: '안녕\n\n  친구야',
    });
    for (const greeting of greetings) {
      expect(cardSchema.parse({ ...card, message: greeting.message }).message).toBe(greeting.message);
    }
  });

  it.each([
    { design: 'unknown' },
    { message: '  \n ' },
    { message: '가'.repeat(121) },
    { message: Array(9).fill('줄').join('\n') },
    { sender: '가'.repeat(13) },
    { recipient: '누\n구' },
    { sender: '\u0000' },
    { message: '\ud800' },
    { redirect: 'https://example.com' },
  ])('rejects invalid card fields before displaying a link with %o', (invalid) => {
    const payload = Buffer.from(JSON.stringify({ ...card, ...invalid })).toString('base64url');
    expect(readCard('#card=1.' + payload)).toBeNull();
  });

  it.each(['', '#card=2.e30', '#card=1.', '#card=1.A', '#card=1._w', '#card=1.eA', '#card=1.?'])(
    'treats malformed links as unreadable (%s)',
    (hash) => expect(readCard(hash)).toBeNull(),
  );

  it('bounds decoding even when extra JSON whitespace would otherwise be valid', () => {
    const payload = Buffer.from(' '.repeat(1024) + JSON.stringify(card)).toString('base64url');
    expect(readCard('#card=1.' + payload)).toBeNull();
  });
});
