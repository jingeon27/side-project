import { designs, type TDesign } from '../card';
import { covers } from '../ui/Cover';

export function Dots({ design, onSelect }: { design: TDesign; onSelect: (design: TDesign) => void }) {
  return (
    <div className="ny-dots">
      <span className="sr" aria-live="polite">
        {designs.indexOf(design) + 1} / {designs.length} {covers[design]}
      </span>
      {designs.map((item, i) => (
        <button
          key={item}
          aria-label={i + 1 + '번 카드 ' + covers[item]}
          aria-pressed={item === design}
          onClick={() => onSelect(item)}
        />
      ))}
    </div>
  );
}
