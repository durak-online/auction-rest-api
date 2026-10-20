import { useState } from 'react';
import { api } from '../api/client';
import { BidStatus, LotStatus, type BidResponseDto, type LotResponseDto } from '../types';
import { useAuth } from '../context/AuthContext';
import { useNavigate } from 'react-router-dom';
import { formatMoney } from '../utils/format.ts';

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
    const [prevPrice, setPrevPrice] = useState(lot.currentPrice);

    const { user, wallet, refreshWallet } = useAuth();
    const navigate = useNavigate();

    if (lot.currentPrice !== prevPrice) {
        setPrevPrice(lot.currentPrice);

        if (amount <= lot.currentPrice) {
            setAmount(Math.ceil(lot.currentPrice + 100));
        }

        if (lot.leaderUserId !== user?.userId) {
            setLastResult(null);
        }
    }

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
            await refreshWallet();
        } finally {
            setLoading(false);
        }
    }

    const isFinished = lot.status !== LotStatus.Active;
    const isCreator = user?.userId === lot.creatorUserId;
    const isLeader = lot.leaderUserId === user?.userId;
    const fundsNeeded = isLeader ? amount - lot.currentPrice : amount;
    const notEnoughMoney = wallet ? fundsNeeded > wallet.availableBalance : false;

    const inputDisabled = isFinished || !user || isCreator;
    const buttonDisabled = inputDisabled || notEnoughMoney || amount <= lot.currentPrice || loading;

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
                    disabled={inputDisabled}
                    required
                />
            </label>

            <div className="row">
                {[100, 500, 1000].map((delta) => (
                    <button
                        key={delta}
                        type="button"
                        className="ghost"
                        disabled={buttonDisabled}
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

            {!isCreator && notEnoughMoney && !isFinished && !error && (
                <div className="error" style={{ background: 'rgba(255,193,7,0.1)', color: 'var(--yellow)' }}>
                    ⚠️ Недостаточно средств. У вас доступно:
                    {isLeader
                    ? ` ${(lot.currentPrice + (wallet?.availableBalance || 0)).toLocaleString('ru-RU')} ₽ (с учетом вашей ставки)`
                    : ` ${(wallet?.availableBalance || 0).toLocaleString('ru-RU')} ₽`} ₽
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

            <button type="submit" disabled={buttonDisabled}>
                {loading ? 'Отправка…' : isFinished ? 'Торги завершены' : !user ? 'Недоступно' : 'Сделать ставку'}
            </button>

            {isLeader && (
                <p className="muted" style={{ fontSize: 12, marginTop: -8 }}>
                    Ваша текущая ставка: {formatMoney(lot.currentPrice)}.
                    С учетом баланса вы можете поднять её до {formatMoney(lot.currentPrice + (wallet?.availableBalance || 0))}.
                </p>
            )}
        </form>
    );
}