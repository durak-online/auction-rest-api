import { useEffect, useRef, useState } from 'react';

interface Props {
    endsAt: string;
    onExpire?: () => void;
}

export function Timer({ endsAt, onExpire }: Props) {
    const [remaining, setRemaining] = useState(() => calcRemaining(endsAt));
    const hasExpiredRef = useRef(remaining <= 0);

    useEffect(() => {
        if (hasExpiredRef.current) {
            onExpire?.();
            return;
        }

        const interval = setInterval(() => {
            const r = calcRemaining(endsAt);
            setRemaining(r);
            if (r <= 0 && !hasExpiredRef.current) {
                hasExpiredRef.current = true;
                onExpire?.();
            }
        }, 1000);
        return () => clearInterval(interval);
    }, [endsAt, onExpire]);

    if (remaining <= 0) return <span className="timer expired">Торги завершены</span>;

    const total = Math.floor(remaining / 1000);
    const m = Math.floor(total / 60);
    const s = total % 60;
    const warning = remaining < 30_000;

    return (
        <span className={`timer ${warning ? 'warning' : ''}`}>
      {String(m).padStart(2, '0')}:{String(s).padStart(2, '0')}
    </span>
    );
}

function calcRemaining(endsAt: string): number {
    return new Date(endsAt).getTime() - Date.now();
}