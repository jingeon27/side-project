import { expect, test } from '@playwright/test';

import { createOrderSchema, orderRequestSchema, type TOrder } from '../src/features/shop/order-contract';
import { signInFixture } from './account-fixture';

const id = 'dw-0123456789abcdef0123456789abcdef';
const pending = {
  id,
  product: 'job-week',
  amount: 4900,
  status: 'pending',
  createdAt: '2026-12-22T03:00:00.000Z',
  report: null,
} satisfies TOrder;
const issued = {
  ...pending,
  status: 'issued',
  report: {
    intro: '한 주 동안 하나씩 해보세요.',
    cards: Array.from({ length: 7 }, (_, index) => ({
      title: '실천 ' + (index + 1),
      practice: '지원서 한 줄 고치기',
    })),
  },
} satisfies TOrder;

test('a payment whose first verification fails is verified again on the order page', async ({
  page,
  context,
}) => {
  await signInFixture(context);
  await page.route('https://cdn.portone.io/v2/browser-sdk.js', (route) =>
    route.fulfill({
      contentType: 'text/javascript',
      body: 'window.PortOne = { requestPayment: async ({ paymentId }) => ({ paymentId, transactionType: "PAYMENT", txId: "test" }) };',
    }),
  );
  await page.route('**/api/orders', async (route) => {
    if (route.request().method() === 'GET') {
      await route.fulfill({ json: { orders: [pending] } });
      return;
    }
    createOrderSchema.parse(route.request().postDataJSON());
    await route.fulfill({
      json: {
        order: pending,
        checkout: {
          storeId: 'store',
          channelKey: 'channel',
          redirectUrl: 'http://127.0.0.1:3461/shop/orders',
          paymentId: id,
          orderName: '취업 준비 7일',
          totalAmount: 4900,
        },
      },
    });
  });
  const actions: string[] = [];
  await page.route('**/api/orders/' + id, async (route) => {
    actions.push(orderRequestSchema.parse(route.request().postDataJSON()).action);
    if (actions.length === 1) {
      await route.fulfill({ status: 503, json: { error: 'verify_unavailable' } });
      return;
    }
    await route.fulfill({
      json: actions.at(-1) === 'refund' ? { ...issued, status: 'refund_requested' } : issued,
    });
  });

  await page.goto('/shop/checkout?topic=job');
  await page.getByRole('checkbox', { name: /만 19세 이상/ }).check();
  await page.getByRole('button', { name: '4,900원 결제하기' }).click();
  await expect(page).toHaveURL('/shop/orders?paymentId=' + id);
  await expect(page.getByText('리포트 열람 가능')).toBeVisible();
  expect(actions).toEqual(['verify', 'verify']);

  const refund = page.getByRole('button', { name: '환불 요청' });
  page.once('dialog', (dialog) => dialog.dismiss());
  await refund.click();
  await expect(refund).toBeEnabled();
  expect(actions).toEqual(['verify', 'verify']);
  page.once('dialog', (dialog) => dialog.accept());
  await refund.click();
  await expect(page.getByText('환불 접수', { exact: true })).toBeVisible();
  expect(actions).toEqual(['verify', 'verify', 'refund']);
});
