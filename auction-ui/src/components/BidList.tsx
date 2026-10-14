import { BidStatus, type BidResponseDto } from '../types';

interface Props {
    bids: BidResponseDto[];
}

export function BidList({ bids }: Props) {
    if (bids.length === 0) return <p className="muted">Ставок ещё нет</p>;

    return (
        <ul className="bid-list">
            {bids.map((b) => (
                <li key={b.bidId} className={b.status === BidStatus.Accepted ? 'accepted' : 'rejected'}>
                    <span className="mono">{b.bidId.slice(0, 8)}</span>
                    <span className={`badge ${b.status === BidStatus.Accepted ? 'green' : 'red'}`}>
            {b.status === BidStatus.Accepted ? 'принята' : 'отклонена'}
          </span>
                </li>
            ))}
        </ul>
    );
}