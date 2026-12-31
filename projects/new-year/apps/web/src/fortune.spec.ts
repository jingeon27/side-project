import { afterEach, describe, expect, it, vi } from 'vitest';

import { cardSchema } from './card';
import { drawFortune } from './fortune';

afterEach(() => {
  vi.restoreAllMocks();
});

describe('New Year fortune pouch', () => {
  it('draws different fortunes at either end of the random range', () => {
    vi.spyOn(Math, 'random')
      .mockReturnValueOnce(0)
      .mockReturnValueOnce(1 - Number.EPSILON);
    expect(drawFortune().title).not.toBe(drawFortune().title);
  });

  it('offers distinct activities and short wishes ready to send as cards', () => {
    const random = vi.spyOn(Math, 'random');
    const drawn = Array.from({ length: 100 }, (_, index) => {
      random.mockReturnValueOnce(index / 100);
      return drawFortune();
    });
    const fortunes = new Map(drawn.map((fortune) => [fortune.title, fortune]));
    expect(fortunes.size).toBeGreaterThanOrEqual(8);
    expect(new Set(drawn.map((fortune) => fortune.mission)).size).toBe(fortunes.size);
    expect(new Set(drawn.map((fortune) => fortune.wish)).size).toBe(fortunes.size);
    for (const { title, wish, mission } of fortunes.values()) {
      expect(title.trim()).not.toBe('');
      expect(mission.trim()).not.toBe('');
      expect(wish.length).toBeLessThan(60);
      const card = { design: 'pouch', recipient: '', sender: '', message: wish };
      expect(cardSchema.parse(card)).toEqual(card);
    }
  });
});
