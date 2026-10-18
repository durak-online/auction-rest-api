import { useState } from 'react';
import { api } from '../api/client';
import { BidStatus, LotStatus, type BidResponseDto, type LotResponseDto } from '../types';
import { useAuth } from '../context/AuthContext';
import { useNavigate } from 'react-router-dom';

interface Props {
    lot: LotResponseDto;
    onBidPlaced: (bid: BidResponseDto) => void;
}

export function BidForm({ lot, onBidPlaced }: Props) {
    const suggested = Math.ceil(lot.currentPrice + 100);
    const [amount, setAmount] = useState(suggested);
    const [loading, setLoading] = useState(false);
    const [error, setError] = useState<string | null>(null);
    const [lastResult, setLastResult] = useState<BidResponseDto | null>(null);
    const { user } = useAuth();
    const navigate = useNavigate();

    async function submit() {
        setLoading(true);
        setError(null);
        try {
            const bid = await api.placeBid(lot.id, { amount });
            setLastResult(bid);
            onBidPlaced(bid);
        } catch (err) {
            setError((err as Error).message);
        } finally {
            setLoading(false);
        }
    }

    const isFinished = lot.status !== LotStatus.Active;
    const disabled = isFinished || !user;

    return (
        <form
            className="card"
            onSubmit={(e) => {
                e.preventDefault();
                void submit();
            }}
        >
            <h3>Поставить ставку</h3>
            <p className="muted">
                Текущая цена: <strong>{lot.currentPrice.toLocaleString('ru-RU')} ₽</strong>
            </p>

            <label>
                Сумма, ₽
                <input
                    type="number"
                    min={lot.currentPrice + 0.01}
                    step={0.01}
                    value={amount}
                    onChange={(e) => setAmount(Number(e.target.value))}
                    disabled={disabled}
                    required
                />
            </label>

            <div className="row">
                {[100, 500, 1000].map((delta) => (
                    <button
                        key={delta}
                        type="button"
                        className="ghost"
                        disabled={disabled}
                        onClick={() => setAmount(lot.currentPrice + delta)}
                    >
                        +{delta}
                    </button>
                ))}
            </div>

            {error && <div className="error">{error}</div>}

            {lastResult && (
                <div className={lastResult.status === BidStatus.Accepted ? 'success' : 'error'}>
                    {lastResult.status === BidStatus.Accepted ? '✅ Ставка принята' : '❌ Ставка отклонена'}
                </div>
            )}

            {!user && !isFinished && (
                <p className="muted" style={{ fontSize: 13, textAlign: 'center' }}>
                    <a href="#" onClick={(e) => { e.preventDefault(); navigate('/auth'); }} style={{ color: 'var(--accent)' }}>
                        Войдите
                    </a>, чтобы сделать ставку
                </p>
            )}

            <button type="submit" disabled={disabled || loading}>
                {loading ? 'Отправка…' : disabled ? 'Торги завершены' : 'Сделать ставку'}
            </button>
        </form>
    );
}