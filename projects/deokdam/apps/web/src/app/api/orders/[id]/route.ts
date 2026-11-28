import { after, NextResponse, type NextRequest } from 'next/server';

import {
  currentAccount,
  privateHeaders as orderResponseHeaders,
  privateJson,
} from '@/features/account/session';
import { orderIdSchema, orderRequestSchema } from '@/features/shop/order-contract';
import { OrderStore, publicOrder } from '@/features/shop/order-store';
import { fetchPayment, portOneConfig } from '@/features/shop/portone';
import { verifyOrder } from '@/features/shop/verify-order';
import { trackOrder } from '@/shared/analytics/server';

export const runtime = 'nodejs';

export async function POST(request: NextRequest, { params }: RouteContext<'/api/orders/[id]'>) {
  const account = await currentAccount();
  if (!account) return privateJson({ error: 'login_required' }, 401);
  const expected = request.headers.get('x-deokdam-account');
  if ((expected || request.method !== 'GET') && expected !== account.id)
    return privateJson({ error: 'account_changed' }, 412);
  const owner = 'account:' + account.id;
  const config = portOneConfig();
  if (!config) return privateJson({ error: 'checkout_unavailable' }, 503);
  if (request.headers.get('origin') !== config.origin) return privateJson({ error: 'origin' }, 403);
  const id = orderIdSchema.safeParse((await params).id);
  const data = orderRequestSchema.safeParse(await request.json().catch(() => null));
  if (!id.success || !data.success) return privateJson({ error: 'invalid_input' }, 400);

  const store = new OrderStore(config.database);
  try {
    const order = store.find(owner, id.data);
    if (!order) return privateJson({ error: 'order_not_found' }, 404);
    if (data.data.action === 'refund') {
      if (order.status === 'pending' || order.status === 'refunded') {
        return privateJson({ error: 'order_status' }, 409);
      }
      const update = store.requestRefund(owner, order);
      if (update.changed) after(() => trackOrder(['refund_requested'], update.order));
      return NextResponse.json(publicOrder(update.order), { headers: orderResponseHeaders });
    }
    const update = await verifyOrder(store, owner, order, (paymentId) => fetchPayment(config, paymentId));
    if (update.changed) after(() => trackOrder(['purchase_verified', 'report_issued'], update.order));
    return NextResponse.json(publicOrder(update.order), { headers: orderResponseHeaders });
  } catch {
    return privateJson({ error: 'verify_unavailable' }, 503);
  } finally {
    store.close();
  }
}
