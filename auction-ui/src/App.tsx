import { Route, Routes } from 'react-router-dom';
import { LotListPage } from './pages/LotListPage';
import { LotDetailPage } from './pages/LotDetailPage';

export default function App() {
    return (
        <div className="app">
            <header>
                <h1>🔨 Auction</h1>
                <p className="muted">MVP для проверки бэкенда</p>
            </header>

            <main>
                <Routes>
                    <Route path="/" element={<LotListPage />} />
                    <Route path="/lots/:id" element={<LotDetailPage />} />
                </Routes>
            </main>
        </div>
    );
}