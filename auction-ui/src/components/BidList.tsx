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

                return (
                    <li key={b.bidId} className={badgeClass === 'green' ? 'accepted' : 'rejected'}>
                        <span className="mono">{b.bidId.slice(0, 8)}</span>
                        <span className={`badge ${badgeClass}`}>
                            {badgeText}
                        </span>
                    </li>
                );
            })}
        </ul>
    );
}