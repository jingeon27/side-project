import { currentAccount, privateJson } from '@/features/account/session';

export async function GET() {
  return privateJson({ signedIn: Boolean(await currentAccount()) });
}
