'use client';

import Link from 'next/link';

import { track } from '@/shared/analytics/browser';
import { event } from '@/shared/analytics/events';

import { products, type TProduct } from './products';

export function CheckoutLink({ product }: { product: TProduct }) {
  return (
    <Link
      className="action-link"
      href={'/shop/checkout?topic=' + products[product].topic}
      prefetch={false}
      onClick={() => track(event.CheckoutOpenClicked, { product })}
    >
      구매 계속하기
    </Link>
  );
}
