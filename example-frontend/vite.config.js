import { defineConfig, loadEnv } from 'vite';

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '');
  const umbracoBaseUrl = env.VITE_UMBRACO_BASE_URL || 'http://localhost:6783';

  return {
    server: {
      port: 5173,
      proxy: {
        '/umbraco': {
          target: umbracoBaseUrl,
          changeOrigin: true,
          secure: false,
          rewrite: (path) => path.replace(/^\/umbraco/, '')
        }
      }
    }
  };
});
