import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api } from '../api/client';
import { LotCard } from '../components/LotCard';
import { Pagination } from '../components/Pagination';
import { type LotCreatedEvent, type LotFinishedEvent, type LotResponseDto, LotStatus } from '../types';
import { useAuth } from '../context/AuthContext';

const PAGE_SIZE_OPTIONS = [10, 20, 50, 100];
const DEFAULT_PAGE_SIZE = 20;

export function ActiveLotsPage() {
    const [lots, setLots] = useState<LotResponseDto[]>([]);
    const [page, setPage] = useState(1);
    const [pageSize, setPageSize] = useState(() => {
        const saved = localStorage.getItem('pageSize');
        return saved ? parseInt(saved, 10) : DEFAULT_PAGE_SIZE;
    });
    const [totalPages, setTotalPages] = useState(1);
    const [totalCount, setTotalCount] = useState(0);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);
    const { connection } = useAuth();

    const load = useCallback(async (p: number, size: number) => {
        setLoading(true);
        setError(null);
        try {
            const res = await api.getActiveLots(p, size);
            setLots(res.items);
            setTotalCount(res.totalCount);
            setTotalPages(Math.max(1, Math.ceil(res.totalCount / size)));
        } catch (err) {
            setError((err as Error).message);
        } finally {
            setLoading(false);
        }
    }, []);

    useEffect(() => {
        void load(page, pageSize);
    }, [page, pageSize, load]);

    useEffect(() => {
        if (!connection) return;

        const handleLotCreated = (evt: LotCreatedEvent) => {
            setLots(prev => {
                const exists = prev.some(l => l.id === evt.lotId);
                if (exists) return prev;

                const newLot: LotResponseDto = {
                    id: evt.lotId,
                    title: evt.title,
                    startPrice: evt.startPrice,
                    currentPrice: evt.startPrice,
                    leaderUserId: null,
                    leaderUsername: null,
                    creatorUserId: evt.creatorId,
                    creatorUsername: evt.creatorUsername,
                    endsAt: evt.endsAt,
                    createdAt: evt.createdAt,
                    status: LotStatus.Active,
                };

                return [newLot, ...prev];
            });

            setTotalCount(prev => {
                const newCount = Math.max(0, prev + 1);
                setTotalPages(Math.max(1, Math.ceil(newCount / pageSize)));
                return newCount;
            });
        };

        const handleLotFinished = (evt: LotFinishedEvent) => {
            setLots(prev => {
                const filtered = prev.filter(l => l.id !== evt.lotId);
                if (filtered.length === prev.length) return prev;
                return filtered;
            });
            setTotalCount(prev => {
                const newCount = Math.max(0, prev - 1);
                setTotalPages(Math.max(1, Math.ceil(newCount / pageSize)));
                return newCount;
            });
        };

        connection.on('LotCreated', handleLotCreated);
        connection.on('LotFinished', handleLotFinished);

        return () => {
            connection.off('LotCreated', handleLotCreated);
            connection.off('LotFinished', handleLotFinished);
        };
    }, [connection, pageSize, totalCount]);

    const handlePageChange = (p: number) => {
        setPage(p);
        window.scrollTo({ top: 0, behavior: 'smooth' });
    };

    const handlePageSizeChange = (newSize: number) => {
        setPageSize(newSize);
        setPage(1);
        localStorage.setItem('pageSize', newSize.toString());
    };

    return (
        <div className="lots-page">
            <div className="lots-header">
                <div>
                    <h1>Активные торги</h1>
                    <p className="muted">Всего активных лотов: {totalCount}</p>
                </div>
            </div>

            {error && <div className="error">Ошибка: {error}</div>}
            {loading && <p className="muted">Загрузка…</p>}
            {!loading && lots.length === 0 && !error && (
                <div className="empty">
                    <p>Активных лотов пока нет</p>
                    <Link to="/finished" className="switch-link">
                        Перейти к завершённым →
                    </Link>
                </div>
            )}

            {!loading && lots.length > 0 && (
                <>
                    <div className="lots-grid">
                        {lots.map(lot => <LotCard key={lot.id} lot={lot} />)}
                    </div>

                    <div className="pagination-controls">
                        <Pagination
                            currentPage={page}
                            totalPages={totalPages}
                            onPageChange={handlePageChange}
                        />
                        <div className="page-size-selector">
                            <label htmlFor="pageSize">Показывать по:</label>
                            <select
                                id="pageSize"
                                value={pageSize}
                                onChange={(e) => handlePageSizeChange(Number(e.target.value))}
                                className="page-size-select"
                            >
                                {PAGE_SIZE_OPTIONS.map(size => (
                                    <option key={size} value={size}>{size}</option>
                                ))}
                            </select>
                        </div>
                    </div>
                </>
            )}
        </div>
    );
}