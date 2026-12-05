import { useState, useEffect, useRef } from 'react';
import { api } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { formatMoney } from '../utils/format';

const SYMBOLS = ['🍒', '🍋', '🎱', '💎', '⭐', '7️⃣'];

export function SlotMachine() {
    const [spinning, setSpinning] = useState(false);
    const [reels, setReels] = useState(['🍒', '🍋', '🎱']);
    const [message, setMessage] = useState<string | null>(null);
    const [isWin, setIsWin] = useState(false);

    const [bet, setBet] = useState<number | ''>(100);

    const { wallet, refreshWallet } = useAuth();
    const timerRef = useRef<number | null>(null);

    const available = wallet?.availableBalance || 0;

    const isInvalidBet =
        bet === '' ||
        bet < 0.01 || // Минимум 1 копейка
        bet > available ||
        !Number.isInteger(bet * 100);

    useEffect(() => {
        return () => {
            if (timerRef.current) clearInterval(timerRef.current);
        };
    }, []);

    const spin = async () => {
        if (spinning || bet === '' || bet <= 0) return;

        if (available <= 10) {
            setSpinning(true);
            setMessage(null);
            try {
                await api.bailout();
                await refreshWallet();
                setMessage("💸 Вы банкрот! Спонсоры выделили вам 1000 ₽. Крутите!");
                setIsWin(false);
            } catch (err) {
                setMessage((err as Error).message || "Ошибка при получении помощи");
                setIsWin(false);
            } finally {
                setSpinning(false);
            }
            return;
        }

        if (isInvalidBet) {
            setMessage("Некорректная сумма ставки!");
            setIsWin(false);
            return;
        }

        setSpinning(true);
        setMessage(null);
        setIsWin(false);

        const animationInterval = window.setInterval(() => {
            setReels([
                SYMBOLS[Math.floor(Math.random() * SYMBOLS.length)],
                SYMBOLS[Math.floor(Math.random() * SYMBOLS.length)],
                SYMBOLS[Math.floor(Math.random() * SYMBOLS.length)]
            ]);
        }, 50);

        timerRef.current = window.setTimeout(async () => {
            clearInterval(animationInterval);

            const finalReels = [
                SYMBOLS[Math.floor(Math.random() * SYMBOLS.length)],
                SYMBOLS[Math.floor(Math.random() * SYMBOLS.length)],
                SYMBOLS[Math.floor(Math.random() * SYMBOLS.length)]
            ];

            setReels(finalReels);

            let multiplier = 0.2;
            let msg = "📉 Нет совпадений. Частичный возврат ставки (x0.2).";
            let winStatus = false;

            if (finalReels[0] === finalReels[1] && finalReels[1] === finalReels[2]) {
                multiplier = 10;
                msg = `🎉 ДЖЕКПОТ! Три символа ${finalReels[0]}! Коэффициент x10!`;
                winStatus = true;
            }
            else if (finalReels[0] === finalReels[1] || finalReels[1] === finalReels[2] || finalReels[0] === finalReels[2]) {
                multiplier = 2;
                msg = "✨ Два совпадения! Коэффициент x2!";
                winStatus = true;
            }

            const payout = Number((bet * multiplier).toFixed(2));

            try {
                await api.applyBetResult({ betAmount: bet, payout });
                await refreshWallet();
                setMessage(`${msg} (Возврат: ${formatMoney(payout)})`);
                setIsWin(winStatus);
            } catch (err) {
                setMessage((err as Error).message || "Ошибка сети. Баланс не обновлен.");
                setIsWin(false);
            } finally {
                setSpinning(false);
            }
        }, 1500);
    };

    const isBankrupt = available <= 0;

    return (
        <div className="slot-machine">
            <h3>🎰 Испытать удачу</h3>

            <div style={{ width: '100%', marginBottom: 16 }}>
                <label style={{ display: 'flex', flexDirection: 'column', gap: 6, fontSize: 13, color: 'var(--muted)' }}>
                    Ваша ставка (Доступно: {formatMoney(available)})
                    <div style={{ display: 'flex', gap: 8 }}>
                        <input
                            type="number"
                            min={0.01}
                            step="0.01"
                            value={bet}
                            onChange={(e) => setBet(e.target.value === '' ? '' : Number(e.target.value))}
                            disabled={spinning || isBankrupt}
                            style={{ flex: 1 }}
                        />
                        <button
                            type="button"
                            className="ghost"
                            onClick={() => setBet(available)}
                            disabled={spinning || isBankrupt}
                            style={{ padding: '0 12px', fontSize: 12 }}
                        >
                            Всё
                        </button>
                    </div>
                </label>
            </div>

            <div className="slot-reels">
                {reels.map((symbol, i) => (
                    <div key={i} className={`slot-reel ${spinning ? 'spinning' : ''}`}>
                        {symbol}
                    </div>
                ))}
            </div>

            <div className="slot-message-wrapper">
                {message && (
                    <div className={isWin ? 'success' : 'error'} style={{ fontWeight: 600, textAlign: 'center', fontSize: 13 }}>
                        {message}
                    </div>
                )}
            </div>

            <button
                onClick={spin}
                disabled={spinning || (!isBankrupt && isInvalidBet)}
                style={{
                    background: isBankrupt ? 'var(--yellow)' : spinning || isInvalidBet ? 'var(--muted)' : 'var(--accent)',
                    color: isBankrupt ? '#000' : '#fff',
                    fontSize: 16,
                    padding: '16px', width: '100%'
                }}
            >
                {spinning
                    ? 'Крутится...'
                    : isBankrupt
                        ? '💸 Получить 1000 ₽'
                        : `Крутить за ${bet || 0} ₽`}
            </button>
        </div>
    );
}