import { defineConfig, loadEnv } from 'vite';
import react from '@vitejs/plugin-react';

export default defineConfig(({ mode }) => {
    const env = loadEnv(mode, process.cwd(), '');
    const backendUrl = env.VITE_BACKEND_URL;

    if (!backendUrl) {
        throw new Error(
            [
                'VITE_BACKEND_URL не задан.',
                'Создайте auction-ui/.env.local на основе .env.example:',
            ].join('\n'),
        );
    }

    return {
        plugins: [react()],
        server: {
            proxy: {
                '/api': {
                    target: backendUrl,
                    changeOrigin: true,
                },
            },
        },
    };
});