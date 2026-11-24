import { useCallback, useEffect, useState } from 'react';
import { useParams } from 'react-router-dom';
import { api } from '../api/client';
import { BidForm } from '../components/BidForm';
import { BidList } from '../components/BidList';
import { Timer } from '../components/Timer';
import {
    type BidPlacedEvent,
    type BidResponseDto, type BidStatus,
    type LotFinishedEvent,
    type LotResponseDto,
    LotStatus
} from '../types';
import { useAuth } from '../context/AuthContext';

export function LotDetailPage() {
    const { id } = useParams<{ id: string }>();
    const { user, refreshWallet, connection } = useAuth();
    const lotId = id!;

    const [lot, setLot] = useState<LotResponseDto | null>(null);
    const [bids, setBids] = useState<BidResponseDto[]>([]);
    const [error, setError] = useState<string | null>(null);
    const [refreshKey, setRefreshKey] = useState(0);

    const reload = useCallback(() => setRefreshKey((k) => k + 1), []);

    useEffect(() => {
        let active = true;

        const load = async () => {
            try {
                const [l, b] = await Promise.all([api.getLot(lotId), api.getBids(lotId)]);
                if (!active) return;
                setLot(l);
                setBids(b);
                setError(null);
            } catch (err) {
                if (!active) return;
                setError((err as Error).message);
            }
        };

        void load();
        return () => {
            active = false;
        };
    }, [lotId, refreshKey]);

    useEffect(() => {
        if (!connection) return;

        connection.invoke('JoinLotGroup', lotId).catch(console.error);

        const handleBid = (evt: BidPlacedEvent) => {
            if (evt.lotId !== lotId) return;

            setLot(prev => prev ? {
                ...prev,
                currentPrice: evt.newPrice,
                leaderUserId: evt.userId,
                leaderUsername: evt.username
            } : prev);

            setBids(prev => {
                if (prev.some(b => b.bidId === evt.bidId)) return prev;

                const newBid: BidResponseDto = {
                    bidId: evt.bidId,
                    lotId: evt.lotId,
                    amount: evt.newPrice,
                    username: evt.username,
                    placedAt: evt.placedAt,
                    status: evt.status as BidStatus
                };
                return [newBid, ...prev];
            });

            if (evt.userId === user?.userId) {
                void refreshWallet();
            }
        };

        const handleFinish = (evt: LotFinishedEvent) => {
            if (evt.lotId !== lotId) return;
            setLot(prev => prev ? {
                ...prev,
                status: LotStatus.Finished,
                currentPrice: evt.finalPrice,
                leaderUserId: evt.winnerId ?? null,
                leaderUsername: evt.winnerUsername ?? prev.leaderUsername,
            } : prev);
        };

        connection.on('BidPlaced', handleBid);
        connection.on('LotFinished', handleFinish);

        return () => {
            connection.invoke('LeaveLotGroup', lotId).catch(console.error);
            connection.off('BidPlaced', handleBid);
            connection.off('LotFinished', handleFinish);
        };
    }, [connection, lotId, user, refreshWallet, reload]);

    const handleCancel = async () => {
        if (!confirm('Вы уверены? Если лот активен — ставки разморозятся. Если завершён — деньги вернутся покупателю, а у продавца спишутся.')) return;
        try {
            await api.cancelLot(lotId);
            reload();
            await refreshWallet();
        } catch (e) {
            alert((e as Error).message);
        }
    };

    return (
        <div className="lot-view">
            {error && <div className="error">Ошибка: {error}</div>}
            {!lot && !error && <p className="muted">Загрузка…</p>}

            {lot && (
                <>
                    <div className="card">
                        <div className="lot-header">
                            <h2>{lot.title}</h2>
                            <div style={{ display: 'flex', gap: 16, alignItems: 'center' }}>
                                {user?.role === 'Admin' && lot.status !== LotStatus.Cancelled && (
                                    <button className="ghost" style={{ color: 'var(--red)', borderColor: 'var(--red)' }}
                                            onClick={handleCancel}>
                                        Отменить торги (Админ)
                                    </button>
                                )}
                                <Timer endsAt={lot.endsAt} onExpire={reload}/>
                            </div>
                        </div>

                        <div className="lot-stats">
                            <Stat
                                label="Текущая цена"
                                value={`${lot.currentPrice.toLocaleString('ru-RU')} ₽`}
                            />
                            <Stat
                                label="Лидер"
                                value={lot.leaderUsername ? `@${lot.leaderUsername}` : '—'}
                            />
                            <Stat
                                label="Продавец"
                                value={`@${lot.creatorUsername}`}
                            />
                            <Stat
                                label="Статус"
                                value={lot.status === LotStatus.Active ? 'Активен' : lot.status === LotStatus.Finished ? 'Завершён' : 'Отменён ❌'}
                            />
                        </div>
                    </div>

                    <div className="grid">
                        <BidForm lot={lot}/>
                        <div className="card">
                            <h3>История ставок ({bids.length})</h3>
                            <BidList bids={bids}/>
                        </div>
                    </div>
                </>
            )}
        </div>
    );
}

function Stat({ label, value }: { label: string; value: string }) {
    return (
        <div className="stat">
            <span className="muted">{label}</span>
            <span className="value">{value}</span>
        </div>
    );
}