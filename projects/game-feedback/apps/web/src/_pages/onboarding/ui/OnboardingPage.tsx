'use client';

import { useEffect } from 'react';
import Image from 'next/image';
import { useRouter } from 'next/navigation';

import { useMutation, useQueryClient, useSuspenseQuery } from '@tanstack/react-query';

import { appRoutes } from '@game-feedback/bridge';

import { completeOnboardingMutationOptions, sessionOptions } from '@/features/auth';
import { isTransientError } from '@/shared/api';
import { useI18n } from '@/shared/i18n';
import { LoadingState, useNotify } from '@/shared/ui';

import type { TAccountSetupValues } from '../model/account-setup.schema';
import { AccountSetupForm } from './account-setup/AccountSetupForm';

export function OnboardingPage({ locale, returnTo }: { locale: string; returnTo: string }) {
  const client = useQueryClient();
  const notify = useNotify();
  const { t } = useI18n();
  const router = useRouter();
  const {
    data: session,
    isFetching,
    error,
  } = useSuspenseQuery({
    ...sessionOptions(),
    refetchOnMount: 'always',
  });
  const onboarding = useMutation(
    completeOnboardingMutationOptions(client, () => notify(t('반가워요! 함께 플레이를 나눠봐요.'))),
  );
  useEffect(() => {
    if (isFetching || error || session.needsOnboarding) return;
    router.replace(session.user ? returnTo : appRoutes.login(locale, returnTo));
  }, [isFetching, error, session.needsOnboarding, session.user, router, locale, returnTo]);
  const handleSubmit = async ({ nickname, playerTag }: TAccountSetupValues) => {
    try {
      await onboarding.mutateAsync({
        nickname,
        acceptedTerms: true,
        ageConfirmed: true,
        ...(playerTag ? { playerTag } : {}),
      });
      router.replace(returnTo);
    } catch {
      // mutation 오류는 폼에 표시하고 닉네임과 동의 초안을 유지한다.
    }
  };
  // 일시적인 재조회 실패는 입력한 닉네임과 동의를 남긴다.
  if (error && !isFetching && !isTransientError(error)) throw error;
  return (
    <section className="onboarding-page" lang={locale} aria-labelledby="onboarding-title">
      {isFetching && <LoadingState />}
      <div className="onboarding-body" hidden={isFetching || !session.needsOnboarding}>
        <AccountSetupForm
          submitLabel={t('가입 완료하기')}
          pending={onboarding.isPending || isFetching}
          error={onboarding.error ? t(onboarding.error.message) : undefined}
          onSubmit={handleSubmit}
        >
          <div className="login-page-heading">
            <p className="login-service-name">
              <Image src="/icon.svg" alt="" aria-hidden width={28} height={28} unoptimized />
              {t('Game Mate')}
            </p>
            <h1 id="onboarding-title">{t('회원가입')}</h1>
            <p>{t('사용할 닉네임을 정하고 필수 항목에 동의해 주세요.')}</p>
          </div>
        </AccountSetupForm>
      </div>
    </section>
  );
}
