'use client';

import { useMutation } from '@apollo/client/react';
import { overlay } from 'overlay-kit';

import { Tabs, TabsContent, TabsList, TabsTrigger } from '@side/design-system';

import { LoginWithPasswordDocument, RegisterWithPasswordDocument } from '@/shared/api/generated';
import { ANALYTICS_EVENT, trackEvent } from '@/shared/model/analytics';
import { useBridge } from '@/shared/model/bridge';
import { getErrorMessage } from '@/shared/model/error';
import { useZodForm } from '@/shared/model/form';
import { Button } from '@/shared/ui/@core/button';
import { ConfirmDialog } from '@/shared/ui/@core/confirm-dialog';
import { TextField } from '@/shared/ui/@core/text-field';

import { completeLogin } from '../../lib/complete-login.helper';
import { passwordLoginSchema, passwordRegisterSchema } from '../../model/login.schema';

/** 가입하면 익명 프로필을 이어 가지만, 기존 계정으로 로그인하면 익명 프로필에 다시 들어갈 방법이 없다. */
const confirmLeavingAnonymousProfile = () =>
  overlay.openAsync<boolean>(({ isOpen, close, unmount }) => (
    <ConfirmDialog
      isOpen={isOpen}
      onClose={() => close(false)}
      unmount={unmount}
      title="익명 프로필을 두고 로그인할까요?"
      description="로그인하면 지금 쓰는 익명 프로필과 기록에 다시 접근할 수 없어요. 기록을 계속 이어가려면 회원가입해 주세요."
      confirmLabel="로그인하기"
      onConfirm={() => close(true)}
    />
  ));

function PasswordLoginForm({ nextPath, leavesAnonymous }: { nextPath: string; leavesAnonymous: boolean }) {
  const bridge = useBridge();
  const form = useZodForm(passwordLoginSchema, { defaultValues: { loginId: '', password: '' } });
  const [login] = useMutation(LoginWithPasswordDocument, { context: { errorToast: false } });
  return (
    <form
      className="flex flex-col gap-3"
      noValidate
      onSubmit={form.handleSubmit(async (values) => {
        form.clearErrors('root');
        if (leavesAnonymous && !(await confirmLeavingAnonymousProfile())) return;
        trackEvent(ANALYTICS_EVENT.LoginStarted, { provider: 'password' });
        try {
          await login({ variables: values });
          completeLogin(bridge, 'password', nextPath);
        } catch (error) {
          form.setError('root', {
            message: getErrorMessage(error, '로그인하지 못했어요. 다시 시도해 주세요.'),
          });
        }
      })}
    >
      <TextField
        required
        label="아이디"
        autoComplete="username"
        autoCapitalize="none"
        spellCheck={false}
        maxLength={24}
        error={form.formState.errors.loginId?.message}
        {...form.register('loginId')}
      />
      <TextField
        required
        label="비밀번호"
        type="password"
        autoComplete="current-password"
        maxLength={128}
        error={form.formState.errors.password?.message}
        {...form.register('password')}
      />
      {form.formState.errors.root ? (
        <p role="alert" className="text-body text-danger">
          {form.formState.errors.root.message}
        </p>
      ) : null}
      <Button type="submit" fullWidth loading={form.formState.isSubmitting}>
        아이디로 로그인
      </Button>
    </form>
  );
}

function PasswordRegisterForm({ nextPath }: { nextPath: string }) {
  const bridge = useBridge();
  const form = useZodForm(passwordRegisterSchema, {
    defaultValues: { loginId: '', password: '', nickname: '' },
  });
  const [register] = useMutation(RegisterWithPasswordDocument, { context: { errorToast: false } });
  return (
    <form
      className="flex flex-col gap-3"
      noValidate
      onSubmit={form.handleSubmit(async (values) => {
        form.clearErrors('root');
        try {
          await register({ variables: values });
          completeLogin(bridge, 'password', nextPath);
        } catch (error) {
          form.setError('root', {
            message: getErrorMessage(error, '가입하지 못했어요. 다시 시도해 주세요.'),
          });
        }
      })}
    >
      <TextField
        required
        label="아이디"
        description="영문, 숫자, 밑줄(_)을 사용해 3~24자로 입력해 주세요. 대소문자는 구분하지 않아요."
        autoComplete="username"
        autoCapitalize="none"
        spellCheck={false}
        maxLength={24}
        error={form.formState.errors.loginId?.message}
        {...form.register('loginId')}
      />
      <TextField
        required
        label="닉네임"
        autoComplete="nickname"
        maxLength={24}
        error={form.formState.errors.nickname?.message}
        {...form.register('nickname')}
      />
      <TextField
        required
        label="비밀번호"
        type="password"
        description="8~128자. 문장처럼 길게 만들어도 좋아요."
        autoComplete="new-password"
        maxLength={128}
        error={form.formState.errors.password?.message}
        {...form.register('password')}
      />
      {form.formState.errors.root ? (
        <p role="alert" className="text-body text-danger">
          {form.formState.errors.root.message}
        </p>
      ) : null}
      <Button type="submit" fullWidth loading={form.formState.isSubmitting}>
        가입하고 시작하기
      </Button>
    </form>
  );
}

export function PasswordAuthForms({
  nextPath,
  defaultTab = 'login',
  leavesAnonymous = false,
}: {
  nextPath: string;
  defaultTab?: 'login' | 'register';
  /** 익명 프로필을 쓰는 중이다. 로그인하면 잃으므로 먼저 확인한다. */
  leavesAnonymous?: boolean;
}) {
  return (
    <Tabs defaultValue={defaultTab} className="gap-4">
      <TabsList variant="line" aria-label="아이디 로그인 방식">
        <TabsTrigger value="login">로그인</TabsTrigger>
        <TabsTrigger value="register">회원가입</TabsTrigger>
      </TabsList>
      <TabsContent value="login">
        <PasswordLoginForm nextPath={nextPath} leavesAnonymous={leavesAnonymous} />
      </TabsContent>
      <TabsContent value="register">
        <PasswordRegisterForm nextPath={nextPath} />
      </TabsContent>
    </Tabs>
  );
}
