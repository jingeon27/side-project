import { defineConfig } from 'vite';
import svgr from 'vite-plugin-svgr';

import { designs } from './src/card';

// Link previews are fetched before JavaScript runs. Only the public illustration varies.
export default defineConfig({
  plugins: [
    svgr(),
    {
      name: 'card-previews',
      apply: 'build',
      enforce: 'post',
      generateBundle(_, files) {
        const home = files['index.html'];
        if (home?.type !== 'asset' || typeof home.source !== 'string') throw new Error('Missing home page');
        for (const design of designs) {
          this.emitFile({
            type: 'asset',
            fileName: 'c/' + design + '/index.html',
            source: home.source
              .replace('sheep-preview.jpg', design + '-preview.jpg')
              .replace('새해우체국 | 새해 덕담 카드 만들기', '새해 덕담 카드가 도착했어요'),
          });
        }
      },
    },
  ],
});
