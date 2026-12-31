import type { ReactNode } from 'react';

const mainId = 'main-content';

export function Header({ children }: { children: ReactNode }) {
  return (
    <header className="ny-header">
      <button className="skip-link" onClick={() => document.getElementById(mainId)?.focus()}>
        본문으로 건너뛰기
      </button>
      {children}
    </header>
  );
}

export function Main({ children }: { children: ReactNode }) {
  return (
    <main id={mainId} tabIndex={-1}>
      {children}
    </main>
  );
}
