import type { Locator } from '@playwright/test';

/**
 * 편집기에 포커스를 주고 커서를 옮길 수 있을 때까지 기다린다.
 * ProseMirror는 포커스를 받고 20ms 뒤 기억하던 커서로 되돌린다. 그 전에 옮긴 커서는 문서 맨 앞으로 돌아간다.
 * 같은 시간의 타이머는 등록한 순서대로 실행되므로, 이 타이머가 끝나면 되돌리기도 끝났다.
 */
export async function focusEditor(editor: Locator) {
  await editor.focus();
  await editor.evaluate(() => new Promise((resolve) => setTimeout(resolve, 20)));
}
