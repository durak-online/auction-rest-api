import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api } from '../api/client';
import { LotCard } from '../components/LotCard';
import { Pagination } from '../components/Pagination';
import type { LotResponseDto } from '../types';

const PAGE_SIZE_OPTIONS = [10, 20, 50, 100];
const DEFAULT_PAGE_SIZE = 20;

export function FinishedLotsPage() {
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

    const load = useCallback(async (p: number, size: number) => {
        setLoading(true);
        setError(null);
        try {
            const res = await api.getFinishedLots(p, size);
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
                    <h1>Завершённые торги</h1>
                    <p className="muted">Всего завершённых лотов: {totalCount}</p>
                </div>
            </div>

            {error && <div className="error">Ошибка: {error}</div>}
            {loading && <p className="muted">Загрузка…</p>}
            {!loading && lots.length === 0 && !error && (
                <div className="empty">
                    <p>Завершённых лотов пока нет</p>
                    <Link to="/active" className="switch-link">
                        ← Перейти к активным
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