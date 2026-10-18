import axios from 'axios';
import type {
    AuthRequestDto,
    AuthResponse,
    BidResponseDto,
    CreateLotDto,
    LotResponseDto,
    PlaceBidRequestDto,
} from '../types';

const baseURL = import.meta.env.VITE_API_URL || '/api';

const http = axios.create({
    baseURL,
    headers: { 'Content-Type': 'application/json' },
});

//токены во все запросы
http.interceptors.request.use((config) => {
    const token = localStorage.getItem('jwt_token');
    if (token) {
        config.headers.Authorization = `Bearer ${token}`;
    }
    return config;
});

http.interceptors.response.use(
    (r) => r,
    (error) => {
        if (error.response?.status === 401) {
            localStorage.removeItem('jwt_token');
            localStorage.removeItem('user_info');
            // редирект на /auth ?
        }

        const message =
            error.response?.data?.title ??
            error.response?.data ??
            error.message ??
            'Неизвестная ошибка';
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

    getAllLots: () =>
        http.get<LotResponseDto[]>('/lots').then((r) => r.data),

    placeBid: (lotId: string, dto: PlaceBidRequestDto) =>
        http.post<BidResponseDto>(`/lots/${lotId}/bid`, dto).then((r) => r.data),

    getBids: (lotId: string) =>
        http.get<BidResponseDto[]>(`/lots/${lotId}/bids`).then((r) => r.data),
};