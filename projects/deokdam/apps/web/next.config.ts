import { resolve } from 'node:path';

import type { NextConfig } from 'next';

const config: NextConfig = {
  poweredByHeader: false,
  serverExternalPackages: ['sqlite-vec'],
  transpilePackages: ['@side/design-system'],
  devIndicators: false,
  distDir: process.env.NEXT_DIST_DIR || '.next',
  // The EC2 web container has a read-only filesystem and serves ISR from its in-memory cache.
  experimental: { isrFlushToDisk: false },
  ...(process.env.DEOKDAM_STANDALONE === '1' && {
    output: 'standalone',
    outputFileTracingRoot: resolve(import.meta.dirname, '../../../..'),
    outputFileTracingIncludes: { '/api/readings': ['../../../../node_modules/sqlite-vec*/**/*'] },
  }),
  async rewrites() {
    return {
      beforeFiles: [
        {
          source: '/reading',
          has: [{ type: 'query', key: 'topic', value: '(?<audience>job|parent|admission)' }],
          destination: '/reading/:audience',
        },
        { source: '/reading', destination: '/reading/job' },
        {
          source: '/shop',
          has: [{ type: 'query', key: 'topic', value: 'parent' }],
          destination: '/shop/parent',
        },
        { source: '/shop', destination: '/shop/job' },
        { source: '/stories', destination: '/stories/shorts' },
      ],
      afterFiles: [],
      fallback: [],
    };
  },
  async headers() {
    return [
      {
        source: '/:path*',
        headers: [
          { key: 'X-Content-Type-Options', value: 'nosniff' },
          { key: 'Referrer-Policy', value: 'strict-origin-when-cross-origin' },
          { key: 'X-Frame-Options', value: 'DENY' },
        ],
      },
    ];
  },
};
export default config;
