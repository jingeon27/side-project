import { z } from 'zod';

const completionSchema = z.object({
  choices: z
    .array(
      z.object({
        message: z.object({ content: z.string() }),
        finish_reason: z.string().optional(),
      }),
    )
    .min(1),
});

export class LocalModelBusy extends Error {}

let busy = false;

export function runLocalInference<T>(run: () => Promise<T>) {
  if (busy) throw new LocalModelBusy('Reading model is busy');
  busy = true;
  return complete();

  async function complete() {
    try {
      return await run();
    } finally {
      busy = false;
    }
  }
}

export function localModel() {
  const model = process.env.DEOKDAM_AI_MODEL?.trim();
  if (!model) return undefined;
  if (process.env.DEOKDAM_AI_CONTAINER === '1') {
    return { url: 'http://deokdam-model:8080/v1/chat/completions', model, container: true };
  }
  const port = Number(process.env.DEOKDAM_AI_LOCAL_PORT);
  if (!Number.isInteger(port) || port <= 1024 || port >= 65_536) return undefined;
  return { url: 'http://127.0.0.1:' + port + '/v1/chat/completions', model, container: false };
}

interface ICompletion {
  system: string;
  user: string;
  format?: { name: string; schema: object };
  maxTokens: number;
  temperature: number;
  signal: AbortSignal;
}

export async function completeLocalModel(
  config: NonNullable<ReturnType<typeof localModel>>,
  input: ICompletion,
) {
  const output = await fetch(config.url, {
    method: 'POST',
    headers: { 'content-type': 'application/json' },
    redirect: 'error',
    cache: 'no-store',
    signal: input.signal,
    body: JSON.stringify({
      model: config.model,
      ...(config.container
        ? { max_tokens: input.maxTokens }
        : { max_completion_tokens: input.maxTokens, enable_thinking: false }),
      temperature: input.temperature,
      response_format: input.format
        ? {
            type: 'json_schema',
            json_schema: { ...input.format, strict: true },
          }
        : undefined,
      messages: [
        { role: 'system', content: input.system },
        { role: 'user', content: input.user },
      ],
    }),
  });
  if (!output.ok) throw new Error('Local model unavailable');
  const { choices } = completionSchema.parse(await output.json());
  const choice = choices[0];
  if (!choice || choice.finish_reason === 'length') throw new Error('Local model answer is incomplete');
  return choice.message.content;
}

interface IContinuation {
  prompt: string;
  grammar: string;
  maxTokens: number;
  temperature: number;
  signal: AbortSignal;
}

const continuationSchema = z.object({ content: z.string(), stop_type: z.string() });

export async function continueLocalModel(
  config: NonNullable<ReturnType<typeof localModel>>,
  input: IContinuation,
) {
  const output = await fetch(new URL('/completion', config.url), {
    method: 'POST',
    headers: { 'content-type': 'application/json' },
    redirect: 'error',
    cache: 'no-store',
    signal: input.signal,
    body: JSON.stringify({
      prompt: input.prompt,
      grammar: input.grammar,
      n_predict: input.maxTokens,
      temperature: input.temperature,
      repeat_penalty: 1.02,
      repeat_last_n: 28,
      cache_prompt: false,
    }),
  });
  if (!output.ok) throw new Error('Local model unavailable');
  const result = continuationSchema.parse(await output.json());
  if (result.stop_type !== 'eos') return undefined;
  return result.content;
}
