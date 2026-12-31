import type { TDesign } from '../card';

export const covers = {
  sheep: '새해 복 많이 받으세요',
  blossom: '꽃길만 걸으세요',
  pouch: '행운이 가득한 한 해 되세요',
  sunrise: '힘차게 날아오르길',
  crane: '늘 평안하고 행복하세요',
} satisfies Record<TDesign, string>;

export function Cover({ design, featured = false }: { design: TDesign; featured?: boolean }) {
  return (
    <img
      className="ny-cover"
      alt={covers[design]}
      src={'/images/new-year/' + design + '.webp'}
      width={1122}
      height={1402}
      draggable={false}
      loading="eager"
      fetchPriority={featured ? 'high' : 'auto'}
    />
  );
}
