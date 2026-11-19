import { Link } from 'react-router-dom';
import { LotStatus, type LotResponseDto } from '../types';
import { Timer } from './Timer';

interface Props {
    lot: LotResponseDto;
}

export function LotCard({ lot }: Props) {
    const isFinished = lot.status === LotStatus.Finished;
    const isCancelled = lot.status === LotStatus.Cancelled;
    const isInactive = isFinished || isCancelled; // Лот неактивен, если он завершен или отменен

    return (
        <Link to={`/lots/${lot.id}`} className={`lot-card ${isInactive ? 'finished' : ''}`}>
            <div className="lot-card-header">
                <h3>{lot.title}</h3>
                {isFinished && <span className="badge gray">завершён</span>}
                {isCancelled && <span className="badge red">отменён</span>}
                {!isInactive && <Timer endsAt={lot.endsAt} />}
            </div>

            <div className="lot-card-body">
                <div>
                    <span className="muted">Текущая цена</span>
                    <span className="lot-card-price">{lot.currentPrice.toLocaleString('ru-RU')} ₽</span>
                </div>
                <div>
                    <span className="muted">Лидер</span>
                    <span className="mono" style={{ color: lot.leaderUsername ? 'var(--accent)' : 'inherit' }}>
                        {lot.leaderUsername ? `@${lot.leaderUsername}` : '—'}
                    </span>
                </div>
                <div>
                    <span className="muted">Продавец</span>
                    <span className="mono" style={{ color: 'var(--muted)' }}>
                        @{lot.creatorUsername}
                    </span>
                </div>
            </div>
        </Link>
    );
}