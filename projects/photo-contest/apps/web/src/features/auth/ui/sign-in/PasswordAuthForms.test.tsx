import { ApolloClient, ApolloLink, InMemoryCache } from '@apollo/client';
import { ApolloProvider } from '@apollo/client/react';
import { act, render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { overlay, OverlayProvider } from 'overlay-kit';
import { of } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { navigateDocument } from '@/shared/lib/document-navigation.helper';

import { PasswordAuthForms } from './PasswordAuthForms';

vi.mock('@/shared/lib/document-navigation.helper', () => ({ navigateDocument: vi.fn() }));
vi.mock('@/shared/model/analytics', async (importOriginal) => ({
  ...(await importOriginal<typeof import('@/shared/model/analytics')>()),
  trackEvent: vi.fn(),
  flushAnalytics: vi.fn(async () => undefined),
}));

async function submitLogin({ leavesAnonymous }: { leavesAnonymous: boolean }) {
  const user = userEvent.setup();
  const operations: string[] = [];
  const client = new ApolloClient({
    cache: new InMemoryCache(),
    link: new ApolloLink((operation) => {
      operations.push(operation.operationName ?? '');
      return of({
        data: {
          loginWithPassword: {
            __typename: 'User',
            id: 'member',
            nickname: '회원',
            avatar: null,
            isAnonymous: false,
            needsOnboarding: false,
          },
        },
      });
    }),
  });
  render(
    <ApolloProvider client={client}>
      <OverlayProvider>
        <PasswordAuthForms nextPath="/me" leavesAnonymous={leavesAnonymous} />
      </OverlayProvider>
    </ApolloProvider>,
  );
  await user.type(screen.getByRole('textbox', { name: /^아이디/ }), 'member_1');
  await user.type(screen.getByLabelText(/^비밀번호/), 'star2026');
  await user.click(screen.getByRole('button', { name: '아이디로 로그인' }));
  return { user, operations };
}

beforeEach(() => vi.clearAllMocks());
afterEach(() => {
  act(() => overlay.unmountAll());
});

describe('익명 프로필을 쓰는 중의 로그인', () => {
  it('익명 기록을 잃는다고 알리고 취소하면 로그인하지 않는다', async () => {
    const { user, operations } = await submitLogin({ leavesAnonymous: true });
    const dialog = await screen.findByRole('alertdialog', { name: '익명 프로필을 두고 로그인할까요?' });
    expect(dialog).toHaveAccessibleDescription(/익명 프로필과 기록에 다시 접근할 수 없어요/);
    await user.click(screen.getByRole('button', { name: '취소' }));
    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(operations).toEqual([]);
    expect(navigateDocument).not.toHaveBeenCalled();
    expect(screen.getByRole('textbox', { name: /^아이디/ })).toHaveValue('member_1');
  });

  it('확인하면 로그인하고 원래 화면으로 돌아간다', async () => {
    const { user, operations } = await submitLogin({ leavesAnonymous: true });
    await user.click(await screen.findByRole('button', { name: '로그인하기' }));
    await waitFor(() => expect(navigateDocument).toHaveBeenCalledWith('/me'));
    expect(operations).toEqual(['LoginWithPassword']);
  });

  it('잃을 익명 프로필이 없으면 묻지 않는다', async () => {
    const { operations } = await submitLogin({ leavesAnonymous: false });
    await waitFor(() => expect(navigateDocument).toHaveBeenCalledWith('/me'));
    expect(operations).toEqual(['LoginWithPassword']);
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
  });
});
