export const LotStatus = {
    Active: 0,
    Finished: 1,
    Cancelled: 2,
} as const;

export type LotStatus = (typeof LotStatus)[keyof typeof LotStatus];

export const BidStatus = {
    Pending: 0,
    Accepted: 1,
    Rejected: 2,
} as const;

export type BidStatus = (typeof BidStatus)[keyof typeof BidStatus];

export interface CreateLotDto {
    title: string;
    startPrice: number;
    durationSeconds: number;
}

export interface LotResponseDto {
    id: string;
    title: string;
    currentPrice: number;
    leaderUserId: string | null;
    leaderUsername: string | null;
    creatorUserId: string;
    endsAt: string;      // ISO 8601
    status: LotStatus;
}

export interface PlaceBidRequestDto {
    amount: number;
}

export interface BidResponseDto {
    bidId: string;
    lotId: string;
    amount: number;
    username: string;
    placedAt: string;
    status: BidStatus;
}

export interface AuthResponse {
    token: string;
    userId: string;
    username: string;
    role: string;
    isBanned: boolean;
}

export interface AuthRequestDto {
    username: string;
    password: string;
}

export interface WalletResponseDto {
    userId: string;
    availableBalance: number;
    reservedBalance: number;
    totalBalance: number;
}

export interface DepositRequestDto {
    amount: number;
}

export interface BetResultDto {
    betAmount: number;
    payout: number;
}

export interface UserResponseDto {
    id: string;
    username: string;
    role: string;
    isBanned: boolean;
    createdAt: string;
}