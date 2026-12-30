import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const dist = join(import.meta.dirname, '../dist/client');
const output = join(import.meta.dirname, '../.data');
const read = (name: string) => readFileSync(join(dist, name), 'utf8');
const types = { webp: 'image/webp', woff2: 'font/woff2', mp3: 'audio/mpeg' };
const template = read('index.html');
const script = template.match(/<script [^>]*src="(\/assets\/[^"]+\.js)"[^>]*><\/script>/);
const sheet = template.match(/<link [^>]*href="(\/assets\/[^"]+\.css)"[^>]*>/);
if (!script?.[1] || !sheet?.[1]) throw new Error('Vite 빌드에서 실행 파일을 찾을 수 없습니다.');
const code = read(script[1]);
if (code.includes('import(')) throw new Error('오프라인 빌드에 외부 모듈 의존성이 남아 있습니다.');
const licenses = ['Jua', 'Nunito'].map((name) => read('fonts/' + name + '-OFL.txt')).join('\n');
const html = template
  .replace(script[0], '')
  .replace(sheet[0], () => '<style>' + read(sheet[1] ?? '') + '</style>')
  .replace(/<link rel="preload" [^>]+>/g, '')
  .replace('</body>', () => '<script type="module">' + code + '</script></body>')
  .replace(
    /\/(?:art|fonts|sound)\/[\w-]+\.(webp|woff2|mp3)/g,
    (file, kind: keyof typeof types) =>
      'data:' + types[kind] + ';base64,' + readFileSync(join(dist, file)).toString('base64'),
  )
  .replace('</html>', () => '<!--\n' + licenses + '\n-->\n</html>');
mkdirSync(output, { recursive: true });
writeFileSync(join(output, 'popo-island.html'), html);
