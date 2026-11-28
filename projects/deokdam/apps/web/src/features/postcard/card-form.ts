import type { TPostcardPrompt } from './contracts';

export interface ICardForm extends TPostcardPrompt {
  template: string;
  drafts: Record<string, string>;
}
