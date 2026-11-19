import { Route, Routes, Link, useNavigate, useLocation } from 'react-router-dom';
import { LotDetailPage } from './pages/LotDetailPage';
import { AuthPage } from './pages/AuthPage';
import { AuthProvider, useAuth } from './context/AuthContext';
import { ProfilePage } from './pages/ProfilePage';
import { formatMoney } from './utils/format.ts';
import { AdminPage } from './pages/AdminPage';
import { ActiveLotsPage } from './pages/ActiveLotsPage.tsx';
import { FinishedLotsPage } from './pages/FinishedLotsPage.tsx';
import { CreateLotPage } from './pages/CreateLotPage.tsx';

function Header() {
    const { user, wallet, logout } = useAuth();
    const navigate = useNavigate();
    const location = useLocation();

    const isActive = location.pathname.startsWith('/active') || location.pathname === '/';
    const isFinished = location.pathname.startsWith('/finished');

    return (
        <header>
            <div className="header-top">
                <div className="header-brand">
                    <Link to="/" className="logo-link">
                        <h1>🔨 Auction</h1>
                    </Link>
                    <p className="muted">MVP для проверки бэкенда</p>
                </div>

                <div className="header-actions">
                    {user ? (
                        <>
                            {wallet && (
                                <div className="wallet-display">
                                    <span className="muted">Доступно:</span>
                                    <span
                                        className="wallet-balance"
                                        title={`${wallet.availableBalance.toLocaleString('ru-RU')} ₽`}
                                    >
                                        {formatMoney(wallet.availableBalance)}
                                    </span>
                                </div>
                            )}

                            {user?.role === 'Admin' && (
                                <button
                                    className="ghost btn-admin"
                                    onClick={() => navigate('/admin')}
                                >
                                    ⚙️ Админ
                                </button>
                            )}
                            <button
                                className="ghost btn-profile"
                                onClick={() => navigate('/profile')}
                            >
                                <span className="profile-icon">👤</span>
                                <span className="mono" style={{ fontWeight: 600 }}>@{user.username}</span>
                            </button>
                            <button
                                className="ghost btn-logout"
                                onClick={() => {
                                    logout();
                                    navigate('/');
                                }}
                            >
                                Выйти
                            </button>
                        </>
                    ) : (
                        <button onClick={() => navigate('/auth')}>Войти</button>
                    )}
                </div>
            </div>

            <nav className="tabs-row">
                <div className="tabs">
                    <Link
                        to="/active"
                        className={`tab ${isActive ? 'active' : ''}`}
                    >
                        🔥 Активные
                    </Link>
                    <Link
                        to="/finished"
                        className={`tab ${isFinished ? 'active' : ''}`}
                    >
                        🏁 Завершённые
                    </Link>
                </div>
                {user && (
                    <button
                        className="ghost btn-create"
                        onClick={() => navigate('/create')}
                    >
                        + Создать лот
                    </button>
                )}
            </nav>
        </header>
    );
}

export default function App() {
    return (
        <AuthProvider>
            <div className="app">
                <Header/>
                <main>
                    <Routes>
                        <Route path="/" element={<ActiveLotsPage/>}/>
                        <Route path="/active" element={<ActiveLotsPage/>}/>
                        <Route path="/finished" element={<FinishedLotsPage/>}/>
                        <Route path="/lots/:id" element={<LotDetailPage/>}/>
                        <Route path="/auth" element={<AuthPage/>}/>
                        <Route path="/profile" element={<ProfilePage/>}/>
                        <Route path="/admin" element={<AdminPage/>}/>
                        <Route path="/create" element={<CreateLotPage/>}/>
                    </Routes>
                </main>
            </div>
        </AuthProvider>
    );
}