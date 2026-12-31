import type { ComponentProps } from 'react';

import { useFormContext } from 'react-hook-form';

import { measure } from '../analytics';
import { designs, type TDraft } from '../card';
import { navigate } from '../navigation';

export function RestartButton(props: Omit<ComponentProps<'button'>, 'type' | 'onClick'>) {
  const { reset } = useFormContext<TDraft>();
  const handleRestart = () => {
    measure('restart');
    reset();
    navigate('gallery', designs[0]);
  };
  return <button {...props} type="button" onClick={handleRestart} />;
}
