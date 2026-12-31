import dayjs from 'dayjs';

import { WEB_ORIGIN } from './support/env';
import { expect, test } from './support/test';

test(
  '익명으로 쓰다가 기존 계정에 로그인하면 기록을 잃는다고 먼저 묻고, 취소하면 익명 프로필을 유지해야 한다',
  { tag: ['@ios', '@desktop'] },
  async ({ page, browser }, testInfo) => {
    const loginId = `move_${testInfo.project.name.startsWith('mobile') ? 'ios' : 'web'}_${dayjs().valueOf().toString(36)}`;
    const memberDevice = await browser.newContext({ baseURL: WEB_ORIGIN });
    try {
      const memberPage = await memberDevice.newPage();
      await memberPage.goto('/sign?mode=register&next=%2Fme');
      const signup = memberPage.getByRole('tabpanel', { name: '회원가입', exact: true });
      await signup.getByLabel('아이디', { exact: true }).fill(loginId);
      await signup.getByLabel('닉네임', { exact: true }).fill('기존 회원');
      await signup.getByLabel('비밀번호', { exact: true }).fill('star2026');
      await signup.getByRole('button', { name: '가입하고 시작하기', exact: true }).click();
      await expect(memberPage).toHaveURL(/\/me$/);
    } finally {
      await memberDevice.close();
    }

    await page.goto('/sign');
    await page.getByRole('button', { name: '익명으로 시작하기', exact: true }).click();
    await expect(page.getByRole('button', { name: '익명으로 시작하기', exact: true })).toHaveCount(0);
    await page.goto('/me');
    const nickname = await page.getByRole('heading', { level: 2 }).first().innerText();

    await page.goto('/sign?next=%2Fme');
    const login = page.getByRole('tabpanel', { name: '로그인', exact: true });
    await login.getByLabel('아이디', { exact: true }).fill(loginId);
    await login.getByLabel('비밀번호', { exact: true }).fill('star2026');
    const submit = login.getByRole('button', { name: '아이디로 로그인', exact: true });
    await submit.click();
    const warning = page.getByRole('alertdialog', { name: '익명 프로필을 두고 로그인할까요?' });
    await expect(warning).toContainText('익명 프로필과 기록에 다시 접근할 수 없어요.');
    await warning.getByRole('button', { name: '취소', exact: true }).click();
    await expect(warning).toHaveCount(0);
    await expect(login.getByLabel('아이디', { exact: true })).toHaveValue(loginId);

    await submit.click();
    await warning.getByRole('button', { name: '로그인하기', exact: true }).click();
    await expect(page).toHaveURL(/\/me$/);
    await expect(page.getByRole('heading', { name: '기존 회원', exact: true })).toBeVisible();
    await expect(page.getByRole('heading', { name: nickname, exact: true })).toHaveCount(0);
  },
);
