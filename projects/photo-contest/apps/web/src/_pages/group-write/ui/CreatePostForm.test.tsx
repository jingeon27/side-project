import { StrictMode } from 'react';

import { ApolloClient, ApolloLink, InMemoryCache } from '@apollo/client';
import { ApolloProvider } from '@apollo/client/react';
import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import dayjs from 'dayjs';
import { EMPTY, of, Subject, type Observable } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { toast } from '@/shared/model/toast';

import { CreatePostForm } from './CreatePostForm';
import { PostMediaPreview } from './fields/media/PostMediaPreview';

const TICKET = {
  __typename: 'PostUploadTicket',
  id: 'upload-1',
  url: 'https://storage.test/upload',
  fields: [{ __typename: 'UploadFormField', name: 'key', value: 'media/upload-1.png' }],
  expiresAt: '2026-10-22T00:15:00.000Z',
} as const;

const createUrl = vi.fn<(file: Blob) => string>();
const revokeUrl = vi.fn<(url: string) => void>();
const pause = vi.fn();
const photo = (name = 'moment.png') => new File(['photo'], name, { type: 'image/png' });
const video = () => new File(['video'], 'clip.mp4', { type: 'video/mp4' });

/**
 * 게시물 파일의 저장소 전송(진행률을 받는 XHR) 대역. status를 주면 보낸 직후 그 상태로 응답하고,
 * 주지 않으면 끊길 때까지 응답하지 않는다.
 */
function stubStorage(status?: number) {
  const requests: StorageRequest[] = [];
  class StorageRequest extends EventTarget {
    readonly upload = new EventTarget();
    status = 0;
    withCredentials = true;
    readonly open = vi.fn();
    readonly abort = vi.fn(() => this.finish('abort'));
    readonly send = vi.fn(() => {
      requests.push(this);
      if (status === undefined) return;
      queueMicrotask(() => {
        this.status = status;
        this.finish('load');
      });
    });
    finish(type: 'load' | 'abort') {
      this.dispatchEvent(new Event(type));
      this.dispatchEvent(new Event('loadend'));
    }
  }
  vi.stubGlobal('XMLHttpRequest', StorageRequest);
  return requests;
}

beforeEach(() => {
  createUrl.mockReset().mockImplementation(() => `blob:preview-${createUrl.mock.calls.length}`);
  revokeUrl.mockReset();
  pause.mockReset();
  vi.stubGlobal(
    'URL',
    class extends URL {
      static override createObjectURL = createUrl;
      static override revokeObjectURL = revokeUrl;
    },
  );
  vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(pause);
});

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
});

async function openForm() {
  const user = userEvent.setup({ applyAccept: false });
  const client = new ApolloClient({ cache: new InMemoryCache(), link: ApolloLink.empty() });
  const view = render(
    <StrictMode>
      <ApolloProvider client={client}>
        <CreatePostForm groupId="gallery" onCreated={() => {}} />
      </ApolloProvider>
    </StrictMode>,
  );
  await screen.findByRole('form', { name: '그룹에 글쓰기' });
  expect(screen.getByLabelText('첨부 링크', { exact: false })).not.toBeRequired();
  return { user, ...view, input: screen.getByLabelText('사진 또는 동영상 선택') };
}

describe('선택한 게시물 파일 미리보기', () => {
  it('사진·동영상으로 바꾸고 제거하면 미리보기와 폼 값이 함께 바뀌어야 한다', async () => {
    const { user, input } = await openForm();
    const first = photo();
    await user.upload(input, first);
    expect(await screen.findByRole('img', { name: '선택한 사진 미리보기' })).toHaveAttribute(
      'src',
      'blob:preview-1',
    );
    expect(createUrl).toHaveBeenCalledWith(first);
    await user.upload(input, video());
    const player = await screen.findByLabelText('선택한 동영상 미리보기');
    expect(player).toHaveAttribute('src', 'blob:preview-2');
    expect(player).toHaveAttribute('controls');
    expect(revokeUrl).toHaveBeenCalledWith('blob:preview-1');
    await user.upload(input, photo('other.png'));
    expect(await screen.findByRole('img', { name: '선택한 사진 미리보기' })).toHaveAttribute(
      'src',
      'blob:preview-3',
    );
    expect(pause).toHaveBeenCalled();
    expect(revokeUrl).toHaveBeenCalledWith('blob:preview-2');
    await user.click(screen.getByRole('button', { name: '선택한 파일 제거' }));
    expect(await screen.findByText('사진이나 동영상, 링크를 하나 이상 첨부해 주세요.')).toBeVisible();
    expect(screen.queryByRole('figure', { name: '선택한 파일 미리보기' })).not.toBeInTheDocument();
    expect(revokeUrl).toHaveBeenCalledWith('blob:preview-3');
  });

  it('선택 취소는 기존 파일을 유지하고 같은 파일도 다시 선택하며 닫으면 정리해야 한다', async () => {
    const { user, input, unmount } = await openForm();
    const file = photo();
    await user.upload(input, file);
    const image = await screen.findByRole('img', { name: '선택한 사진 미리보기' });
    fireEvent.change(input, { target: { files: [] } });
    expect(image).toHaveAttribute('src', 'blob:preview-1');
    expect(revokeUrl).not.toHaveBeenCalled();
    // 브라우저는 같은 파일을 다시 골라도 새 File 객체를 준다.
    await user.upload(input, photo());
    await waitFor(() =>
      expect(screen.getByRole('img', { name: '선택한 사진 미리보기' })).toHaveAttribute(
        'src',
        'blob:preview-2',
      ),
    );
    expect(revokeUrl).toHaveBeenCalledWith('blob:preview-1');
    unmount();
    await waitFor(() =>
      expect(screen.queryByRole('form', { name: '그룹에 글쓰기' })).not.toBeInTheDocument(),
    );
    expect(revokeUrl).toHaveBeenCalledWith('blob:preview-2');
    await openForm();
    expect(screen.queryByRole('figure', { name: '선택한 파일 미리보기' })).not.toBeInTheDocument();
  });

  it('지원하지 않는 형식과 큰 파일은 선택 즉시 알리고 미리보기를 만들지 않아야 한다', async () => {
    const { user, input } = await openForm();
    await user.upload(input, new File(['text'], 'note.txt', { type: 'text/plain' }));
    expect(await screen.findByText('사진이나 MP4, WebM 형식의 동영상을 선택해 주세요.')).toBeVisible();
    expect(createUrl).not.toHaveBeenCalled();
    const large = photo();
    Object.defineProperty(large, 'size', { value: 100 * 1024 * 1024 + 1 });
    await user.upload(input, large);
    expect(await screen.findByText('100MB 이하로 선택해 주세요.')).toBeVisible();
    expect(createUrl).not.toHaveBeenCalled();
    await user.upload(input, photo());
    expect(await screen.findByRole('img', { name: '선택한 사진 미리보기' })).toBeVisible();
    await waitFor(() => expect(input).toHaveAttribute('aria-invalid', 'false'));
  });

  it('디코드 실패를 알리고 새 파일을 선택하면 실패한 미리보기를 교체해야 한다', async () => {
    const view = render(
      <PostMediaPreview file={photo()} src="blob:first" onReplace={() => {}} onRemove={() => {}} />,
    );
    fireEvent.error(await screen.findByRole('img', { name: '선택한 사진 미리보기' }));
    expect(await screen.findByText(/미리보기를 열 수 없어요/)).toBeVisible();
    view.rerender(
      <PostMediaPreview
        key="next"
        file={video()}
        src="blob:second"
        onReplace={() => {}}
        onRemove={() => {}}
      />,
    );
    const player = await screen.findByLabelText('선택한 동영상 미리보기');
    fireEvent.loadedData(player);
    expect(screen.queryByText(/미리보기를 열 수 없어요/)).not.toBeInTheDocument();
    expect(screen.queryByText('미리보기 불러오는 중')).not.toBeInTheDocument();
    view.unmount();
    expect(pause).toHaveBeenCalled();
  });

  it('StrictMode에서 빠르게 파일을 바꿔도 표시 중인 주소를 유지하고 모두 정리해야 한다', async () => {
    const { input, unmount } = await openForm();
    act(() => {
      fireEvent.change(input, { target: { files: [photo('first.png')] } });
      fireEvent.change(input, { target: { files: [photo('second.png')] } });
    });
    const image = await screen.findByRole('img', { name: '선택한 사진 미리보기' });
    const activeUrl = image.getAttribute('src');
    expect(activeUrl).toMatch(/^blob:/);
    expect(revokeUrl).not.toHaveBeenCalledWith(activeUrl);
    unmount();
    await waitFor(() =>
      expect(screen.queryByRole('form', { name: '그룹에 글쓰기' })).not.toBeInTheDocument(),
    );
    for (const result of createUrl.mock.results) expect(revokeUrl).toHaveBeenCalledWith(result.value);
  });
});

/**
 * 게시 단계까지 채운 폼. 업로드 요청은 티켓을, 업로드 완료는 completeUpload를 응답으로 주고
 * 모든 연산 이름을 operationNames에 기록한다.
 */
async function fillUploadForm({
  completeUpload = EMPTY,
}: { completeUpload?: Observable<ApolloLink.Result> } = {}) {
  const user = userEvent.setup({ applyAccept: false });
  const operationNames: string[] = [];
  const uploadRequests: Record<string, unknown>[] = [];
  const client = new ApolloClient({
    cache: new InMemoryCache(),
    link: new ApolloLink((operation) => {
      operationNames.push(operation.operationName ?? '');
      if (operation.operationName === 'RequestPostUpload') {
        uploadRequests.push(operation.variables);
        return of({ data: { requestPostUpload: TICKET } });
      }
      if (operation.operationName === 'CompletePostUpload') return completeUpload;
      return EMPTY;
    }),
  });
  const view = render(
    <ApolloProvider client={client}>
      <CreatePostForm groupId="gallery" onCreated={() => {}} />
    </ApolloProvider>,
  );
  await screen.findByRole('form', { name: '그룹에 글쓰기' });
  expect(screen.getByLabelText('첨부 링크', { exact: false })).not.toBeRequired();
  await user.upload(screen.getByLabelText('사진 또는 동영상 선택'), photo());
  await user.type(screen.getByLabelText('제목', { exact: false }), '웃긴 순간');
  await user.click(screen.getByRole('checkbox', { name: /공유할 권리/ }));
  return { user, client, operationNames, uploadRequests, ...view };
}

describe('게시물 업로드 티켓', () => {
  it('서명된 업로드 정책을 Apollo 캐시에 남기지 않아야 한다', async () => {
    stubStorage(403);
    const { user, client } = await fillUploadForm();
    await user.click(screen.getByRole('button', { name: '게시물 올리기' }));
    expect(
      await screen.findByText('파일을 올리지 못했어요. 연결을 확인하고 다시 시도해 주세요.'),
    ).toBeVisible();
    const cached = JSON.stringify(client.extract());
    expect(cached).not.toContain('PostUploadTicket');
    expect(cached).not.toContain(TICKET.url);
  });

  it('브라우저가 잰 사진 크기를 화면 틀 비율용으로 함께 보내야 한다', async () => {
    vi.stubGlobal(
      'createImageBitmap',
      vi.fn(async () => ({ width: 1200, height: 900, close: () => {} })),
    );
    // jsdom에는 canvas가 없어 다시 그리지 못하고, 디코드한 크기를 지닌 원본으로 보낸다.
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(null);
    stubStorage(403);
    const { user, uploadRequests } = await fillUploadForm();
    await user.click(screen.getByRole('button', { name: '게시물 올리기' }));
    await waitFor(() => expect(uploadRequests).toHaveLength(1));
    expect(uploadRequests[0]).toMatchObject({ groupId: 'gallery', width: 1200, height: 900 });
  });

  it('잴 수 없었던 사진은 크기 없이 올려야 한다', async () => {
    stubStorage(403);
    const { user, uploadRequests } = await fillUploadForm();
    await user.click(screen.getByRole('button', { name: '게시물 올리기' }));
    await waitFor(() => expect(uploadRequests).toHaveLength(1));
    expect(uploadRequests[0]).not.toHaveProperty('width');
    expect(uploadRequests[0]).not.toHaveProperty('height');
  });
});

describe('업로드 중 글쓰기 페이지 떠나기', () => {
  it('저장소로 올리는 중에 닫으면 전송을 끊고 게시하지 않은 사실을 알려야 한다', async () => {
    const info = vi.spyOn(toast, 'info');
    const requests = stubStorage();
    const { user, operationNames, unmount } = await fillUploadForm();
    await user.click(screen.getByRole('button', { name: '게시물 올리기' }));
    await waitFor(() => expect(requests).toHaveLength(1));

    unmount();

    await waitFor(() =>
      expect(screen.queryByRole('form', { name: '그룹에 글쓰기' })).not.toBeInTheDocument(),
    );
    await waitFor(() => expect(info).toHaveBeenCalledWith('게시물을 올리지 않았어요', expect.anything()));
    expect(requests[0]?.abort).toHaveBeenCalledOnce();
    expect(operationNames).not.toContain('CompletePostUpload');
    expect(operationNames).not.toContain('CreatePost');
  });

  it('업로드를 마친 뒤 게시 전에 닫았으면 게시물을 만들지 않아야 한다', async () => {
    const info = vi.spyOn(toast, 'info');
    stubStorage(204);
    const completeUpload = new Subject<ApolloLink.Result>();
    const { user, operationNames, unmount } = await fillUploadForm({ completeUpload });
    await user.click(screen.getByRole('button', { name: '게시물 올리기' }));
    await waitFor(() => expect(operationNames).toContain('CompletePostUpload'));

    unmount();
    await waitFor(() =>
      expect(screen.queryByRole('form', { name: '그룹에 글쓰기' })).not.toBeInTheDocument(),
    );
    act(() => {
      completeUpload.next({
        data: {
          completePostUpload: {
            __typename: 'PostUploadResult',
            id: TICKET.id,
            kind: 'PHOTO',
            contentType: 'image/png',
            byteSize: 5,
          },
        },
      });
      completeUpload.complete();
    });

    await waitFor(() => expect(info).toHaveBeenCalledWith('게시물을 올리지 않았어요', expect.anything()));
    expect(operationNames).not.toContain('CreatePost');
  });
});

describe('올려 둔 파일로 다시 게시하기', () => {
  it('서버가 받아 주는 동안은 올린 파일을 다시 쓰고, 기한이 지나면 새로 올린다', async () => {
    vi.useFakeTimers({ toFake: ['Date'], now: dayjs('2026-12-01T00:00:00.000Z').toDate() });
    try {
      stubStorage(204);
      const { user, operationNames } = await fillUploadForm({
        completeUpload: of({
          data: {
            completePostUpload: {
              __typename: 'PostUploadResult',
              id: TICKET.id,
              kind: 'PHOTO',
              contentType: 'image/png',
              byteSize: 5,
            },
          },
        }),
      });
      const submit = screen.getByRole('button', { name: '게시물 올리기' });
      const retry = async (attempt: number) => {
        await user.click(submit);
        // 게시 응답이 없는 대역이라 매번 실패하고 입력과 올린 파일은 그대로 남는다.
        await waitFor(() =>
          expect(operationNames.filter((name) => name === 'CreatePost')).toHaveLength(attempt),
        );
        await waitFor(() => expect(submit).not.toHaveAttribute('aria-busy'));
      };
      await retry(1);
      vi.setSystemTime(dayjs('2026-12-01T00:50:00.000Z').toDate());
      await retry(2);
      expect(operationNames.filter((name) => name === 'RequestPostUpload')).toHaveLength(1);
      vi.setSystemTime(dayjs('2026-12-01T01:01:00.000Z').toDate());
      await retry(3);
      expect(operationNames.filter((name) => name === 'RequestPostUpload')).toHaveLength(2);
    } finally {
      vi.useRealTimers();
    }
  });
});
