import type { Metadata } from 'next';
import Link from 'next/link';
import { redirect } from 'next/navigation';

import { loginPath } from '@/features/account/navigation';
import { currentAccount } from '@/features/account/session';
import { Checkout } from '@/features/shop/Checkout';
import { portOneConfig } from '@/features/shop/portone';
import { products } from '@/features/shop/products';
import { TrackView } from '@/shared/analytics/TrackView';

export const metadata: Metadata = { title: '7일 풀이 결제', robots: { index: false, follow: false } };

export default async function CheckoutPage({ searchParams }: PageProps<'/shop/checkout'>) {
  const topic = (await searchParams).topic === 'parent' ? 'parent' : 'job';
  const preview = '/shop?topic=' + topic;
  if (!portOneConfig()) redirect(preview);
  const account = await currentAccount();
  if (!account) redirect(loginPath('/shop/checkout?topic=' + topic));
  const product = topic === 'parent' ? 'parent-week' : 'job-week';

  return (
    <main id="main-content" className="site-width reading-width inner-page">
      <TrackView page="checkout" product={product} />
      <Link className="back-link" href={preview}>
        7일 풀이 미리보기로 돌아가기
      </Link>
      <section className="reading-panel checkout-panel">
        <h1>{products[product].title}</h1>
        <Checkout account={account.id} product={product} key={product} />
      </section>
    </main>
  );
}
