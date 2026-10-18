import { Route, Routes, Link, useNavigate } from 'react-router-dom';
import { LotListPage } from './pages/LotListPage';
import { LotDetailPage } from './pages/LotDetailPage';
import { AuthPage } from './pages/AuthPage';
import { AuthProvider, useAuth } from './context/AuthContext';

function Header() {
    const { user, logout } = useAuth();
    const navigate = useNavigate();

    return (
        <header style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 32 }}>
            <div>
                <Link to="/" style={{ textDecoration: 'none', color: 'inherit' }}>
                    <h1 style={{ margin: 0, fontSize: 28 }}>🔨 Auction</h1>
                </Link>
                <p className="muted" style={{ margin: '4px 0 0' }}>MVP для проверки бэкенда</p>
            </div>

            <div>
                {user ? (
                    <div style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
                        <span className="mono" style={{ color: 'var(--accent)' }}>@{user.username}</span>
                        <button className="ghost" onClick={logout}>Выйти</button>
                    </div>
                ) : (
                    <button onClick={() => navigate('/auth')}>Войти</button>
                )}
            </div>
        </header>
    );
}

export default function App() {
    return (
        <AuthProvider>
            <div className="app">
                <Header />
                <main>
                    <Routes>
                        <Route path="/" element={<LotListPage />} />
                        <Route path="/lots/:id" element={<LotDetailPage />} />
                        <Route path="/auth" element={<AuthPage />} />
                    </Routes>
                </main>
            </div>
        </AuthProvider>
    );
}