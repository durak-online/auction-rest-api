import { BidStatus, type BidResponseDto } from '../types';

interface Props {
    bids: BidResponseDto[];
}

export function BidList({ bids }: Props) {
    if (bids.length === 0) return <p className="muted">Ставок ещё нет</p>;

    return (
        <ul className="bid-list">
            {bids.map((b) => {
                let badgeClass = 'gray';
                let badgeText = 'обработка';

                if (b.status === BidStatus.Accepted) {
                    badgeClass = 'green';
                    badgeText = 'принята';
                } else if (b.status === BidStatus.Rejected) {
                    badgeClass = 'red';
                    badgeText = 'отклонена';
                }

                // Форматируем время (например: 14:05:12)
                const time = new Date(b.placedAt).toLocaleTimeString('ru-RU');

                return (
                    <li key={b.bidId} className={badgeClass === 'green' ? 'accepted' : 'rejected'}>
                        {/* Имя и сумма вместо ID */}
                        <div style={{ display: 'flex', flexDirection: 'column', gap: '2px' }}>
                            <span className="mono" style={{ color: 'var(--accent)', fontWeight: 'bold' }}>
                                @{b.username}
                            </span>
                            <span style={{ fontSize: 13, fontWeight: 500 }}>
                                {b.amount.toLocaleString('ru-RU')} ₽
                            </span>
                        </div>

                        {/* Статус и Время */}
                        <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'flex-end', gap: '4px' }}>
                            <span className={`badge ${badgeClass}`}>
                                {badgeText}
                            </span>
                            <span className="muted" style={{ fontSize: 11 }}>
                                {time}
                            </span>
                        </div>
                    </li>
                );
            })}
        </ul>
    );
}