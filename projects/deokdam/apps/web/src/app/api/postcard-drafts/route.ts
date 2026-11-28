import { privateJson } from '@/features/account/session';
import { writePostcard } from '@/features/postcard/ai';
import { postcardPromptSchema } from '@/features/postcard/contracts';
import { LocalModelBusy } from '@/shared/local-model';

const byteLimit = 2048;

async function readPrompt(request: Request): Promise<unknown> {
  if (
    request.headers.get('sec-fetch-site') === 'cross-site' ||
    request.headers.get('content-type')?.split(';')[0]?.trim() !== 'application/json' ||
    Number(request.headers.get('content-length')) > byteLimit ||
    !request.body
  )
    return null;

  const reader = request.body.getReader();
  const chunks: Uint8Array[] = [];
  // eslint-disable-next-line side/no-let -- Count bytes as the request stream delivers each chunk.
  let byteLength = 0;
  try {
    for (;;) {
      const chunk = await reader.read();
      if (chunk.done) return JSON.parse(Buffer.concat(chunks, byteLength).toString('utf8'));
      byteLength += chunk.value.byteLength;
      if (byteLength > byteLimit) {
        await reader.cancel();
        return null;
      }
      chunks.push(chunk.value);
    }
  } catch {
    return null;
  } finally {
    reader.releaseLock();
  }
}

export async function POST(request: Request) {
  const prompt = postcardPromptSchema.safeParse(await readPrompt(request));
  if (!prompt.success) return privateJson({ error: 'invalid_input' }, 400);

  try {
    return privateJson({ message: await writePostcard(prompt.data, request.signal) });
  } catch (error) {
    return privateJson({ error: error instanceof LocalModelBusy ? 'busy' : 'unavailable' }, 503);
  }
}
