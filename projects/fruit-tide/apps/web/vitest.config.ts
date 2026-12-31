import { defineConfig } from 'vitest/config';

export default defineConfig({
  test: {
    projects: [
      {
        test: {
          name: 'unit',
          include: ['src/**/*.{spec,test}.ts'],
          exclude: ['src/**/*.integration.{spec,test}.ts'],
        },
      },
      { test: { name: 'integration', include: ['src/**/*.integration.{spec,test}.ts'] } },
    ],
  },
});
