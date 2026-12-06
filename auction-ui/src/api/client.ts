import axios from 'axios';
import type {
    AuthRequestDto,
    AuthResponse,
    BetResultDto,
    BidResponseDto,
    CreateLotDto,
    LotResponseDto, PagedResult,
    PlaceBidRequestDto,
    UserResponseDto, WalletReportResponseDto,
    WalletResponseDto,
} from '../types';

const baseURL = import.meta.env.VITE_API_URL || '/api';

const http = axios.create({
    baseURL,
    headers: {'Content-Type': 'application/json'},
});

//токены во все запросы
http.interceptors.request.use((config) => {
    const token = localStorage.getItem('jwt_token');
    if (token) {
        config.headers.Authorization = `Bearer ${token}`;
    }
    return config;
});

let serverClockOffsetMs = 0;

export function syncServerClock(serverTimeStr?: string | null) {
    if (!serverTimeStr) return;
    const serverMs = Date.parse(serverTimeStr);
    if (!Number.isNaN(serverMs)) {
        serverClockOffsetMs = serverMs - Date.now();
    }
}

export function getServerNowMs(): number {
    return Date.now() + serverClockOffsetMs;
}

http.interceptors.response.use(
    (r) => {
        syncServerClock(
            (r.headers?.['x-server-time'] as string | undefined) ??
            (r.headers?.['date'] as string | undefined)
        );
        return r;
    },
    (error) => {
        syncServerClock(
            (error.response?.headers?.['x-server-time'] as string | undefined) ??
            (error.response?.headers?.['date'] as string | undefined)
        );
        const originalRequestUrl = error.config?.url || '';

        if (error.response?.status === 401 && !originalRequestUrl.includes('/auth/login')) {
            localStorage.removeItem('jwt_token');
            localStorage.removeItem('user_info');

            window.dispatchEvent(new Event('auth:unauthorized'));

            return Promise.reject(new Error('Cессия недействительна. Пожалуйста, авторизуйтесь или зарегистрируйтесь'));
        }

        const data = error.response?.data;
        const message =
            (typeof data === 'string' ? data : null) ??
            data?.detail ??
            data?.title ??
            (data?.errors ? Object.values(data.errors).flat().join(', ') : null) ??
            error.message ??
            'Неизвестная ошибка сервера';

        return Promise.reject(new Error(typeof message === 'string' ? message : JSON.stringify(message)));
    },
);

export const api = {
    login: (dto: AuthRequestDto) =>
        http.post<AuthResponse>('/auth/login', dto).then((r) => r.data),

    register: (dto: AuthRequestDto) =>
        http.post<AuthResponse>('/auth/register', dto).then((r) => r.data),

    createLot: (dto: CreateLotDto) =>
        http.post<LotResponseDto>('/lots', dto).then((r) => r.data),

    getLot: (id: string) =>
        http.get<LotResponseDto>(`/lots/${id}`).then((r) => r.data),

    getActiveLots: (page: number = 1, pageSize: number = 20) =>
        http.get<PagedResult<LotResponseDto>>(`/lots/active?page=${page}&pageSize=${pageSize}`).then((r) => r.data),

    getFinishedLots: (page: number = 1, pageSize: number = 20) =>
        http.get<PagedResult<LotResponseDto>>(`/lots/finished?page=${page}&pageSize=${pageSize}`).then((r) => r.data),

    getWonLots: () =>
        http.get<LotResponseDto[]>('/lots/won').then((r) => r.data),

    placeBid: (lotId: string, dto: PlaceBidRequestDto) =>
        http.post<BidResponseDto>(`/lots/${lotId}/bid`, dto).then((r) => r.data),

    getBids: (lotId: string) =>
        http.get<BidResponseDto[]>(`/lots/${lotId}/bids`).then((r) => r.data),

    getWallet: () =>
        http.get<WalletResponseDto>('/wallet').then((r) => r.data),

    applyBetResult: (dto: BetResultDto) =>
        http.post<BetResultDto>('/wallet/bet-result', dto).then(r => r.data),

    bailout: () =>
        http.post('/wallet/bailout').then(r => r.data),

    requestWalletReport: (from: string, to: string) =>
        http.post<{ reportId: string }>(`/reports/wallet?from=${encodeURIComponent(from)}&to=${encodeURIComponent(to)}`).then(r => r.data),

    getReport: (id: string) =>
        http.get<WalletReportResponseDto>(`/reports/${id}`).then(r => r.data),

    // ---- ADMIN ----
    getUsers: () =>
        http.get<UserResponseDto[]>('/admin/users').then(r => r.data),
    
    toggleBan: (userId: string) =>
        http.post<{ isBanned: boolean }>(`/admin/users/${userId}/toggle-ban`).then(r => r.data),
    
    cancelLot: (lotId: string) =>
        http.post(`/admin/lots/${lotId}/cancel`).then(r => r.data),

    startBots: (count: number = 5) =>
        http.post(`/admin/bots/start?count=${count}`).then(r => r.data),

    stopBots: () =>
        http.post('/admin/bots/stop').then(r => r.data),
};