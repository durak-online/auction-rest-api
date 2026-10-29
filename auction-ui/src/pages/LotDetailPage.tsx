import {useCallback, useEffect, useState} from 'react';
import {Link, useParams} from 'react-router-dom';
import {api} from '../api/client';
import {BidForm} from '../components/BidForm';
import {BidList} from '../components/BidList';
import {Timer} from '../components/Timer';
import {type BidResponseDto, type LotResponseDto, LotStatus} from '../types';
import {useAuth} from '../context/AuthContext';

const POLL_INTERVAL_MS = 3000;

export function LotDetailPage() {
    const {id} = useParams<{ id: string }>();
    const {user, refreshWallet} = useAuth();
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
            <Link to="/" className="back-link">← Все лоты</Link>

            {error && <div className="error">Ошибка: {error}</div>}
            {!lot && !error && <p className="muted">Загрузка…</p>}

            {lot && (
                <>
                    <div className="card">
                        <div className="lot-header">
                            <h2>{lot.title}</h2>
                            <div style={{display: 'flex', gap: 16, alignItems: 'center'}}>
                                {user?.role === 'Admin' && lot.status !== LotStatus.Cancelled && (
                                    <button className="ghost" style={{color: 'var(--red)', borderColor: 'var(--red)'}}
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
                                label="Статус"
                                value={lot.status === LotStatus.Active ? 'Активен' : lot.status === LotStatus.Finished ? 'Завершён' : 'Отменён ❌'}
                            />
                        </div>
                    </div>

                    <div className="grid">
                        <BidForm lot={lot} onBidPlaced={reload}/>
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

function Stat({label, value}: { label: string; value: string }) {
    return (
        <div className="stat">
            <span className="muted">{label}</span>
            <span className="value">{value}</span>
        </div>
    );
}