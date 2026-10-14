import { useCallback, useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { api } from '../api/client';
import { BidForm } from '../components/BidForm';
import { BidList } from '../components/BidList';
import { Timer } from '../components/Timer';
import { LotStatus, type BidResponseDto, type LotResponseDto } from '../types';

const POLL_INTERVAL_MS = 3000;

export function LotDetailPage() {
    const { id } = useParams<{ id: string }>();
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
        const timer = setInterval(() => void load(), POLL_INTERVAL_MS);
        return () => {
            active = false;
            clearInterval(timer);
        };
    }, [lotId, refreshKey]);

    return (
        <div className="lot-view">
            <Link to="/" className="back-link">← Все лоты</Link>

            {error && <div className="error">Ошибка: {error}</div>}
            {!lot && !error && <p className="muted">Загрузка…</p>}

            {lot && (
                <>
                    <div className="card">
                        <div className="lot-header">
                            <h2>{lot.title}</h2>
                            <Timer endsAt={lot.endsAt} onExpire={reload} />
                        </div>

                        <div className="lot-stats">
                            <Stat
                                label="Текущая цена"
                                value={`${lot.currentPrice.toLocaleString('ru-RU')} ₽`}
                            />
                            <Stat
                                label="Лидер"
                                value={lot.leaderUserId ? lot.leaderUserId.slice(0, 8) : '—'}
                            />
                            <Stat
                                label="Статус"
                                value={lot.status === LotStatus.Active ? 'Активен' : 'Завершён'}
                            />
                        </div>
                    </div>

                    <div className="grid">
                        <BidForm lot={lot} onBidPlaced={reload} />
                        <div className="card">
                            <h3>История ставок ({bids.length})</h3>
                            <BidList bids={bids} />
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