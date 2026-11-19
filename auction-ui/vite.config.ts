import { defineConfig, loadEnv } from 'vite';
import react from '@vitejs/plugin-react';

export default defineConfig(({ mode }) => {
    const env = loadEnv(mode, process.cwd(), '');
    const backendUrl = env.VITE_BACKEND_URL;
    const signalRUrl = env.VITE_SIGNALR_URL;

    if (!backendUrl || !signalRUrl) {
        throw new Error(
            [
                'VITE_BACKEND_URL или VITE_SIGNALR_URL не заданы.',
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
                '/hubs': {
                    target: signalRUrl,
                    ws: true,
                    changeOrigin: true,
                },
            },
        },
    };
});