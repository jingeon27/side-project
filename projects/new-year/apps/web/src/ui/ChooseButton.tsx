import type { ComponentProps } from 'react';

import { measure } from '../analytics';
import type { TDesign } from '../card';
import { navigate } from '../navigation';

interface IChooseButtonProps extends Omit<ComponentProps<'button'>, 'type' | 'onClick'> {
  design: TDesign;
}

export function ChooseButton({ design, ...props }: IChooseButtonProps) {
  const handleChoose = () => {
    measure('choose', design);
    navigate('gallery', design);
  };
  return <button {...props} type="button" onClick={handleChoose} />;
}
