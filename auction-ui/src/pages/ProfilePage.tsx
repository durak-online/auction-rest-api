import { useEffect, useState } from 'react';
import { api } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { type LotResponseDto, type ReportReadyEvent, ReportStatus, type WalletReportResponseDto } from '../types';
import { LotCard } from '../components/LotCard';
import { SlotMachine } from '../components/SlotMachine.tsx';
import { formatMoney } from '../utils/format.ts';

const parseCsv = (csv: string) => {
    return csv.trim().split('\n').map(line => {
        const matches = line.match(/(".*?"|[^",]+)(?=\s*,|\s*$)/g) || [];
        const row = matches.map(m => m.replace(/^"|"$/g, '').replace(/""/g, '"'));

        if (line.includes('ИТОГО')) {
            return ['', '', 'ИТОГО:', row[row.length - 1]];
        }
        return row;
    });
};

export function ProfilePage() {
    const { user, wallet, connection } = useAuth();
    const [wonLots, setWonLots] = useState<LotResponseDto[]>([]);
    const [loadingLots, setLoadingLots] = useState(true);

    const [report, setReport] = useState<WalletReportResponseDto | null>(null);
    const [isGenerating, setIsGenerating] = useState(false);

    useEffect(() => {
        api.getWonLots()
            .then(setWonLots)
            .catch(console.error)
            .finally(() => setLoadingLots(false));
    }, []);

    useEffect(() => {
        if (!connection) return;

        const handleReportReady = (evt: ReportReadyEvent) => {
            if (report && evt.reportId === report.id) {
                api.getReport(evt.reportId)
                    .then(data => {
                        setReport(data);
                        setIsGenerating(false);
                    })
                    .catch(err => {
                        console.error("Не удалось загрузить готовый отчет", err);
                        setIsGenerating(false);
                    });
            }
        };

        connection.on('ReportReady', handleReportReady);

        return () => {
            connection.off('ReportReady', handleReportReady);
        };
    }, [connection, report]);

    const handleRequestReport = async () => {
        setIsGenerating(true);
        setReport(null);

        const to = new Date().toISOString();
        const from = new Date(Date.now() - 30 * 24 * 60 * 60 * 1000).toISOString();

        try {
            const res = await api.requestWalletReport(from, to);
            setReport({ id: res.reportId, status: ReportStatus.Pending });
        } catch (err) {
            alert((err as Error).message);
            setIsGenerating(false);
        }
    };

    const handleDownloadCsv = () => {
        if (!report?.content) return;
        const blob = new Blob(['\uFEFF' + report.content], { type: 'text/csv;charset=utf-8;' });
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.setAttribute('download', `wallet_report_${new Date().toISOString().slice(0, 10)}.csv`);
        document.body.appendChild(link);
        link.click();
        document.body.removeChild(link);
    };

    if (!user) return null;

    const parsedTable = report?.status === ReportStatus.Ready && report.content
        ? parseCsv(report.content)
        : null;

    return (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 24 }}>
            <div className="grid">
                <div className="card">
                    <h2>Мой профиль</h2>
                    <p className="muted">@{user.username}</p>

                    <div className="lot-stats"
                         style={{ marginTop: 16, borderTop: '1px solid var(--border)', paddingTop: 16 }}>
                        <div className="stat">
                            <span className="muted">Всего денег</span>
                            <span
                                className="value"
                                title={`${(wallet?.totalBalance || 0).toLocaleString('ru-RU')} ₽`}
                            >
                                {formatMoney(wallet?.totalBalance || 0)}
                            </span>
                        </div>
                        <div className="stat">
                            <span className="muted">Доступно</span>
                            <span
                                className="value"
                                style={{ color: 'var(--green)' }}
                                title={`${(wallet?.availableBalance || 0).toLocaleString('ru-RU')} ₽`}
                            >
                                {formatMoney(wallet?.availableBalance || 0)}
                            </span>
                        </div>
                        <div className="stat">
                            <span className="muted">В ставках</span>
                            <span
                                className="value"
                                style={{ color: 'var(--yellow)' }}
                                title={`${(wallet?.reservedBalance || 0).toLocaleString('ru-RU')} ₽`}
                            >
                                {formatMoney(wallet?.reservedBalance || 0)}
                            </span>
                        </div>
                    </div>
                </div>

                <SlotMachine/>
            </div>

            <div className="card">
                <div style={{
                    display: 'flex',
                    justifyContent: 'space-between',
                    alignItems: 'center',
                    marginBottom: 16
                }}>
                    <h3>Финансовая выписка</h3>
                    <div style={{ display: 'flex', gap: 12 }}>
                        <button onClick={handleRequestReport} disabled={isGenerating}>
                            {isGenerating ? 'Генерация...' : 'Запросить за 30 дней'}
                        </button>
                        {report?.status === ReportStatus.Ready && (
                            <button onClick={handleDownloadCsv} style={{ backgroundColor: 'var(--green)' }}>
                                Скачать CSV
                            </button>
                        )}
                    </div>
                </div>

                {report?.status === ReportStatus.Failed && (
                    <div className="error">Ошибка генерации: {report.errorMessage}</div>
                )}

                {parsedTable && (
                    <div style={{ overflowX: 'auto', marginTop: 16 }}>
                        <table style={{ width: '100%', textAlign: 'left', borderCollapse: 'collapse' }}>
                            <thead>
                                <tr style={{ borderBottom: '1px solid var(--border)' }}>
                                    {parsedTable[0].map((header, i) => (
                                        <th key={i} style={{ padding: '8px' }}>{header}</th>
                                    ))}
                                </tr>
                            </thead>
                            <tbody>
                                {parsedTable.slice(1).map((row, rowIndex) => {
                                    const isTotalRow = row[2] === 'ИТОГО:';
                                    const amount = parseFloat(row[3] || '0');

                                    return (
                                        <tr
                                            key={rowIndex}
                                            style={{
                                                borderBottom: '1px solid var(--border)',
                                                fontWeight: isTotalRow ? 'bold' : 'normal'
                                            }}
                                        >
                                            {row.map((cell, cellIndex) => {
                                                let cellColor = 'inherit';

                                                if (cellIndex === 3 && cell !== '0.00' && cell !== '') {
                                                    if (isTotalRow) {
                                                        cellColor = amount >= 0 ? 'var(--green)' : 'var(--red)';
                                                    } else {
                                                        cellColor = cell.includes('-') ? 'var(--red)' : 'var(--green)';
                                                    }
                                                }

                                                return (
                                                    <td key={cellIndex} style={{ padding: '8px', color: cellColor }}>
                                                        {cell}
                                                    </td>
                                                );
                                            })}
                                        </tr>
                                    );
                                })}
                            </tbody>
                        </table>
                    </div>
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
                            <LotCard key={lot.id} lot={lot}/>
                        ))}
                    </div>
                )}
            </div>
        </div>
    );
}