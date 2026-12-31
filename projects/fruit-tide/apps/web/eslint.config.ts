import { baseConfig, testOverrides, tsconfigRootDir } from '@side/config/eslint/base';

export default [...baseConfig, ...testOverrides, tsconfigRootDir(import.meta.dirname)];
