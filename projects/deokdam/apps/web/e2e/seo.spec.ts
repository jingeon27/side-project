import { expect, test } from '@playwright/test';

import { episodes, episodeShareUrl } from '../src/shared/episodes';
import { siteOrigin } from '../src/shared/site';

test('publishes canonical public URLs and keeps account records out of search and shared previews', async ({
  request,
  page,
}) => {
  const robots = await request.get('/robots.txt');
  expect(await robots.text()).toContain('Sitemap: ' + siteOrigin + '/sitemap.xml');
  const xml = await (await request.get('/sitemap.xml')).text();
  const urls = [...xml.matchAll(/<loc>([^<]+)<\/loc>/g)].map((match) => match[1]);
  expect(urls.sort()).toEqual(
    [
      ...['/', '/reading', '/stories', '/cards', '/shop', '/privacy'].map((path) => siteOrigin + path),
      ...episodes.map((episode) => episodeShareUrl(episode.slug)),
    ].sort(),
  );
  await page.goto('/');
  await expect(page).toHaveTitle('AI 사주와 오늘의 덕담 | 덕담집');
  await expect(page.locator('meta[property="og:title"]')).toHaveAttribute('content', await page.title());
  await page.goto('/stories?utm_source=youtube');
  await expect(page.locator('link[rel="canonical"]')).toHaveAttribute('href', siteOrigin + '/stories');
  await expect(page).toHaveTitle('이야기 속 오늘의 덕 | 덕담집');
  await page.goto('/reading?topic=admission');
  const readingDescription = /풀이와 오늘 해볼 일을 확인하세요\.$/;
  await expect(page.locator('meta[name="description"]')).toHaveAttribute('content', readingDescription);
  await expect(page.locator('meta[property="og:description"]')).toHaveAttribute(
    'content',
    readingDescription,
  );
  await page.goto('/cards?utm_source=youtube');
  await expect(page).toHaveTitle('덕담 만들기 | 덕담집');
  await expect(page.locator('link[rel="canonical"]')).toHaveAttribute('href', siteOrigin + '/cards');
  await expect(page.locator('meta[property="og:url"]')).toHaveAttribute('content', siteOrigin + '/cards');
  await expect(page.locator('meta[property="og:description"]')).toHaveAttribute('content', /내 말투로 고쳐/);
  await expect(page.locator('meta[property="og:image"]')).toHaveAttribute('content', /\.jpg$/);
  const card = episodes[0];
  if (!card) throw new Error('Expected a published episode');
  await page.goto('/cards/' + card.slug + '?utm_source=youtube');
  await expect(page.locator('meta[property="og:url"]')).toHaveAttribute(
    'content',
    episodeShareUrl(card.slug),
  );
  const preview = await page.locator('meta[property="og:image"]').getAttribute('content');
  const image = await request.get(new URL(preview!).pathname);
  expect(image.headers()['content-type']).toMatch(/image\/jpeg/);
  await page.goto('/journal');
  await expect(page.locator('meta[name="robots"]')).toHaveAttribute('content', /noindex/);
  const privateResponse = await request.get('/api/journal');
  expect(privateResponse.status()).toBe(401);
  expect(privateResponse.headers()['x-robots-tag']).toContain('noindex');
});

test('public topic links retain the browser URL and selected tab', async ({ page }) => {
  await page.goto('/stories?utm_source=youtube');
  const nav = page.getByRole('navigation', { name: '주 메뉴' });
  await expect(nav.getByRole('link', { name: '이야기' })).toHaveAttribute('aria-current', 'page');
  await nav.getByRole('link', { name: '내 사주' }).click();
  await expect(nav.getByRole('link', { name: '내 사주' })).toHaveAttribute('aria-current', 'page');
  const reading = page.getByRole('navigation', { name: '풀이 유형' });
  await reading.getByRole('link', { name: '대입 준비' }).click();
  await expect(page).toHaveURL('/reading?topic=admission');
  await expect(reading.getByRole('link', { name: '대입 준비' })).toHaveAttribute('aria-current', 'page');
  await page.goBack();
  await expect(reading.getByRole('link', { name: '취업 준비' })).toHaveAttribute('aria-current', 'page');
  await page.goto('/shop');
  const shop = page.getByRole('navigation', { name: '7일 풀이 유형' });
  await shop.getByRole('link', { name: '부모용' }).click();
  await expect(page).toHaveURL('/shop?topic=parent');
  await expect(page.getByRole('heading', { name: '결과를 기다리는 부모의 7일' })).toBeVisible();
  await expect(shop.getByRole('link', { name: '부모용' })).toHaveAttribute('aria-current', 'page');
});

test('opens the new comic and returns to the story gallery with one canonical per document', async ({
  page,
  request,
}) => {
  const episodeUrl = '/cards/jumunpyo-38';
  await page.goto('/stories');
  const story = page.getByRole('link', { name: '38번, 또 만들었어?' });
  await expect(story).toHaveAttribute('href', episodeUrl);
  await Promise.all([
    page.waitForRequest(
      (navigation) => navigation.isNavigationRequest() && new URL(navigation.url()).pathname === episodeUrl,
    ),
    story.click(),
  ]);
  await expect(page).toHaveURL(episodeUrl);
  await expect(page.getByRole('heading', { name: '38번, 또 만들었어?', level: 1 })).toBeVisible();
  await expect(page.getByText(/오늘 운세를 보고 메일함만 다시 열던 수빈.*38번 라떼/)).toBeVisible();
  await expect(page.getByText(/대기표와 완료표를 두 집게로 나눴던 일/)).toBeVisible();
  await expect(
    page.getByRole('heading', { name: '자소서에서 성격을 쓴 한 줄을 내가 바꾼 행동으로 고쳐 쓰기' }),
  ).toBeVisible();
  const canonical = page.locator('link[rel="canonical"]');
  await expect(canonical).toHaveCount(1);
  await expect(canonical).toHaveAttribute('href', siteOrigin + episodeUrl);
  const preview = await request.get('/images/cards/jumunpyo-38.jpg');
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
  await page.getByRole('link', { name: '이야기 모아보기' }).click();
  await expect(page).toHaveURL('/stories');
  await expect(canonical).toHaveCount(1);
  await expect(canonical).toHaveAttribute('href', siteOrigin + '/stories');
});

test('the evening story opens its entrance reminder and unique public preview', async ({ page, request }) => {
  const url = '/cards/jamgin-jeongmun';
  await page.goto('/stories');
  await page.getByRole('link', { name: '도착했는데 문이 잠겼다' }).click();
  await expect(page).toHaveURL(url);
  await expect(page.getByRole('heading', { name: '도착했는데 문이 잠겼다', level: 1 })).toBeVisible();
  await expect(page.getByText(/수험표 뒤 약도에서 동문과 노란 문구점/)).toBeVisible();
  await expect(page.getByText(/오전 8시 52분/)).toBeVisible();
  await expect(
    page.getByRole('heading', { name: '수험표에 나온 입구를 지도에 도착점으로 저장하기' }),
  ).toBeVisible();
  const canonical = page.locator('link[rel="canonical"]');
  await expect(canonical).toHaveCount(1);
  await expect(canonical).toHaveAttribute('href', siteOrigin + url);
  const cover = await request.get('/images/cards/jamgin-jeongmun.jpg');
  expect(cover.ok()).toBe(true);
  expect(cover.headers()['content-type']).toContain('image/jpeg');
});

test('the microphone story shows its recording check and share image', async ({ page, request }) => {
  const url = '/cards/nogeume-appaman';
  await page.goto('/stories');
  await page.getByRole('link', { name: '녹음에 아빠만 나왔다' }).click();
  await expect(page).toHaveURL(url);
  await expect(page.getByRole('heading', { name: '녹음에 아빠만 나왔다', level: 1 })).toBeVisible();
  await expect(page.getByText(/노트북이 아빠의 블루투스 헤드셋을 마이크로 쓰고 있었어요/)).toBeVisible();
  await expect(
    page.getByRole('heading', { name: '화상 면접 전, 사용할 마이크로 내 이름을 녹음해 다시 듣기' }),
  ).toBeVisible();
  const canonical = page.locator('link[rel="canonical"]');
  await expect(canonical).toHaveCount(1);
  await expect(canonical).toHaveAttribute('href', siteOrigin + url);
  const preview = await request.get('/images/cards/nogeume-appaman.jpg');
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
});

test('the answer sheet story explains the skipped row and publishes its share image', async ({
  page,
  request,
}) => {
  const url = '/cards/maen-kkeut-han-kan';
  await page.goto('/stories');
  await page.getByRole('link', { name: '맨 끝 한 칸이 비었다' }).click();
  await expect(page).toHaveURL(url);
  await expect(page.getByRole('heading', { name: '맨 끝 한 칸이 비었다', level: 1 })).toBeVisible();
  await expect(page.getByText(/8번을 건너뛴 뒤 9번의 답을 8번 칸에 적었어요/)).toBeVisible();
  await expect(
    page.getByRole('heading', { name: '답을 옮기기 전, 문제 번호와 답안 칸 번호를 함께 짚기' }),
  ).toBeVisible();
  await expect(page.locator('link[rel="canonical"]')).toHaveCount(1);
  await expect(page.locator('link[rel="canonical"]')).toHaveAttribute('href', siteOrigin + url);
  const preview = await request.get('/images/cards/maen-kkeut-han-kan.jpg');
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
});

test('the coat story shows where to find the spare button and shares its own image', async ({
  page,
  request,
}) => {
  const url = '/cards/eomma-koteu';
  await page.goto('/stories');
  await page.getByRole('link', { name: '엄마 코트는 자르지 마' }).click();
  await expect(page).toHaveURL(url);
  await expect(page.getByRole('heading', { name: '엄마 코트는 자르지 마', level: 1 })).toBeVisible();
  await expect(page.getByText(/안감 라벨에 앞의 것과 똑같은 여분 단추가 달려 있었어요/)).toBeVisible();
  await expect(
    page.getByRole('heading', { name: '단추가 떨어지면 옷 안쪽 라벨에 여분 단추가 있는지 확인하기' }),
  ).toBeVisible();
  await expect(page.locator('link[rel="canonical"]')).toHaveCount(1);
  await expect(page.locator('link[rel="canonical"]')).toHaveAttribute('href', siteOrigin + url);
  const preview = await request.get('/images/cards/eomma-koteu.jpg');
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
});

test('the night market story shows the walking path in grayscale and shares its own image', async ({
  page,
  request,
}) => {
  const url = '/cards/geonneun-gil';
  await page.goto('/stories');
  await page.getByRole('link', { name: '어느 쪽이 걷는 길이야?' }).click();
  await expect(page).toHaveURL(url);
  await expect(page.getByRole('heading', { name: '어느 쪽이 걷는 길이야?', level: 1 })).toBeVisible();
  await expect(page.getByText(/걷는 길만 점선으로 바꿔 다시 한 장 뽑았어요/)).toBeVisible();
  await expect(
    page.getByRole('heading', { name: '길을 색으로 구분한 지도는 흑백으로 뽑아 선 모양도 다르게 표시하기' }),
  ).toBeVisible();
  await expect(page.locator('link[rel="canonical"]')).toHaveCount(1);
  await expect(page.locator('link[rel="canonical"]')).toHaveAttribute('href', siteOrigin + url);
  const preview = await request.get('/images/cards/geonneun-gil.jpg');
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
});

test('the umbrella story distinguishes borrowing and lending and shares its own image', async ({
  page,
  request,
}) => {
  const url = '/cards/appa-seokkeumyeon';
  await page.goto('/stories');
  await page.getByRole('link', { name: '아빠, 섞으면 어떡해' }).click();
  await expect(page).toHaveURL(url);
  await expect(page.getByRole('heading', { name: '아빠, 섞으면 어떡해', level: 1 })).toBeVisible();
  await expect(page.getByText(/BORROW는 빌리다, LEND는 빌려주다였어요/)).toBeVisible();
  await expect(
    page.getByRole('heading', { name: '단어 카드를 섞고, 뽑은 한 장의 뜻을 소리 내 말하기' }),
  ).toBeVisible();
  await expect(page.locator('link[rel="canonical"]')).toHaveCount(1);
  await expect(page.locator('link[rel="canonical"]')).toHaveAttribute('href', siteOrigin + url);
  await expect(page.locator('meta[property="og:image"]')).toHaveAttribute(
    'content',
    siteOrigin + '/images/cards/appa-seokkeumyeon.jpg',
  );
  const preview = await request.get('/images/cards/appa-seokkeumyeon.jpg');
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
});

test('the film festival story shows both sides of the badge and shares its own image', async ({
  page,
  request,
}) => {
  const url = '/cards/jul-seosin-geoyeyo';
  await page.goto('/stories');
  await page.getByRole('link', { name: '여기 줄 서신 거예요?' }).click();
  await expect(page).toHaveURL(url);
  await expect(page.getByRole('heading', { name: '여기 줄 서신 거예요?', level: 1 })).toBeVisible();
  await expect(page.getByText(/명찰 뒷면에도 ‘안내’를 썼어요/)).toBeVisible();
  await expect(
    page.getByRole('heading', { name: '행사 명찰 양쪽에 역할을 쓰고, 목에 걸어 읽히는지 확인하기' }),
  ).toBeVisible();
  await expect(page.locator('link[rel="canonical"]')).toHaveCount(1);
  await expect(page.locator('link[rel="canonical"]')).toHaveAttribute('href', siteOrigin + url);
  await expect(page.locator('meta[property="og:image"]')).toHaveAttribute(
    'content',
    siteOrigin + '/images/cards/jul-seosin-geoyeyo.jpg',
  );
  const preview = await request.get('/images/cards/jul-seosin-geoyeyo.jpg');
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
});

test('the published cello story keeps its own canonical and share image', async ({ page, request }) => {
  const url = '/cards/ajik-hwal-an-naeryeosseo';
  await page.goto('/stories');
  await page.getByRole('link', { name: '엄마, 아직 활 안 내렸어' }).click();
  await expect(page).toHaveURL(url);
  await expect(page.getByRole('heading', { name: '엄마, 아직 활 안 내렸어', level: 1 })).toBeVisible();
  await expect(page.getByText(/맨 끝의 두 음까지 들었어요/)).toBeVisible();
  await expect(
    page.getByRole('heading', { name: '연습을 들어주기 전, 끝났다는 신호를 연주자와 정하기' }),
  ).toBeVisible();
  await expect(page.getByRole('button', { name: '쇼츠 플레이어 열기' })).toBeVisible();
  await expect(page.locator('link[rel="canonical"]')).toHaveCount(1);
  await expect(page.locator('link[rel="canonical"]')).toHaveAttribute('href', siteOrigin + url);
  await expect(page.locator('meta[property="og:image"]')).toHaveAttribute(
    'content',
    siteOrigin + '/images/cards/ajik-hwal-an-naeryeosseo.jpg',
  );
  const preview = await request.get('/images/cards/ajik-hwal-an-naeryeosseo.jpg');
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
});

test('the published pottery parcel story has its own card and share preview', async ({ page, request }) => {
  const url = '/cards/sangjaeseo-sori-na';
  await page.goto('/stories');
  await page.getByRole('link', { name: '누나, 상자에서 소리 나' }).click();
  await expect(page).toHaveURL(url);
  await expect(page.getByRole('heading', { name: '누나, 상자에서 소리 나', level: 1 })).toBeVisible();
  await expect(page.getByText(/멀쩡한 손잡이부터 확대했어요/)).toBeVisible();
  await expect(
    page.getByRole('heading', {
      name: '택배 상자를 살짝 기울여 보고, 물건이 움직인 쪽의 빈틈을 종이로 채우기',
    }),
  ).toBeVisible();
  await expect(page.getByRole('button', { name: '쇼츠 플레이어 열기' })).toBeVisible();
  await expect(page.locator('link[rel="canonical"]')).toHaveCount(1);
  await expect(page.locator('link[rel="canonical"]')).toHaveAttribute('href', siteOrigin + url);
  await expect(page.locator('meta[property="og:image"]')).toHaveAttribute(
    'content',
    siteOrigin + '/images/cards/sangjaeseo-sori-na.jpg',
  );
  const preview = await request.get('/images/cards/sangjaeseo-sori-na.jpg');
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
});

test('the published folded whale story shows the correct outside pages and independent share image', async ({
  page,
  request,
}) => {
  const url = '/cards/cheot-jange-gorae';
  await page.goto('/stories');
  await page.getByRole('link', { name: '첫 장에 고래가 나와' }).click();
  await expect(page).toHaveURL(url);
  await expect(page.getByRole('heading', { name: '첫 장에 고래가 나와', level: 1 })).toBeVisible();
  await expect(page.getByText(/바깥면 왼쪽이 4쪽, 오른쪽이 1쪽/)).toBeVisible();
  await expect(page.getByText(/아까 지나친 물결을 짚었어요/)).toBeVisible();
  await expect(
    page.getByRole('heading', { name: '빈 종이를 먼저 접어 쪽번호를 쓰고, 펼친 모양대로 그림을 놓기' }),
  ).toBeVisible();
  await expect(page.getByRole('button', { name: '쇼츠 플레이어 열기' })).toBeVisible();
  await expect(page.locator('link[rel="canonical"]')).toHaveCount(1);
  await expect(page.locator('link[rel="canonical"]')).toHaveAttribute('href', siteOrigin + url);
  await expect(page.locator('meta[property="og:image"]')).toHaveAttribute(
    'content',
    siteOrigin + '/images/cards/cheot-jange-gorae.jpg',
  );
  const preview = await request.get('/images/cards/cheot-jange-gorae.jpg');
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
});

test('the rice-ball story keeps its own share image and the actual published player', async ({
  page,
  request,
}) => {
  const url = '/cards/gimman-ssok-beotgyeosseo';
  await page.goto('/stories');
  await page.getByRole('link', { name: '김만 쏙 벗겼어?' }).click();
  await expect(page).toHaveURL(url);
  await expect(page.getByRole('heading', { name: '김만 쏙 벗겼어?', level: 1 })).toBeVisible();
  await expect(page.getByText(/그 소리를 엄마에게 음성 메시지로 보냈어요/)).toBeVisible();
  await expect(
    page.getByRole('heading', { name: '마른 김을 작은 통에 따로 담고, 먹기 직전에 주먹밥을 감싸기' }),
  ).toBeVisible();
  await expect(page.getByRole('button', { name: '쇼츠 플레이어 열기' })).toBeVisible();
  await expect(page.locator('iframe.shorts-player')).toHaveCount(0);
  await expect(page.locator('link[rel="canonical"]')).toHaveCount(1);
  await expect(page.locator('link[rel="canonical"]')).toHaveAttribute('href', siteOrigin + url);
  const image = '/images/cards/gimman-ssok-beotgyeosseo.jpg';
  await expect(page.locator('meta[property="og:image"]')).toHaveAttribute('content', siteOrigin + image);
  const preview = await request.get(image);
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
});

test('the model doorway story has its own canonical, share image and scheduled video boundary', async ({
  page,
  request,
}) => {
  const url = '/cards/muni-banbakke-an-yeollyeo';
  await page.goto('/stories');
  await page.getByRole('link', { name: '문이 반밖에 안 열려' }).click();
  await expect(page).toHaveURL(url);
  await expect(page.getByRole('heading', { name: '문이 반밖에 안 열려', level: 1 })).toBeVisible();
  await expect(page.getByText(/작은 관람객의 눈높이에서 모형 사진/)).toBeVisible();
  await expect(
    page.getByRole('heading', {
      name: '모형 문을 끝까지 열어 보고, 문이 지나는 자리 밖으로 받침대 옮기기',
    }),
  ).toBeVisible();
  await expect(page.getByRole('button', { name: '쇼츠 플레이어 열기' })).toHaveCount(0);
  await expect(page.locator('iframe.shorts-player')).toHaveCount(0);
  await expect(page.locator('link[rel="canonical"]')).toHaveCount(1);
  await expect(page.locator('link[rel="canonical"]')).toHaveAttribute('href', siteOrigin + url);
  const image = '/images/cards/muni-banbakke-an-yeollyeo.jpg';
  await expect(page.locator('meta[property="og:image"]')).toHaveAttribute('content', siteOrigin + image);
  const preview = await request.get(image);
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
});

test('the desk lamp story has canonical metadata, a share image and a private publication boundary', async ({
  page,
  request,
}) => {
  const path = '/cards/bul-kyeonneunde-wae-deo-an-boyo';
  await page.goto('/stories');
  await page.getByRole('link', { name: '불 켰는데 왜 더 안 보여?' }).click();
  await expect(page).toHaveURL(path);
  await expect(page.getByRole('heading', { name: '불 켰는데 왜 더 안 보여?', level: 1 })).toBeVisible();
  await expect(page.getByText(/아빠는 책상 대신 벽에 토끼 손그림자를 만들었어요/)).toBeVisible();
  await expect(
    page.getByRole('heading', {
      name: '연필을 쥔 손으로 써 보고, 손 그림자가 가리면 스탠드를 반대편으로 옮기기',
    }),
  ).toBeVisible();
  await expect(page.getByRole('button', { name: '쇼츠 플레이어 열기' })).toHaveCount(0);
  await expect(page.locator('iframe.shorts-player')).toHaveCount(0);
  await expect(page.locator('link[rel="canonical"]')).toHaveCount(1);
  await expect(page.locator('link[rel="canonical"]')).toHaveAttribute('href', siteOrigin + path);
  const image = '/images/cards/bul-kyeonneunde-wae-deo-an-boyo.jpg';
  await expect(page.locator('meta[property="og:image"]')).toHaveAttribute('content', siteOrigin + image);
  const preview = await request.get(image);
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
});

test('the swallow print card lists its practice and share image before video publication', async ({
  page,
  request,
}) => {
  const path = '/cards/jebi-kkori-hanjjogi-eopseo';
  await page.goto('/stories');
  await page.getByRole('link', { name: '제비 꼬리 한쪽이 없어' }).click();
  await expect(page).toHaveURL(path);
  await expect(page.getByRole('heading', { name: '제비 꼬리 한쪽이 없어', level: 1 })).toBeVisible();
  await expect(page.getByText(/나무 숟가락 뒷면으로 꼬리 자리를 눌렀어요/)).toBeVisible();
  await expect(
    page.getByRole('heading', {
      name: '마지막 종이에 찍기 전, 자투리 종이로 시험 인쇄해 덜 찍힌 곳을 눌러 보기',
    }),
  ).toBeVisible();
  await expect(page.getByRole('button', { name: '쇼츠 플레이어 열기' })).toHaveCount(0);
  await expect(page.locator('iframe.shorts-player')).toHaveCount(0);
  const canonical = page.locator('head link[rel="canonical"]');
  await expect(canonical).toHaveCount(1);
  await expect(canonical).toHaveAttribute('href', siteOrigin + path);
  const image = '/images/cards/jebi-kkori-hanjjogi-eopseo.jpg';
  await expect(page.locator('meta[property="og:image"]')).toHaveAttribute('content', siteOrigin + image);
  const preview = await request.get(image);
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
});

test('the camera consent card opens from Stories and keeps an unpublished video private', async ({
  page,
  request,
}) => {
  const path = '/cards/eomma-na-jigeum-jjingneun-geoya';
  await page.goto('/stories');
  await page.getByRole('link', { name: '엄마, 나 지금 찍는 거야?' }).click();
  await expect(page).toHaveURL(path);
  await expect(page.getByRole('heading', { name: '엄마, 나 지금 찍는 거야?', level: 1 })).toBeVisible();
  await expect(page.getByText(/엄마는 영상을 지우고 휴대폰을 엎었어요/)).toBeVisible();
  await expect(
    page.getByText(/먼저 허락을 구하고, 엄마 손과 엄마가 만든 토끼 케이크만 찍었어요/),
  ).toBeVisible();
  await expect(
    page.getByRole('heading', { name: '결과를 확인하는 순간을 찍어도 되는지 먼저 묻기' }),
  ).toBeVisible();
  await expect(page.getByRole('button', { name: '쇼츠 플레이어 열기' })).toHaveCount(0);
  await expect(page.locator('iframe.shorts-player')).toHaveCount(0);
  const canonical = page.locator('head link[rel="canonical"]');
  await expect(canonical).toHaveCount(1);
  await expect(canonical).toHaveAttribute('href', siteOrigin + path);
  const image = '/images/cards/eomma-na-jigeum-jjingneun-geoya.jpg';
  await expect(page.locator('meta[property="og:image"]')).toHaveAttribute('content', siteOrigin + image);
  const preview = await request.get(image);
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
});

test('the festival portfolio card keeps the two photos and published metadata together', async ({
  page,
  request,
}) => {
  const episodePath = '/cards/bungeoppang-chukjeneun-wae-ppaesseo';
  await page.goto('/stories');
  await page.getByRole('link', { name: '붕어빵 축제는 왜 뺐어?' }).click();
  await expect(page).toHaveURL(episodePath);
  await expect(page.getByRole('heading', { name: '붕어빵 축제는 왜 뺐어?', level: 1 })).toBeVisible();
  await expect(
    page.getByText(/첫 사진 속 다인은 번호표를 쥐고도 주문대에서 또 동전을 꺼내고 있었어요/),
  ).toBeVisible();
  await expect(page.getByText(/안내 표지와 붕어 그림 옆에 각자 이름을 적었어요/)).toBeVisible();
  await expect(
    page.getByRole('heading', { name: '팀 작업에서 내가 바꾼 부분을 전후 사진 두 장으로 보여 주기' }),
  ).toBeVisible();
  await expect(page.getByRole('button', { name: '쇼츠 플레이어 열기' })).toHaveCount(0);
  await expect(page.locator('iframe.shorts-player')).toHaveCount(0);
  const canonical = page.locator('head link[rel="canonical"]');
  await expect(canonical).toHaveCount(1);
  await expect(canonical).toHaveAttribute('href', siteOrigin + episodePath);
  await expect(page.locator('meta[property="og:description"]')).toHaveAttribute(
    'content',
    /난 그거 보고 한 번에 찾았어/,
  );
  const image = '/images/cards/bungeoppang-chukjeneun-wae-ppaesseo.jpg';
  await expect(page.locator('meta[property="og:image"]')).toHaveAttribute('content', siteOrigin + image);
  const preview = await request.get(image);
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
});

test('the stopwatch card explains the different times and keeps its video unpublished', async ({
  page,
  request,
}) => {
  const episodePath = '/cards/appa-nae-poneun-il-bun-neomeosseo';
  await page.goto('/stories');
  await page.getByRole('link', { name: '아빠, 내 폰은 1분 넘었어' }).click();
  await expect(page).toHaveURL(episodePath);
  await expect(page.getByRole('heading', { name: '아빠, 내 폰은 1분 넘었어', level: 1 })).toBeVisible();
  await expect(page.getByText(/휴대폰에는 1분 14초가, 아빠의 초시계에는 52초가 찍혔어요/)).toBeVisible();
  await expect(page.getByText(/58초\. 수아는 그제야 아빠가 숨까지 참고 있는 걸 봤어요/)).toBeVisible();
  await expect(
    page.getByRole('heading', { name: '자기소개를 멈칫한 시간까지 재고, 겹치는 말은 덜어 내기' }),
  ).toBeVisible();
  await expect(page.getByRole('button', { name: '쇼츠 플레이어 열기' })).toHaveCount(0);
  await expect(page.locator('iframe.shorts-player')).toHaveCount(0);
  const canonical = page.locator('head link[rel="canonical"]');
  await expect(canonical).toHaveCount(1);
  await expect(canonical).toHaveAttribute('href', siteOrigin + episodePath);
  await expect(page.locator('meta[property="og:description"]')).toHaveAttribute(
    'content',
    /아빤 그게 듣고 싶어/,
  );
  const image = '/images/cards/appa-nae-poneun-il-bun-neomeosseo.jpg';
  await expect(page.locator('meta[property="og:image"]')).toHaveAttribute('content', siteOrigin + image);
  const preview = await request.get(image);
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
});

test('the dumpling card explains the two filling shapes and keeps its video unpublished', async ({
  page,
  request,
}) => {
  const episodePath = '/cards/eomma-mandureul-wae-da-gallasseo';
  await page.goto('/stories');
  await page.getByRole('link', { name: '엄마, 만두를 왜 다 갈랐어?' }).click();
  await expect(page).toHaveURL(episodePath);
  await expect(page.getByRole('heading', { name: '엄마, 만두를 왜 다 갈랐어?', level: 1 })).toBeVisible();
  await expect(page.getByText(/엄마가 김치를 집던 젓가락 자국이었어요/)).toBeVisible();
  await expect(page.getByText(/찐 부추만두 하나는 아빠의 파란 도시락에/)).toBeVisible();
  const action = '부추만두는 양 끝을 붙여 둥글게, 김치만두는 반달로 빚기';
  await expect(page.getByRole('heading', { name: action })).toBeVisible();
  await expect(page.getByRole('radio', { name: action, exact: true })).toBeChecked();
  await expect(page.getByRole('button', { name: '쇼츠 플레이어 열기' })).toHaveCount(0);
  await expect(page.locator('iframe.shorts-player')).toHaveCount(0);
  const canonical = page.locator('head link[rel="canonical"]');
  await expect(canonical).toHaveCount(1);
  await expect(canonical).toHaveAttribute('href', siteOrigin + episodePath);
  await expect(page.locator('meta[property="og:description"]')).toHaveAttribute(
    'content',
    /내 접시에도 하나 줄래/,
  );
  const image = '/images/cards/eomma-mandureul-wae-da-gallasseo.jpg';
  await expect(page.locator('meta[property="og:image"]')).toHaveAttribute('content', siteOrigin + image);
  const preview = await request.get(image);
  expect(preview.ok()).toBe(true);
  expect(preview.headers()['content-type']).toContain('image/jpeg');
});

const recentStoryCards = [
  {
    slug: 'oppa-haebaragi-eodi-isseo',
    title: '오빠, 해바라기 어디 있어?',
    action: '꽃송이와 리본 매듭이 같은 쪽을 보게 묶고 한 장 찍어 보기',
    clues: [
      '해바라기는 초록 꽃받침을 보이고 있었어요',
      '마음 놓고 웃는 민재가 같이 나왔어요',
      '윤서는 그 사진을 즐겨찾기에 넣었어요',
    ],
    shareMessage: /이 사진은 내가 간직할래/,
  },
  {
    slug: 'majimak-han-bari-jallyeosseo',
    title: '마지막 한 발이 잘렸어',
    action: '마지막 자세까지 먼저 해 보고 손끝과 발끝이 들어오게 카메라 놓기',
    clues: [
      '영상 속 손은 마지막 박자까지 움직였어요',
      '뻗은 손끝과 발끝이 한 화면에 들어왔어요',
      '엄마가 박수를 한 번 쳤어요',
    ],
    shareMessage: /이제 박수 쳐도 돼/,
  },
  {
    slug: 'beoteoga-eotteoke-ibaek-geuraemiya',
    title: '버터가 어떻게 이백 그램이야?',
    action: '빈 그릇을 저울에 올리고 영점을 맞춘 뒤 재료의 무게 재기',
    clues: ['그릇이 120g이었어요', '버터만 80g이었어요'],
    shareMessage: /첫 쿠키는 아빠 거야/,
  },
  {
    slug: 'eomma-jipeoga-an-umjigyeo',
    title: '엄마, 지퍼가 안 움직여',
    action: '지퍼를 조금 되돌리고 끼인 안감을 편 뒤 천천히 다시 닫기',
    clues: ['청록색 안감이 조금 끼어 있었어요', '빨간 실로 놓은 엄마 이름'],
    shareMessage: /엄마가 만든 가방 들고 갈래/,
  },
  {
    slug: 'nae-takja-wae-yeogiseoman-heundeullyeo',
    title: '내 탁자, 왜 여기서만 흔들려?',
    action: '흔들리는 탁자를 평평한 곳으로 옮겨 다리와 바닥 중 어디가 문제인지 확인하기',
    clues: ['틈은 아까 그 파란 타일 곁에 남았어요', '탁자도 이파리도 가만히 있었어요'],
    shareMessage: /아빠 화분, 여기 올려도 되지/,
  },
  {
    slug: 'na-ajik-mal-an-kkeunnasseo',
    title: '나 아직 말 안 끝났어',
    action: '상대 대사가 끝나면 마지막 말에 맞춰 한 줄 받아주기',
    clues: ['수민이 대사를 끝낼 때까지 기다렸어요', '하은은 무대에 남은 의자를 끌어 왔어요'],
    shareMessage: /그래\. 여기 앉자/,
  },
  {
    slug: 'oenjjogi-du-jjagindeyo',
    title: '이거 왼쪽이 두 짝인데요?',
    action: '신발을 상자에 담기 전에 양쪽의 L·R과 사이즈를 함께 확인하기',
    clues: ['두 신발에 모두 왼쪽을 뜻하는 L이 적혀 있었어요', 'L·R과 240 표기를 함께 확인했어요'],
    shareMessage: /먼저 양쪽 다 신어 보세요/,
  },
  {
    slug: 'eomma-geu-chaek-jamkkanman',
    title: '엄마, 그 책 잠깐만',
    action: '책을 건네기 전에 책장을 넘겨 사이에 남은 사진이나 메모를 꺼내기',
    clues: [
      '할머니 옆에 바짝 붙어 웃으며 찍은 즉석사진이 나왔어요',
      '엄마가 내민 상자에는 책만 다시 넣었어요',
    ],
    shareMessage: /사진은 내가 갖고 있을래/,
  },
  {
    slug: 'nae-iryeokseoro-jeonhwahae-bwa',
    title: '내 이력서로 전화해 봐',
    action: '제출할 이력서에 적힌 번호로 시험 전화를 걸어 내 폰이 울리는지 확인하기',
    clues: [
      '마지막 두 자리를 이력서에 거꾸로 적었다는 걸 발견했어요',
      '이번에는 지안의 폰이 울렸어요',
      '방금 확인한 새 이력서를 박람회에 가져갔어요',
    ],
    shareMessage: /이번에도 종이만 보고 걸어 봐 줄래/,
  },
  {
    slug: 'ne-sigan-da-bakkwo',
    title: '네 시간 다 바꿔?',
    action: '바꿔야 할 시간과 내가 대신 일할 시간을 같이 적어 제안하기',
    clues: [
      '오후 한 시부터 세 시까지면 된다고 적었어요',
      '저녁 여섯 시부터 여덟 시까지는 자신이 맡겠다고 했어요',
      '점장이 확인해 준 근무표를 두 사람이 붙여 놓았어요',
      '오후 한 시에 준호가 카운터를 맡자',
    ],
    shareMessage: /고마워\. 여섯 시엔 내가 올게/,
  },
  {
    slug: 'appa-wonboneneun-buchiji-ma',
    title: '아빠, 원본에는 붙이지 마',
    action: '말아 갈 그림은 겉종이로 한 번 감싸고 테이프를 겉종이끼리만 붙이기',
    clues: [
      '파란 별의 한쪽 끝이 딸려 나왔어요',
      '겹친 겉종이끼리만 붙였어요',
      '파란 별 다섯 꼭짓점이 그대로 펼쳐졌어요',
    ],
    shareMessage: /별 다섯 꼭짓점, 다 왔네/,
  },
  {
    slug: 'eonni-hanjjokman-deullyeo',
    title: '언니, 한쪽만 들려',
    action: '제출 영상을 이어폰 한쪽씩 들어 목소리와 반주가 양쪽에 들리는지 확인하기',
    clues: [
      '왼쪽 이어폰에서는 반주만, 오른쪽에서는 언니 목소리만 들린다고 했어요',
      '반주와 목소리의 좌우 위치를 가운데로 맞췄어요',
      '두 쪽에서 모두 반주와 목소리가 함께 나오자',
      '그 영상 파일을 제출본으로 저장했어요',
    ],
    shareMessage: /왼쪽도 오른쪽도 언니 목소리랑 반주가 같이 들려/,
  },
  {
    slug: 'naeireun-na-an-kkaewodo-dwae',
    title: '내일은 나 안 깨워도 돼',
    action: '알람을 침대에서 손이 닿지 않는 곳에 두기',
    clues: [
      '알람을 방 건너편 책상 위로 옮겼어요',
      '발을 바닥에 짚고 책상까지 걸어가 직접 껐어요',
      '엄마 방문 앞을 조용히 지나 연습 가방을 들고 나갔어요',
    ],
    shareMessage: /내일은 알람 듣고 내가 일어날게/,
  },
  {
    slug: 'halmeoni-useum-eodi-gasseo',
    title: '할머니 웃음 어디 갔어?',
    action: '편집 전후를 이어 듣고 그 사람다운 숨이나 웃음을 한 번 남겨 보기',
    clues: [
      '할머니가 웃던 소리도 함께 없어졌어요',
      '할머니가 살짝 숨을 들이쉬고 웃은 부분을 되살렸어요',
      '할머니가 자기 이야기 같다고 했어요',
    ],
    shareMessage: /응, 이게 내 얘기지/,
  },
  {
    slug: 'igeo-bada-anindeyo',
    title: '이거 바다 아닌데요',
    action: '그림에 이름표를 붙이기 전에 그린 사람에게 제목을 물어보기',
    clues: [
      '비 오는 저녁에 아빠가 타고 오는 버스의 창문이었어요',
      '다온이 말한 그대로 ‘아빠 오는 버스’를 적어 같은 자리에 걸었어요',
    ],
    shareMessage: /다온아, 어떤 제목을 붙이고 싶어/,
  },
  {
    slug: 'eomma-nae-geon-jomyeongiya',
    title: '엄마, 내 건 조명이야',
    action: '체험 칸에 표시하기 전에 아이에게 뭐가 궁금한지 묻고 펜 건네기',
    clues: [
      '그림을 본 엄마가 어느 자리가 궁금한지 묻고 펜을 건넸어요',
      '조명실에 큐가 오자 서진은 손으로 페이더를 올렸어요',
    ],
    shareMessage: /엄마, 불 켜지면 의자가 다르게 보이잖아/,
  },
  {
    slug: 'nae-geulssiga-ttukkeonge-buteosseo',
    title: '내 글씨가 뚜껑에 붙었어',
    action: '케이크를 포장하기 전, 옆에서 크림과 뚜껑 사이에 틈이 있는지 확인하기',
    clues: [
      '마지막 ‘워’는 뚜껑 안쪽에 붙어 있었어요',
      '높은 뚜껑을 씌우니 크림 위로 틈이 남았어요',
      '소라가 그 케이크를 아빠에게 건넸어요',
    ],
    shareMessage: /아빠, 고마워/,
  },
  {
    slug: 'eommaneun-sonman-nawasseo',
    title: '엄마는 손만 나왔어',
    action: '사진 찍는 사람 자리도 남겨 두고 10초 타이머로 함께 찍기',
    clues: [
      '엄마의 초록 체크 소매와 손만 남아 있었어요',
      '엄마가 10초 타이머를 누르고 그 자리로 왔어요',
      '두 사람의 사진을 폰 잠금화면에 남겼어요',
    ],
    shareMessage: /이번엔 엄마 얼굴도 넣고 싶어/,
  },
  {
    slug: 'nae-ireumdo-yeope-sseo-jwo',
    title: '내 이름도 옆에 써 줘',
    action: '함께 만든 물건에 각자 맡은 일과 이름을 나란히 적기',
    clues: [
      '손잡이에 노란 X 박음질을 한 연우',
      '‘도안 민서’, ‘손잡이 박음질 연우’를 적은 새 표를 세웠어요',
      '연우가 노란 실을 집고 새 견본을 건넸어요',
    ],
    shareMessage: /내 이름도 옆에 써 줘/,
  },
  {
    slug: 'halmeoni-mul-tto-jusyeosseoyo',
    title: '할머니, 물 또 주셨어요?',
    action: '화분에 마지막으로 물 준 날짜와 사람을 적어 두기',
    clues: [
      '자기는 받침만 비웠다고 했어요',
      '지안은 화분 앞에 작은 팻말을 세웠어요',
      '오늘 날짜와 할머니 이름을 본 지안은 주전자를 내려놓고',
    ],
    shareMessage: /우리, 날짜랑 이름 적어 둘까요/,
  },
  {
    slug: 'i-gilliro-mukkyeo',
    title: '이 길이로 묶여?',
    action: '머리를 자르기 전에 평소처럼 묶어 보고 남길 길이를 함께 짚기',
    clues: [
      '혜정 이모의 턱선에 빗을 댔어요',
      '고무줄 아래로 남은 머리끝을 보고 어느 길이까지 남길지 손으로 짚었어요',
      '같은 초록 고무줄로 잔머리까지 모아 묶고',
    ],
    shareMessage: /이 길이로 묶여/,
  },
  {
    slug: 'appa-sonen-neomu-jaga',
    title: '아빠 손엔 너무 작아',
    action: '머그 손잡이를 만들기 전에 쓸 사람 손가락에 종이 고리를 맞춰 보기',
    clues: [
      '아빠는 검지만 넣고 중지는 밖에서 컵 몸통을 받쳤어요',
      '고리에 표시한 크기를 실제 흙 손잡이에 옮겼어요',
      '아빠는 몸통에서 손을 떼고 손잡이만 잡아 들어 올렸어요',
    ],
    shareMessage: /아빠 손엔 너무 작아/,
  },
  {
    slug: 'yeonghwaneun-oneul-naerindae',
    title: '영화는 오늘 내린대',
    action: '미뤄 둔 약속 옆에 오늘 가능한 시간을 적고 함께 가기',
    clues: [
      '동네 극장 영화는 오늘 10시 20분이 마지막이었어요',
      '봉투의 ‘취업하면’ 옆에 ‘오늘 10:20’을 적고 두 장의 영화 관람권을 꺼냈어요',
      '영화에서 노란 우산이 뒤집히자 미영이 먼저 웃었고, 태수도 곁에서 웃었어요',
    ],
    shareMessage: /엄마, 오늘 그냥 보자/,
  },
  {
    slug: 'na-jinjja-salsal-chyeosseo',
    title: '나 진짜 살살 쳤어',
    action: '서로 자리를 바꿔 소리를 듣고, 다른 받침에서 같은 박자 다시 쳐 보기',
    clues: [
      '도윤은 서린 자리에서 같은 박자를 듣고 물컵에 생긴 잔물결을 보았어요',
      '식탁 옆 스툴에 접은 남색 수건을 깔고 같은 네 박자를 쳤어요',
      '서린은 다음 장을 넘기고 도윤은 마지막 박자를 마쳤어요',
    ],
    shareMessage: /우리 자리 바꿔 볼래/,
  },
  {
    slug: 'myeonjeoppyoga-wae-gyuri-dwaetji',
    title: '내 면접표가 왜 귤이 됐지?',
    action: '똑같은 외투가 걸려 있을 땐 내 옷 지퍼에 눈에 띄는 리본 묶기',
    clues: [
      '다은이 검정 패딩 주머니에서 꺼낸 건 귤 한 개였어요',
      '반대쪽 주머니에서 두 번째 귤이 나오고',
      '다은이 자기 패딩 지퍼에 빨간 리본을 묶자 청년이 귤 한 개를 다시 내밀었어요',
    ],
    shareMessage: /이번엔 진짜 제 거죠/,
  },
  {
    slug: 'appa-da-samyeon-eotteokhae',
    title: '아빠, 다 사면 어떡해',
    action: '작품을 응원할 때 가장 마음에 드는 한 점을 골라 그 이유를 말해 주기',
    clues: [
      '아빠가 남은 엽서를 몽땅 집어 들었어요',
      '빨간 벙어리장갑과 파란 버스 중에서 버스 한 장을 골랐어요',
      '뒷면에 “수아야, 오늘은 같이 집에 가자.”라고 썼어요',
      '둘은 오랜만에 그 버스 맨 뒷자리에 앉았어요',
    ],
    shareMessage: /딱 한 장만 고르면, 아빠는 이거야/,
  },
  {
    slug: 'goyangi-jom-boyeo-jwo',
    title: '고양이 좀 보여 줘',
    action: '제출 전 다른 계정으로 포트폴리오 링크 열어 보기',
    clues: [
      '일러스트 스튜디오 지원 마감까지 십 분',
      '친구 폰에는 ‘액세스 요청’만 나왔어요',
      '제출할 파일 하나만 링크로 볼 수 있게 바꿨어요',
      '빨간 동그란 안경을 쓴 고양이가 나타났어요',
    ],
    shareMessage: /야, 이거 나잖아/,
  },
  {
    slug: 'sajangnim-du-myeong-yeyak',
    title: '사장님, 두 명 예약했는데요',
    action: '설거지를 맡겠다고 말하고 가족과 함께 첫술 뜨기',
    clues: [
      '잔치국수를 두 그릇 달랬어요',
      '딸이 건너편 의자를 빼 주며',
      '아직 앞치마 매고 있는데요',
      '딸과 마주 앉아 첫 젓가락을 같이 들었어요',
    ],
    shareMessage: /설거지는 내가 할게\. 우리 같이 먹자/,
  },
  {
    slug: 'santa-suyeom-jom-naeryeoyo',
    title: '산타, 수염 좀 내려요',
    action: '입 모양을 볼 수 있게 가린 물건을 치우고 눈높이를 맞춰 말하기',
    clues: [
      '앞줄에 앉은 아이가 마지막 퀴즈를 멈췄어요',
      '민규가 수염을 벗고 아이와 눈높이를 맞춰',
      '천도복숭아!',
      '곰 인형에게 딱 맞았어요',
    ],
    shareMessage: /아까 그 문제, 한 번만 더 내 주세요/,
  },
  {
    slug: 'sajin-han-jang-eodi-gasseo',
    title: '사진 한 장 어디 갔어?',
    action: '사진 뒷면에 날짜와 그날 있었던 일 한 줄 적기',
    clues: [
      '봉투엔 다섯 장밖에 없었어요',
      '아빠가 내 앞니 뺀 날',
      '아빠가 내 사진 훔친 날',
      '두 장 다 지갑에 넣어 달랬어요',
    ],
    shareMessage: /어릴 적 나랑 지금의 내가 나란히 있으면 좋겠어/,
  },
  {
    slug: 'myeonjeopgwani-chaeksang-mite',
    title: '면접관이 책상 밑에 있어요',
    action: '강아지가 뒷걸음치면 손을 거두고 옆으로 앉아 기다리기',
    clues: [
      '두부는 책상 밑으로 쏙 들어갔어요',
      '소희는 손을 거두고 옆으로 앉아 이력서를 읽었어요',
      '두부가 다른 앞발도 올렸어요',
      '셋이 동네를 한 바퀴 걸으며 봤어요',
    ],
    shareMessage: /나 여기 앉아 있을게\. 천천히 와/,
  },
  {
    slug: 'gisanim-oneureun-sonnim',
    title: '기사님, 오늘은 손님 할래요',
    action: '응원이 부담될 때, 무엇을 보면 어떤 마음이 드는지 말하기',
    clues: [
      '아빠가 운전하는 막차에서 지우는 집 앞 정류장을 그냥 지나쳤어요',
      '지우는 빨간 버스 모양 명함꽂이를 가리켰어요',
      '그 빈자리만 보면 자꾸 미안해진대요',
      '아빠 딸 김지우',
      '지갑에도 넣게요',
    ],
    shareMessage: /아빠, 내 첫 명함이야\. 잘 부탁드립니다/,
  },
  {
    slug: 'tokkiga-danggeuneul-baeteosseo',
    title: '토끼가 당근을 뱉었어',
    action: '거꾸로 움직이는 구간의 사진 번호를 확인하고 그 부분만 순서 바꾸기',
    clues: [
      '애니메이션과 지원 마감 10분 전',
      '사진 번호가 24, 23, 22로 줄어들었어요',
      '민재는 먹는 구간의 사진만 골라 순서를 바꿨어요',
      '옆에서 누나가 진짜 당근을 베어 물었거든요',
    ],
    shareMessage: /누나 덕에 토끼가 아침 먹었어\. 나도 이제 먹으러 갈게/,
  },
  {
    slug: 'nega-wae-deo-hwanasseo',
    title: '네가 왜 더 화났어?',
    action: '사진을 찍을 때 웃기 힘든 친구에게 지금 기분대로 찍자고 말하기',
    clues: [
      '내일 부산으로 이사 가는 단짝 소라와 네 컷 사진을 찍으러 갔어요',
      '두 번째 사진을 보니 소라가 다은보다 더 씩씩대고 있었어요',
      '다은이 연습할 때마다 면접관을 맡아 준 게 소라였거든요',
      '부산엔 언제 놀러 오실 겁니까?',
      '마지막 사진엔 두 사람이 눈을 꼭 감고 웃고 있었어요',
    ],
    shareMessage: /면접관님, 이번 주말에 봬요\. 이번엔 제가 부산으로 갈게요/,
  },
  {
    slug: 'appa-yae-oedongiya',
    title: '아빠, 얘 외동이야',
    action: '그림자가 둘로 보이면 조명을 하나씩 꺼 보기',
    clues: [
      '아기 코끼리는 하나만 오렸는데, 막 위에 두 마리가 걸어가고 있었어요',
      '손전등만 꺼 달라고 하자 한 마리가 사라졌어요',
      '나가려는 아빠한테 유나가 큰 코끼리를 건넸어요',
      '대답은 코로 해야지',
      '이번엔 두 코가 딱 맞닿았어요',
    ],
    shareMessage: /아빠, 코끝이 딱 맞닿는 거 봤어\? 나 그 장면이 제일 좋아/,
  },
  {
    slug: 'eomma-beolsseo-mun-dadasseo',
    title: '엄마, 벌써 문 닫았어?',
    action: '팻말을 붙인 뒤 문을 여닫고 밖에서 다시 읽어 보기',
    clues: [
      '면접에서 떨어진 준호가 엄마 국숫집 앞에 섰어요',
      '엄마 쪽에선 팻말에 ‘영업 중’이라고 적혀 있었어요',
      '문을 여는 순간, 바람에 또 뒤집혔어요',
      '팻말 아래 두 귀퉁이를 테이프로 붙이고',
      '이번엔 문을 여닫아도 ‘영업 중’이 그대로였어요',
      '첫 손님에게 창가 자리를 내줬어요',
    ],
    shareMessage: /엄마, 나 오늘 창가 자리로 줘\. 국수 먹으면서 얘기할게/,
  },
  {
    slug: 'nun-jom-namgyeo-notji',
    title: '눈 좀 남겨 놓지!',
    action: '화면 속 발이 땅에 닿을 때만 전분 봉지를 눌러 녹음해 보기',
    clues: [
      '아빠가 집 앞 눈을 말끔히 쓸어 버렸어요',
      '트럭 경적이 섞여 있었어요',
      '아빠 손에 들린 건 감자 전분 봉지였어요',
      '장갑을 주우려고 멈춘 아이가 그제야 보였어요',
      '서윤이는 두 발짝만 담아 보냈어요',
    ],
    shareMessage: /아빠, 난 발만 봤는데 아빤 장갑까지 봤네\. 다음 영화도 같이 볼래/,
  },
  {
    slug: 'uri-jip-bureun-wae-kkeosseo',
    title: '우리 집 불은 왜 껐어?',
    action: '옅은 색이 사라지면 원화와 사진 모드로 찍은 이미지를 나란히 비교해 보기',
    clues: [
      '미대 입시 작품을 스캔한 민재에게',
      '꼭대기 층 창문 하나가 연노랑이었어요',
      '문서로 스캔한 화면에서는 그 칸만 하얬어요',
      '사진 모드로 다시 찍어 원화와 나란히 놓자',
      '네가 골목에 들어오면 한 번씩 올려다보잖아',
      '그거 봤어?',
      '너만 창문 보니?',
      '나 왔으니까, 이제 꺼도 돼',
    ],
    shareMessage: /밤마다 저 창문부터 찾았어\. 할머니, 나 기다려 줘서 고마워/,
  },
  {
    slug: 'appa-geogin-chilhaji-ma',
    title: '아빠, 거긴 칠하지 마',
    action: '종이 끝을 바닥에 맞추고 키 표시 옆에 이름과 날짜 쓰기',
    clues: [
      '이삿날 현관에서 아빠의 롤러를 잡았어요',
      '어릴 적 지우가 적은 ‘아빠 41살’',
      '반투명 종이 끝을 바닥에 맞대고',
      '두 이름과 날짜를 옮겨 적었어요',
      '아빠가 슬쩍 뒤꿈치를 드는 바람에',
    ],
    shareMessage: /내 키만 남긴 줄 알았는데, 맨 위에 아빠가 서 있었어/,
  },
  {
    slug: 'wanggwani-mareul-hane',
    title: '왕관이 말을 하네?',
    action: '공연 전 맨 앞줄에 앉아 인형 얼굴이 보이는지 확인하기',
    clues: [
      '도서관 강사 면접에서 인형극을',
      '준우가 일어서자 금빛 왕관 아래로 사자 얼굴이 나타났어요',
      '다시 방석에 앉으니 왕관만 동동 떠다녔어요',
      '동생한테 인형을 맡기고 같은 자리에 앉아 봤어요',
      '성벽을 뽑아 입구 옆에 세우자',
      '맨 앞줄에서 사자 코끝까지 보였어요',
      '누나랑 똑같이 생기셨습니다!',
      '저놈을 잡아라!',
    ],
    shareMessage: /다음 공연도 맨 앞줄은 비워 둘게\. 네가 내 첫 관객이니까/,
  },
  {
    slug: 'nae-eolgureul-wae-beoryeo',
    title: '내 얼굴을 왜 버려?',
    action: '지난 달력에서 간직하고 싶은 그림을 오려 냉장고에 붙이기',
    clues: [
      '수아가 삼월에 멈춘 달력을 빼 들자',
      '삼월 달력 위에는 수아가 그린 엄마가 있었어요',
      '짝짝이로 그린 두 눈만 보였어요',
      '엄마가 그림 속 국자를 똑같이 들었어요',
      '정말 한쪽 눈이 쏙 감겼어요',
      '냉장고에 붙이고 스케치북을 폈어요',
      '방금 그 웃음이요',
    ],
    shareMessage: /엄마, 그때처럼 한 번만 더 웃어 줘\. 오늘은 그 웃음부터 그릴래\./,
  },
  {
    slug: 'i-jong-wae-an-ullyeo',
    title: '이 종, 왜 안 울려?',
    action: '가족에게 부탁해 매일 듣던 인사 한마디를 녹음해 두기',
    clues: [
      '세탁소의 마지막 밤',
      '주황색 귀마개가 끼어 있었어요',
      '화상 면접을 보던 날',
      '귀마개를 빼고 종을 다시 걸었어요',
      '아빠에게 허락을 구한 뒤',
      '어, 우리 아들 왔네.',
      '그 목소리를 다시 틀었어요',
    ],
    shareMessage: /아빠, 종이 울리면 그 뒤에 꼭 들리던 말 있잖아\. 나 그게 참 좋았어\./,
  },
  {
    slug: 'oppa-haega-eopseo',
    title: '오빠, 해가 없어!',
    action: '사진에서 하늘이 하얗게 나오면 하늘을 누르고 밝기를 조금씩 낮춰 보기',
    clues: [
      '여행사에 지원할 사진을 찍으러',
      '하얀 하늘에 묻혔어요',
      '해 모양을 살짝 내렸어요',
      '오빠가 까만 그림자가 됐어요',
      '손바닥에 새해 첫 해가 내려앉았어요',
      '우리 둘이 여행 온 거, 처음이잖아',
    ],
    shareMessage: /오빠, 둘이 처음 떠난 여행에서 해까지 하나 주워 왔네. 다음엔 어디로 갈까?/,
  },
  {
    slug: 'eomma-dal-jom-jaba-bwa',
    title: '엄마, 달 좀 잡아 봐!',
    action: '모빌이 기울면 매단 끈을 무거운 쪽으로 조금씩 옮겨 보기',
    clues: [
      '공예과 면접에 가져갈 모빌',
      '달에 달린 빨간 단추',
      '엄마 잠옷에 달린 그 단추',
      '모빌을 매단 끈을 달 쪽으로 옮겼어요',
      '별이 내려가서 끈을 조금 되돌렸어요',
      '요샌 네가 자야 나도 자',
    ],
    shareMessage: /엄마, 달이랑 별이 나란히 떴어\. 오늘은 나 기다리지 말고 먼저 자\./,
  },
  {
    slug: 'son-ttemyeon-tteoreojijana',
    title: '손 떼면 떨어지잖아!',
    action: '휴대폰에서 캐릭터가 손가락에 가려지면 잡는 위치를 발밑으로 옮겨 보기',
    clues: [
      '게임 회사에 보낼 작품',
      '고양이를 찾으려고 손을 떼자',
      '오빠 손가락은 투명해',
      '고양이 발밑에 동그라미',
      '혼자서 물고기를 따낸 수아',
      '다음 판은?',
    ],
    shareMessage: /네가 한 판 더 하고 싶다고 한 게 오늘 들은 말 중에 제일 좋았어\./,
  },
];

for (const { slug, title, action, clues, shareMessage } of recentStoryCards) {
  test(`the ${slug} card preserves the story, action, and share preview`, async ({ page, request }) => {
    const episodePath = '/cards/' + slug;
    await page.goto('/stories');
    await page.getByRole('link', { name: title }).click();
    await expect(page).toHaveURL(episodePath);
    await expect(page.getByRole('heading', { name: title, level: 1 })).toBeVisible();
    for (const clue of clues) {
      await expect(page.getByText(clue)).toBeVisible();
    }
    await expect(page.getByRole('heading', { name: action })).toBeVisible();
    await expect(page.getByRole('radio', { name: action, exact: true })).toBeChecked();
    const video = episodes.find((episode) => episode.slug === slug)?.youtubeVideoId;
    await expect(page.getByRole('button', { name: '쇼츠 플레이어 열기' })).toHaveCount(video ? 1 : 0);
    await expect(page.locator('iframe.shorts-player')).toHaveCount(0);
    const canonical = page.locator('head link[rel="canonical"]');
    await expect(canonical).toHaveCount(1);
    await expect(canonical).toHaveAttribute('href', siteOrigin + episodePath);
    await expect(page.locator('meta[property="og:description"]')).toHaveAttribute('content', shareMessage);
    const image = '/images/cards/' + slug + '.jpg';
    await expect(page.locator('meta[property="og:image"]')).toHaveAttribute('content', siteOrigin + image);
    const preview = await request.get(image);
    expect(preview.ok()).toBe(true);
    expect(preview.headers()['content-type']).toContain('image/jpeg');
  });
}
