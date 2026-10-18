import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api } from '../api/client';
import { CreateLotForm } from '../components/CreateLotForm';
import { LotCard } from '../components/LotCard';
import type { LotResponseDto } from '../types';
import {useAuth} from "../context/AuthContext.tsx";

const POLL_INTERVAL_MS = 3000;

export function LotListPage() {
    const [lots, setLots] = useState<LotResponseDto[]>([]);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);
    const [showForm, setShowForm] = useState(false);
    const navigate = useNavigate();
    const { user } = useAuth(); 

    useEffect(() => {
        let active = true;

        const load = async () => {
            try {
                const data = await api.getAllLots();
                if (!active) return;
                setLots(data);
                setError(null);
            } catch (err) {
                if (!active) return;
                setError((err as Error).message);
            } finally {
                if (active) setLoading(false);
            }
        };

        void load();
        const id = setInterval(() => void load(), POLL_INTERVAL_MS);
        return () => {
            active = false;
            clearInterval(id);
        };
    }, []);

    async function handleCreated(lot: LotResponseDto) {
        setShowForm(false);
        navigate(`/lots/${lot.id}`);
    }

    return (
        <div className="list-page">
            <div className="list-header">
                <h2>Активные лоты</h2>
                {user ? (
                    <button onClick={() => setShowForm((s) => !s)}>
                        {showForm ? 'Отмена' : '+ Создать лот'}
                    </button>
                ) : (
                    <span className="muted">Войдите, чтобы создавать лоты</span>
                )}
            </div>

            {showForm && <CreateLotForm onCreated={handleCreated} />}

            {error && <div className="error">{error}</div>}

            {loading && <p className="muted">Загрузка…</p>}

            {!loading && lots.length === 0 && (
                <div className="empty">
                    <p className="muted">Лотов пока нет</p>
                    {!showForm && (
                        <button onClick={() => setShowForm(true)}>Создать первый</button>
                    )}
                </div>
            )}

            <div className="lot-grid">
                {lots.map((lot) => (
                    <LotCard key={lot.id} lot={lot} />
                ))}
            </div>
        </div>
    );
}