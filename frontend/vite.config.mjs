import { defineConfig, transformWithOxc } from 'vite';
import react from '@vitejs/plugin-react';

const jsxInJs = {
  name: 'src-jsx-in-js',
  enforce: 'pre',
  async transform(code, id) {
    if (!/[/\\]src[/\\].+\.js$/.test(id)) return null;

    const result = await transformWithOxc(code, id, {
      lang: 'jsx',
      jsx: { runtime: 'automatic' },
    });
    return { code: result.code, map: result.map };
  },
};

export default defineConfig({
  plugins: [jsxInJs, react()],
  optimizeDeps: {
    rolldownOptions: {
      moduleTypes: {
        '.js': 'jsx',
      },
    },
  },
  server: {
    host: '127.0.0.1',
    port: 3001,
  },
  build: {
    outDir: 'build',
  },
});
