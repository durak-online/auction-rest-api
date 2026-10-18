import { useEffect, useState } from 'react';
import { api } from '../api/client';
import { LotCard } from '../components/LotCard';
import { useAuth } from '../context/AuthContext';
import type { LotResponseDto } from '../types';

export function ProfilePage() {
    const { user } = useAuth();
    const [lots, setLots] = useState<LotResponseDto[]>([]);
    const [loading, setLoading] = useState(true);

    useEffect(() => {
        api.getWonLots()
            .then(setLots)
            .catch(console.error)
            .finally(() => setLoading(false));
    }, []);

    if (!user) return <div className="error">Вы не авторизованы</div>;

    return (
        <div className="list-page">
            <div className="list-header">
                <h2>Личный кабинет @{user.username}</h2>
            </div>

            <div className="card">
                <h3>Мои выигранные лоты</h3>

                {loading && <p className="muted">Загрузка…</p>}

                {!loading && lots.length === 0 && (
                    <p className="muted">У вас пока нет выигранных лотов.</p>
                )}

                <div className="lot-grid">
                    {lots.map((lot) => (
                        <LotCard key={lot.id} lot={lot} />
                    ))}
                </div>
            </div>
        </div>
    );
}