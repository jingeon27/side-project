import { focusManager, QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';

import type { GameProfile } from '@/shared/api';

import { GameAccountCard } from './GameAccountCard';

const { fetchProfile } = vi.hoisted(() => ({ fetchProfile: vi.fn() }));
vi.mock('@/features/game-profile/api/game-profile.api', async (importOriginal) => ({
  ...(await importOriginal<object>()),
  fetchGameProfile: fetchProfile,
}));

const profile: GameProfile = {
  playerTag: '#QLLLPR89G',
  name: '게임 연결 회원',
  trophies: 9000,
  bestTrophies: 9000,
  arena: '전설 아레나',
  clan: null,
  deck: [],
  verification: 'UNVERIFIED',
  source: 'DEMO',
  fetchedAt: '2026-10-25T00:00:00.000Z',
};

afterEach(() => focusManager.setFocused(undefined));

it('looks the account up once on opening and again only on request, not on every return to the tab', async () => {
  fetchProfile.mockResolvedValue(profile);
  render(
    <QueryClientProvider client={new QueryClient()}>
      <GameAccountCard profile={profile} />
    </QueryClientProvider>,
  );
  const refresh = screen.getByRole('button', { name: '게임 연결 회원 게임 정보 새로고침' });
  await waitFor(() => expect(fetchProfile).toHaveBeenCalledOnce());
  await waitFor(() => expect(refresh.getAttribute('aria-busy')).not.toBe('true'));
  await act(async () => {
    focusManager.setFocused(false);
    focusManager.setFocused(true);
  });
  expect(fetchProfile).toHaveBeenCalledOnce();
  fireEvent.click(refresh);
  await waitFor(() => expect(fetchProfile).toHaveBeenCalledTimes(2));
});
