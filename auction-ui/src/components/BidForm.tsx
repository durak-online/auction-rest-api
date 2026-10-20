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

    const { user, wallet, refreshWallet } = useAuth();
    const navigate = useNavigate();

    // Сбрасываем старые сообщения, если юзер начал менять сумму
    const handleAmountChange = (newAmount: number) => {
        setAmount(newAmount);
        setLastResult(null);
        setError(null);
    };

    async function submit() {
        setLoading(true);
        setError(null);
        setLastResult(null);
        try {
            const bid = await api.placeBid(lot.id, { amount });
            setLastResult(bid);
            onBidPlaced(bid);
            await refreshWallet();
        } catch (err) {
            setError((err as Error).message);
        } finally {
            setLoading(false);
        }
    }

    const isFinished = lot.status !== LotStatus.Active;
    const isCreator = user?.userId === lot.creatorUserId;
    const notEnoughMoney = wallet ? amount > wallet.availableBalance : false;

    const disabled = isFinished || !user || isCreator || notEnoughMoney;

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
                    onChange={(e) => handleAmountChange(Number(e.target.value))}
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
                        onClick={() => handleAmountChange(lot.currentPrice + delta)}
                    >
                        +{delta}
                    </button>
                ))}
            </div>

            {error && <div className="error">{error}</div>}

            {lastResult && (
                <div className={lastResult.status === BidStatus.Accepted ? 'success' : 'error'}>
                    {lastResult.status === BidStatus.Accepted
                        ? '✅ Ставка успешно принята!'
                        : '❌ Ставка отклонена (кто-то успел быстрее или сумма мала)'}
                </div>
            )}

            {notEnoughMoney && !error && (
                <div className="error" style={{ background: 'rgba(255,193,7,0.1)', color: 'var(--yellow)' }}>
                    ⚠️ Недостаточно средств. У вас доступно: {wallet?.availableBalance.toLocaleString('ru-RU')} ₽
                </div>
            )}

            {!user && !isFinished && (
                <p className="muted" style={{ fontSize: 13, textAlign: 'center' }}>
                    <a href="#" onClick={(e) => { e.preventDefault(); navigate('/auth'); }} style={{ color: 'var(--accent)' }}>
                        Войдите
                    </a>, чтобы сделать ставку
                </p>
            )}
            
            {isCreator && !isFinished && (
                <p style={{ fontSize: 13, textAlign: 'center', color: 'var(--yellow)', fontWeight: 500 }}>
                    Это ваш лот. Вы не можете участвовать в торгах.
                </p>
            )}

            <button type="submit" disabled={disabled || loading}>
                {loading ? 'Отправка…' : isFinished ? 'Торги завершены' : !user ? 'Недоступно' : 'Сделать ставку'}
            </button>
        </form>
    );
}