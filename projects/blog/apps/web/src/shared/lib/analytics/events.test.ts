import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

beforeEach(() => {
  vi.resetModules();
  vi.stubEnv('NEXT_PUBLIC_GA_MEASUREMENT_ID', 'G-TEST123');
  localStorage.clear();
  window.history.replaceState(null, '', '/');
  document.head.querySelector('#blog-google-analytics')?.remove();
  delete window.gtag;
  delete window.dataLayer;
  delete window.__blogAnalyticsInitialized;
  delete window.__blogAnalyticsLastPath;
  delete window.__blogAnalyticsOptedOut;
});

function queuedCommands() {
  return (window.dataLayer ?? []).map((entry) => Array.from(entry as IArguments));
}

afterEach(() => {
  delete window.__blogAnalyticsOptedOut;
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe('opt-out visit statistics', () => {
  it('loads the blog stream in production without automatic pageviews', async () => {
    vi.stubEnv('NODE_ENV', 'production');
    vi.stubEnv('NEXT_PUBLIC_GA_MEASUREMENT_ID', undefined);
    const analytics = await import('@/shared/lib/analytics/events');
    analytics.initializeAnalytics();
    expect(document.querySelector('#blog-google-analytics')).toHaveAttribute(
      'src',
      'https://www.googletagmanager.com/gtag/js?id=G-7ZET0K4PSC',
    );
    expect(queuedCommands()).toContainEqual([
      'config',
      'G-7ZET0K4PSC',
      expect.objectContaining({ send_page_view: false }),
    ]);
  });
  it.each(['development', 'test'] as const)('does not load the production stream in %s', async (mode) => {
    vi.stubEnv('NODE_ENV', mode);
    vi.stubEnv('NEXT_PUBLIC_GA_MEASUREMENT_ID', undefined);
    const analytics = await import('@/shared/lib/analytics/events');
    analytics.initializeAnalytics();
    expect(document.querySelector('#blog-google-analytics')).toBeNull();
  });
  it('allows production previews to disable the default stream with an empty ID', async () => {
    vi.stubEnv('NODE_ENV', 'production');
    vi.stubEnv('NEXT_PUBLIC_GA_MEASUREMENT_ID', '');
    const analytics = await import('@/shared/lib/analytics/events');
    analytics.initializeAnalytics();
    expect(document.querySelector('#blog-google-analytics')).toBeNull();
  });
  it('makes no script or event without a measurement ID', async () => {
    vi.stubEnv('NEXT_PUBLIC_GA_MEASUREMENT_ID', '');
    const analytics = await import('@/shared/lib/analytics/events');
    analytics.trackPageView('/ko');
    expect(analytics.analyticsConfigured).toBe(false);
    expect(document.querySelector('#blog-google-analytics')).toBeNull();
  });
  it.each(['', 'G-TEST123'])('never starts Clarity with a legacy project ID and GA ID %j', async (gaId) => {
    vi.stubEnv('NEXT_PUBLIC_CLARITY_PROJECT_ID', 'testproject1');
    vi.stubEnv('NEXT_PUBLIC_GA_MEASUREMENT_ID', gaId);
    vi.spyOn(document, 'referrer', 'get').mockReturnValue('https://example.com/?q=private-referrer');
    const analytics = await import('@/shared/lib/analytics/events');

    analytics.trackPageView('/ko');
    expect(Reflect.get(window, 'clarity')).toBeUndefined();
    const clarity = vi.fn();
    vi.stubGlobal('clarity', clarity);
    window.history.replaceState(null, '', '/ko/blog?q=private-query#private-section');
    analytics.trackPageView(window.location.href);
    analytics.trackEvent('search_performed', { has_query: true });
    analytics.setAnalyticsOptOut(true);
    analytics.setAnalyticsOptOut(false);
    analytics.initializeAnalytics();

    expect(analytics.analyticsConfigured).toBe(Boolean(gaId));
    expect(document.querySelector('script[src*="clarity.ms"]')).toBeNull();
    expect(clarity).not.toHaveBeenCalled();
    expect(document.querySelectorAll('#blog-google-analytics')).toHaveLength(gaId ? 1 : 0);
    expect(JSON.stringify(window.dataLayer ?? [])).not.toContain('private');
    if (gaId) {
      expect(queuedCommands()).toContainEqual(['event', 'search_performed', { has_query: true }]);
      expect(queuedCommands()).toContainEqual([
        'event',
        'page_view',
        expect.objectContaining({ page_location: `${window.location.origin}/ko/blog` }),
      ]);
    }
  });
  it('queues commands as Arguments objects because gtag.js ignores arrays', async () => {
    const analytics = await import('@/shared/lib/analytics/events');
    analytics.trackPageView('/ko');
    analytics.trackEvent('search_performed', { has_query: true });
    expect(queuedCommands().map(([command]) => command)).toEqual([
      'consent',
      'js',
      'config',
      'event',
      'event',
    ]);
    for (const entry of window.dataLayer ?? [])
      expect(Object.prototype.toString.call(entry)).toBe('[object Arguments]');
  });
  it('sends one sanitized pageview per route without asking first', async () => {
    const analytics = await import('@/shared/lib/analytics/events');
    analytics.initializeAnalytics();
    analytics.initializeAnalytics();
    const gtag = vi.fn();
    window.gtag = gtag;
    analytics.trackPageView('/ko/blog?query=private#section');
    analytics.trackPageView('/ko/blog?query=other');
    expect(document.querySelectorAll('#blog-google-analytics')).toHaveLength(1);
    expect(gtag).toHaveBeenCalledTimes(1);
    expect(gtag).toHaveBeenCalledWith(
      'event',
      'page_view',
      expect.objectContaining({ page_location: `${window.location.origin}/ko/blog` }),
    );
    expect(JSON.stringify(gtag.mock.calls)).not.toContain('private');
    analytics.trackPageView('/ko/about');
    expect(gtag).toHaveBeenCalledTimes(2);
  });
  it('drops unapproved event properties and stops after the visitor turns collection off', async () => {
    const analytics = await import('@/shared/lib/analytics/events');
    const gtag = vi.fn();
    window.gtag = gtag;
    analytics.trackEvent('search_performed', { has_query: true, query: 'private' } as { has_query: boolean });
    expect(gtag).toHaveBeenCalledWith('event', 'search_performed', { has_query: true });
    document.cookie = '_ga=GA1.1.fixture; path=/';
    analytics.setAnalyticsOptOut(true);
    expect(gtag).toHaveBeenCalledWith('consent', 'update', { analytics_storage: 'denied' });
    expect(document.cookie).not.toContain('_ga=');
    gtag.mockClear();
    analytics.trackEvent('search_performed', { has_query: true });
    analytics.trackPageView('/ko');
    expect(gtag).not.toHaveBeenCalled();
    expect(analytics.analyticsOptedOut()).toBe(true);
    analytics.setAnalyticsOptOut(false);
    expect(localStorage.getItem('blog:analytics-consent')).toBeNull();
    expect(analytics.statisticsAllowed()).toBe(true);
  });
  it('keeps measuring browsers that allowed analytics in the earlier consent banner', async () => {
    const analytics = await import('@/shared/lib/analytics/events');
    for (const value of ['granted', 'statistics']) {
      localStorage.setItem('blog:analytics-consent', value);
      expect(analytics.statisticsAllowed()).toBe(true);
    }
  });
  it('stops this tab after an opt-out write fails and resumes only after an explicit choice is saved', async () => {
    const analytics = await import('@/shared/lib/analytics/events');
    const gtag = vi.fn();
    window.gtag = gtag;
    const write = vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new DOMException('Storage is full', 'QuotaExceededError');
    });
    analytics.setAnalyticsOptOut(true);
    expect(localStorage.getItem(analytics.consentKey)).toBeNull();
    expect(analytics.statisticsAllowed()).toBe(false);
    expect(gtag).toHaveBeenCalledWith('consent', 'update', { analytics_storage: 'denied' });
    gtag.mockClear();
    analytics.trackEvent('search_performed', { has_query: true });
    analytics.trackPageView('/ko/blog');
    expect(gtag).not.toHaveBeenCalled();
    expect(document.querySelector('#blog-google-analytics')).toBeNull();
    write.mockRestore();
    analytics.setAnalyticsOptOut(false);
    expect(analytics.statisticsAllowed()).toBe(true);
    analytics.trackEvent('category_selected', { category_id: 'engineering' });
    expect(gtag).toHaveBeenCalledWith('event', 'category_selected', { category_id: 'engineering' });
  });
  it('collects nothing when storage is blocked because the opt-out cannot be remembered', async () => {
    const analytics = await import('@/shared/lib/analytics/events');
    window.gtag = () => {
      throw new Error('blocked');
    };
    expect(() => analytics.trackEvent('category_selected', { category_id: 'engineering' })).not.toThrow();
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('blocked storage');
    });
    expect(analytics.analyticsOptedOut()).toBe(true);
    expect(analytics.statisticsAllowed()).toBe(false);
    expect(() => analytics.trackPageView('/ko')).not.toThrow();
  });
});
