import axios from 'axios';
import type {
    BidResponseDto,
    CreateLotDto,
    LotResponseDto,
    PlaceBidRequestDto,
} from '../types';

const baseURL = import.meta.env.VITE_API_URL;

const http = axios.create({
    baseURL,
    headers: { 'Content-Type': 'application/json' },
});

http.interceptors.response.use(
    (r) => r,
    (error) => {
        const message =
            error.response?.data?.title ??
            error.response?.data ??
            error.message ??
            'Неизвестная ошибка';
        return Promise.reject(new Error(typeof message === 'string' ? message : JSON.stringify(message)));
    },
);

export const api = {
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