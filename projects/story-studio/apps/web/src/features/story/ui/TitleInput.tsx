'use client';

import { useState, type ComponentProps } from 'react';

import { Input } from '@side/design-system';

type TProps = Omit<ComponentProps<typeof Input>, 'value' | 'onChange' | 'onBlur'> & {
  value: string;
  onChange: (value: string) => void;
};

// A saved title is never empty. The field may still be emptied to type a new one; leaving it empty
// brings the last title back.
export function TitleInput({ value, onChange, ...props }: TProps) {
  const [emptied, setEmptied] = useState(false);
  return (
    <Input
      {...props}
      value={emptied ? '' : value}
      onChange={(event) => {
        const next = event.target.value;
        setEmptied(!next.trim());
        if (next.trim()) onChange(next);
      }}
      onBlur={() => setEmptied(false)}
    />
  );
}
