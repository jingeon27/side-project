import { useSyncExternalStore, type ComponentType } from 'react';

import { zodResolver } from '@hookform/resolvers/zod';
import { FormProvider, useForm } from 'react-hook-form';

import { draftSchema, type TDesign, type TDraft } from './card';
import { GalleryPage } from './gallery/GalleryPage';
import { locationDetails, subscribe, type TStep } from './navigation';
import { PreviewPage } from './preview/PreviewPage';
import { ReceivedPage } from './received/ReceivedPage';
import { WritePage } from './write/WritePage';

const pages = {
  gallery: GalleryPage,
  write: WritePage,
  preview: PreviewPage,
} satisfies Record<TStep, ComponentType<{ design: TDesign }>>;

function Screen() {
  const href = useSyncExternalStore(subscribe, () => window.location.href);
  const { design, step, fragment } = locationDetails(href);
  if (fragment) return <ReceivedPage key={fragment} fragment={fragment} />;
  const Page = pages[step];
  return <Page design={design} />;
}

export function PostOffice() {
  const form = useForm<TDraft>({
    defaultValues: { recipient: '', sender: '', message: '' },
    resolver: zodResolver(draftSchema),
  });
  return (
    <FormProvider {...form}>
      <div className="ny-office">
        <Screen />
      </div>
    </FormProvider>
  );
}
