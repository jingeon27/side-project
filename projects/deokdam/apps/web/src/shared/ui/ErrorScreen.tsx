import { Button } from '@side/design-system/ui/button';

export function ErrorScreen({ onRetry }: { onRetry: () => void }) {
  return (
    <main id="main-content" className="site-width reading-width inner-page">
      <div className="empty-state">
        <h1>화면을 불러오지 못했어요</h1>
        <p>잠시 뒤 다시 시도해 주세요.</p>
        <Button onClick={onRetry}>다시 시도</Button>
      </div>
    </main>
  );
}
