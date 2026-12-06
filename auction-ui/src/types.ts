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
    startPrice: number;
    currentPrice: number;
    leaderUserId: string | null;
    leaderUsername: string | null;
    creatorUserId: string;
    creatorUsername: string;
    createdAt: string;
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

export interface LotCreatedEvent {
    lotId: string;
    creatorId: string;
    creatorUsername: string;
    title: string;
    startPrice: number;
    endsAt: string;
    createdAt: string;
}

export interface BidPlacedEvent {
    lotId: string;
    bidId: string;
    userId: string;
    username: string;
    newPrice: number;
    placedAt: string;
    status: number; // 0: Pending, 1: Accepted, 2: Rejected
}

export interface LotFinishedEvent {
    lotId: string;
    winnerId?: string;
    winnerUsername?: string;
    finalPrice: number;
    title: string;
    finishedAt: string;
}

export interface WalletBalanceChangedEvent {
    userId: string;
    availableBalance: number;
    reservedBalance: number;
    updatedAt: string;
}

export interface PagedResult<T> {
    items: T[];
    totalCount: number;
    page: number;
    pageSize: number;
}

export const ReportStatus = {
    Pending: 0,
    Processing: 1,
    Ready: 2,
    Failed: 3,
} as const;

export type TReportStatus = (typeof ReportStatus)[keyof typeof ReportStatus];

export interface WalletReportResponseDto {
    id: string;
    status: TReportStatus;
    content?: string;
    errorMessage?: string;
}

export interface ReportReadyEvent {
    reportId: string;
    userId: string;
    reportName: string;
}