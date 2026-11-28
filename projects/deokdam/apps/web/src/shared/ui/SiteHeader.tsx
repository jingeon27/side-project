'use client';

import { useEffect } from 'react';
import Image from 'next/image';
import Link from 'next/link';
import { usePathname, useRouter } from 'next/navigation';

import { useQuery, useQueryClient } from '@tanstack/react-query';

import { sessionQuery } from '@/features/account/session-query';
import { track } from '@/shared/analytics/browser';
import { event } from '@/shared/analytics/events';

import { StoriesLink } from './StoriesLink';

export function SiteHeader() {
  const pathname = usePathname();
  const router = useRouter();
  const client = useQueryClient();
  const session = useQuery(sessionQuery);
  const signedIn = pathname !== '/login' && session.isSuccess && session.data.signedIn;
  const accountDestination = signedIn ? 'journal' : 'login';
  useEffect(() => {
    if (pathname !== '/') return;
    const forwardLegacyStories = () => {
      if (window.location.hash === '#stories') router.replace('/stories' + window.location.search);
    };
    forwardLegacyStories();
    window.addEventListener('hashchange', forwardLegacyStories);
    return () => window.removeEventListener('hashchange', forwardLegacyStories);
  }, [pathname, router]);

  useEffect(() => {
    if (pathname === '/login') void client.invalidateQueries({ queryKey: sessionQuery.queryKey });
  }, [client, pathname]);

  useEffect(() => {
    const refreshRestoredPage = (event: PageTransitionEvent) => {
      if (event.persisted) void client.invalidateQueries({ queryKey: sessionQuery.queryKey });
    };
    window.addEventListener('pageshow', refreshRestoredPage);
    return () => window.removeEventListener('pageshow', refreshRestoredPage);
  }, [client]);

  const storyContext = pathname.startsWith('/cards/') ? 'location' : undefined;
  return (
    <header className="site-header">
      <div className="site-width header-inner">
        <Link href="/" className="wordmark" aria-label="덕담집 홈">
          <Image
            className="wordmark-icon"
            src="/images/deokdam-mark.png"
            alt=""
            width={36}
            height={36}
            unoptimized
          />
          <span>덕담집</span>
        </Link>
        <nav aria-label="주 메뉴">
          <StoriesLink surface="header" current={pathname === '/stories' ? 'page' : storyContext}>
            이야기
          </StoriesLink>
          <Link
            href="/reading"
            aria-current={pathname === '/reading' ? 'page' : undefined}
            onClick={() => track(event.MainMenuClicked, { destination: 'reading' })}
          >
            내 사주
          </Link>
          <Link
            href="/cards"
            aria-current={pathname === '/cards' ? 'page' : undefined}
            onClick={() => track(event.MainMenuClicked, { destination: 'cards' })}
          >
            덕담
          </Link>
          <Link
            href={'/' + accountDestination}
            prefetch={false}
            aria-current={pathname === '/' + accountDestination ? 'page' : undefined}
            onClick={() => track(event.MainMenuClicked, { destination: accountDestination })}
          >
            {signedIn ? '기록' : '로그인'}
          </Link>
        </nav>
      </div>
    </header>
  );
}
