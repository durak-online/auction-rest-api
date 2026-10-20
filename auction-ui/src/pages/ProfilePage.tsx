import { useEffect, useState } from 'react';
import { api } from '../api/client';
import { useAuth } from '../context/AuthContext';
import type { LotResponseDto } from '../types';
import { LotCard } from '../components/LotCard';
import { Link } from 'react-router-dom';

const MAX_DB_DECIMAL = 9_999_999_999_999_999.99;

export function ProfilePage() {
    const { user, wallet, refreshWallet } = useAuth();
    const [wonLots, setWonLots] = useState<LotResponseDto[]>([]);
    const [depositAmount, setDepositAmount] = useState(1000);
    const [loadingDeposit, setLoadingDeposit] = useState(false);
    const [loadingLots, setLoadingLots] = useState(true);

    useEffect(() => {
        api.getWonLots()
            .then(setWonLots)
            .catch(console.error)
            .finally(() => setLoadingLots(false));
    }, []);

    const currentBalance = wallet?.availableBalance ?? 0;
    const maxAllowedDeposit = Math.max(0, MAX_DB_DECIMAL - currentBalance);

    async function handleDeposit() {
        if (depositAmount <= 0) {
            alert("Сумма должна быть больше нуля");
            return;
        }
        if (depositAmount > maxAllowedDeposit) {
            alert(`Слишком большая сумма. Максимум для пополнения: ${maxAllowedDeposit.toLocaleString('ru-RU')} ₽`);
            return;
        }

        setLoadingDeposit(true);
        try {
            await api.deposit(depositAmount);
            await refreshWallet();
        } catch (err) {
            alert((err as Error).message);
        } finally {
            setLoadingDeposit(false);
        }
    }

    if (!user) return null;

    return (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 24 }}>
            <div>
                <Link to="/" className="back-link">
                    ← Ко всем лотам
                </Link>
            </div>

            <div className="card">
                <h2>Мой профиль</h2>
                <p className="muted">@{user.username}</p>

                <div className="lot-stats" style={{ marginTop: 16, borderTop: '1px solid var(--border)', paddingTop: 16 }}>
                    <div className="stat">
                        <span className="muted">Всего денег</span>
                        <span className="value">{wallet?.totalBalance.toLocaleString('ru-RU') || 0} ₽</span>
                    </div>
                    <div className="stat">
                        <span className="muted">Доступно</span>
                        <span className="value" style={{ color: 'var(--green)' }}>
                            {wallet?.availableBalance.toLocaleString('ru-RU') || 0} ₽
                        </span>
                    </div>
                    <div className="stat">
                        <span className="muted">Заморожено (в ставках)</span>
                        <span className="value" style={{ color: 'var(--yellow)' }}>
                            {wallet?.reservedBalance.toLocaleString('ru-RU') || 0} ₽
                        </span>
                    </div>
                </div>

                <div style={{ display: 'flex', gap: 12, marginTop: 24, alignItems: 'flex-end', background: 'var(--bg)', padding: 16, borderRadius: 8 }}>
                    <label style={{ flex: 1 }}>
                        Пополнить баланс
                        <input
                            type="number"
                            min={0.01}
                            max={maxAllowedDeposit}
                            step="0.01"
                            value={depositAmount}
                            onChange={(e) => setDepositAmount(Number(e.target.value))}
                        />
                    </label>
                    <button onClick={handleDeposit} disabled={loadingDeposit}>
                        {loadingDeposit ? '...' : 'Пополнить'}
                    </button>
                </div>

                {depositAmount > maxAllowedDeposit && (
                    <p style={{ color: 'var(--red)', fontSize: 12, marginTop: 8 }}>
                        С учетом текущего баланса, максимум для пополнения: {maxAllowedDeposit.toLocaleString('ru-RU')} ₽
                    </p>
                )}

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