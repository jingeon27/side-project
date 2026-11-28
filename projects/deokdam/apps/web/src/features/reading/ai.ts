import dayjs from 'dayjs';
import { z } from 'zod';

import { completeLocalModel, localModel, runLocalInference } from '@/shared/local-model';
import { seoulToday } from '@/shared/seoul-time';
import { topics } from '@/shared/topics';

import type { TReading, TReadingInput } from './contracts';
import { experienceThemes } from './experience';
import { createBasicReading, elementDescriptions, practiceFor } from './interpretation';
import { readingReferences } from './knowledge/corpus';
import { readingKnowledgeFingerprint } from './knowledge/embeddings';
import { findReadingReferences } from './knowledge/store';

const instructions = [
  '일간 오행의 비유와 현재 고민을 바탕으로, 제공된 실천 중 오늘 해볼 만한 행동을 하나 고르세요.',
  '경험의 주제가 주어지면 그 상황과 연결되는 실천을 우선하세요.',
  '고른 실천의 id를 referenceId에 넣어 JSON으로 답하세요.',
].join(' ');
const cache = new Map<string, { expires: number; result: Promise<TReading> }>();
const oneDayMs = 86_400_000;
async function generate(
  input: TReadingInput,
  config: NonNullable<ReturnType<typeof localModel>>,
): Promise<TReading> {
  const concern = topics[input.topic].concerns.find(({ id }) => id === input.concern);
  const { classical, practices } = findReadingReferences(input);
  const candidates = practices.map(({ id }) => {
    const reference = readingReferences.find((entry) => entry.id === id);
    if (reference?.source !== 'editorial') throw new Error('Missing reading advice');
    return reference;
  });
  const candidateIds = candidates.map(({ id }) => id);
  const selectionSchema = z.object({ referenceId: z.enum(candidateIds) }).strict();
  const element = elementDescriptions[input.element];
  const content = await completeLocalModel(config, {
    system: instructions,
    user: JSON.stringify({
      topic: topics[input.topic].label,
      concern: concern?.label,
      element: element.label,
      experience: input.experience ? experienceThemes[input.experience].label : undefined,
      classical: { title: classical.title, focus: element.focus },
      practices: candidates.map(({ id, title, advice }) => ({ id, title, advice })),
    }),
    format: {
      name: 'reading',
      schema: {
        type: 'object',
        properties: { referenceId: { type: 'string', enum: candidateIds } },
        required: ['referenceId'],
        additionalProperties: false,
      },
    },
    maxTokens: 48,
    temperature: 0,
    signal: AbortSignal.timeout(40_000),
  });
  const selection = selectionSchema.parse(JSON.parse(content));
  const selected = candidates.find(({ id }) => id === selection.referenceId);
  if (!selected) throw new Error('Missing reading advice');
  return {
    mode: 'ai',
    interpretation: practiceFor(input).context + '\n\n' + selected.advice,
    action: selected.title,
    example: selected.example,
    sources: [classical, selected].map(({ id, title }) => ({ id, title })),
  };
}

export async function createReading(input: TReadingInput): Promise<TReading> {
  const config = localModel();
  if (!config) return createBasicReading(input);
  const now = dayjs().valueOf();
  for (const [key, item] of cache) {
    if (item.expires <= now) cache.delete(key);
  }
  const key = [
    seoulToday(),
    config.url,
    config.model,
    readingKnowledgeFingerprint,
    input.topic,
    input.concern,
    input.element,
    input.experience,
  ].join('/');
  const existing = cache.get(key);
  if (existing) return existing.result;
  const result = runLocalInference(() => generate(input, config));
  cache.set(key, { expires: now + oneDayMs, result });
  try {
    return await result;
  } catch (error) {
    cache.delete(key);
    throw error;
  }
}
