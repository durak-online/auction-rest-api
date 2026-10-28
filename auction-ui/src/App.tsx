import { Route, Routes, Link, useNavigate } from 'react-router-dom';
import { LotListPage } from './pages/LotListPage';
import { LotDetailPage } from './pages/LotDetailPage';
import { AuthPage } from './pages/AuthPage';
import { AuthProvider, useAuth } from './context/AuthContext';
import { ProfilePage } from './pages/ProfilePage';
import { formatMoney } from './utils/format.ts';
import { AdminPage } from './pages/AdminPage';

function Header() {
    const { user, wallet, logout } = useAuth();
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
                    <div style={{ display: 'flex', alignItems: 'center', gap: 16 }}>
                        {wallet && (
                            <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'flex-end', fontSize: 13 }}>
                                <span className="muted">Доступно:</span>
                                <span
                                    style={{ fontWeight: 700, color: 'var(--green)', whiteSpace: 'nowrap' }}
                                    title={`${wallet.availableBalance.toLocaleString('ru-RU')} ₽`}
                                >
                                    {formatMoney(wallet.availableBalance)}
                                </span>
                            </div>
                        )}

                        {user?.role === 'Admin' && (
                            <button className="ghost" onClick={() => navigate('/admin')} style={{ color: 'var(--yellow)', borderColor: 'var(--yellow)' }}>
                                ⚙️ Админ
                            </button>
                        )}
                        
                        <button
                            className="ghost"
                            onClick={() => navigate('/profile')}
                            style={{ display: 'flex', alignItems: 'center', gap: '8px', color: 'var(--accent)', borderColor: 'var(--border)' }}
                        >
                            <span style={{ fontSize: '16px' }}>👤</span>
                            <span className="mono" style={{ fontWeight: 600 }}>@{user.username}</span>
                        </button>

                        <button className="ghost" onClick={() => { logout(); navigate('/'); }}>
                            Выйти
                        </button>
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
                        <Route path="/profile" element={<ProfilePage />} />
                        <Route path="/admin" element={<AdminPage />} />
                    </Routes>
                </main>
            </div>
        </AuthProvider>
    );
}