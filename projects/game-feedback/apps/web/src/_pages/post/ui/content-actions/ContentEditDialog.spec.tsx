import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';

import { confirmNavigation, NavigationGuardProvider } from '@/shared/navigation';

import { answerFormSchema } from '../../model/content.schema';
import { ContentEditDialog } from './ContentEditDialog';

async function renderDialog(save = vi.fn().mockResolvedValue({ ok: true })) {
  const onOpenChange = vi.fn();
  render(
    <QueryClientProvider client={new QueryClient()}>
      <NavigationGuardProvider>
        <ContentEditDialog
          open
          onOpenChange={onOpenChange}
          title="피드백 수정"
          id="answer-1"
          body="처음에 남긴 자세한 피드백"
          schema={answerFormSchema}
          options={{ mutationFn: save }}
        />
      </NavigationGuardProvider>
    </QueryClientProvider>,
  );
  await screen.findByRole('dialog', { name: '피드백 수정' });
  return { onOpenChange, input: screen.getByRole<HTMLTextAreaElement>('textbox', { name: '수정 내용' }) };
}

describe('피드백과 댓글 수정 시트의 초안 보호', () => {
  it('고친 내용이 없으면 묻지 않고 닫는다', async () => {
    const confirm = vi.spyOn(window, 'confirm');
    const { onOpenChange } = await renderDialog();
    await userEvent.setup().keyboard('{Escape}');
    expect(onOpenChange).toHaveBeenLastCalledWith(false);
    expect(confirm).not.toHaveBeenCalled();
  });

  it('고친 내용은 Escape로 버리지 않고 취소를 확인한 뒤에만 닫는다', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    const { onOpenChange, input } = await renderDialog();
    fireEvent.change(input, { target: { value: '한참 고쳐 쓴 자세한 피드백' } });
    await userEvent.setup().keyboard('{Escape}');
    fireEvent.click(screen.getByRole('button', { name: '취소' }));
    expect(confirm).toHaveBeenCalledOnce();
    expect(confirmNavigation()).toBe(false);
    expect(onOpenChange).not.toHaveBeenCalled();
    expect(input.value).toBe('한참 고쳐 쓴 자세한 피드백');
    confirm.mockReturnValue(true);
    fireEvent.click(screen.getByRole('button', { name: '취소' }));
    expect(onOpenChange).toHaveBeenCalledExactlyOnceWith(false);
  });

  it('저장하는 동안 입력을 막고 저장한 뒤에는 이탈을 묻지 않는다', async () => {
    const confirm = vi.spyOn(window, 'confirm');
    const saving = Promise.withResolvers<{ ok: boolean }>();
    const { onOpenChange, input } = await renderDialog(vi.fn(() => saving.promise));
    fireEvent.change(input, { target: { value: '한참 고쳐 쓴 자세한 피드백' } });
    fireEvent.click(screen.getByRole('button', { name: '수정 완료' }));
    await waitFor(() => expect(input.readOnly).toBe(true));
    await act(async () => saving.resolve({ ok: true }));
    await waitFor(() => expect(onOpenChange).toHaveBeenCalledExactlyOnceWith(false));
    expect(confirmNavigation()).toBe(true);
    expect(confirm).not.toHaveBeenCalled();
  });
});
