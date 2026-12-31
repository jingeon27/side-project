import { useFormContext } from 'react-hook-form';

import { nameLimit, type TDraft } from '../card';

interface INameFieldProps {
  name: 'recipient' | 'sender';
  label: string;
  placeholder: string;
}

export function NameField({ name, label, placeholder }: INameFieldProps) {
  const {
    register,
    formState: { errors },
  } = useFormContext<TDraft>();
  const error = errors[name];
  return (
    <>
      <label>
        {label} <small>선택</small>
        <input {...register(name)} maxLength={nameLimit} aria-invalid={!!error} placeholder={placeholder} />
      </label>
      {error && <p role="alert">{error.message}</p>}
    </>
  );
}
