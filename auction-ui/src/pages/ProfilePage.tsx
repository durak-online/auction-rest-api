import { useEffect, useState } from 'react';
import { api } from '../api/client';
import { useAuth } from '../context/AuthContext';
import type { LotResponseDto } from '../types';
import { LotCard } from '../components/LotCard';
import { Link } from 'react-router-dom';
import { SlotMachine } from '../components/SlotMachine.tsx';
import { formatMoney } from '../utils/format.ts';

export function ProfilePage() {
    const { user, wallet } = useAuth();
    const [wonLots, setWonLots] = useState<LotResponseDto[]>([]);
    const [loadingLots, setLoadingLots] = useState(true);

    useEffect(() => {
        api.getWonLots()
            .then(setWonLots)
            .catch(console.error)
            .finally(() => setLoadingLots(false));
    }, []);

    if (!user) return null;

    return (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 24 }}>
            <div>
                <Link to="/" className="back-link">
                    ← Ко всем лотам
                </Link>
            </div>

            <div className="grid">
                <div className="card">
                    <h2>Мой профиль</h2>
                    <p className="muted">@{user.username}</p>

                    <div className="lot-stats" style={{ marginTop: 16, borderTop: '1px solid var(--border)', paddingTop: 16 }}>
                        <div className="stat">
                            <span className="muted">Всего денег</span>
                            <span
                                className="value"
                                title={`${(wallet?.totalBalance || 0).toLocaleString('ru-RU')} ₽`}
                            >
                                {formatMoney(wallet?.totalBalance || 0)}
                            </span>
                        </div>
                        <div className="stat">
                            <span className="muted">Доступно</span>
                            <span
                                className="value"
                                style={{ color: 'var(--green)' }}
                                title={`${(wallet?.availableBalance || 0).toLocaleString('ru-RU')} ₽`}
                            >
                                {formatMoney(wallet?.availableBalance || 0)}
                            </span>
                        </div>
                        <div className="stat">
                            <span className="muted">В ставках</span>
                            <span
                                className="value"
                                style={{ color: 'var(--yellow)' }}
                                title={`${(wallet?.reservedBalance || 0).toLocaleString('ru-RU')} ₽`}
                            >
                                {formatMoney(wallet?.reservedBalance || 0)}
                            </span>
                        </div>
                    </div>
                </div>

                <SlotMachine />
            </div>

            <div>
                <h2 style={{ marginBottom: 16 }}>Выигранные лоты</h2>
                {loadingLots ? (
                    <p className="muted">Загрузка...</p>
                ) : wonLots.length === 0 ? (
                    <p className="muted">Вы пока ничего не выиграли.</p>
                ) : (
                    <div className="lot-grid">
                        {wonLots.map(lot => (
                            <LotCard key={lot.id} lot={lot} />
                        ))}
                    </div>
                )}
            </div>
        </div>
    );
}