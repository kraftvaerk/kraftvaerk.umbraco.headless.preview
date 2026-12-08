import { defineConfig, loadEnv } from 'vite';

export default defineConfig(({ mode }) => {
  // process.env wins over .env files so build.ps1 can point one checkout at v17, v18 or v19.
  const env = { ...loadEnv(mode, process.cwd(), ''), ...process.env };
  const umbracoBaseUrl = env.VITE_UMBRACO_BASE_URL || 'http://localhost:54317';
  const port = Number(env.VITE_PORT || 3317);

  return {
    server: {
      port,
      strictPort: true,
      proxy: {
        // The frontend talks to Umbraco through /umbraco/* to avoid CORS:
        //   /umbraco/api/custompreviewapi/check   -> {umbraco}/api/custompreviewapi/check
        //   /umbraco/umbraco/delivery/api/v2/...   -> {umbraco}/umbraco/delivery/api/v2/...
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
