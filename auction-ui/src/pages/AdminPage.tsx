import { useEffect, useState } from 'react';
import { api } from '../api/client';
import { useAuth } from '../context/AuthContext';
import type { UserResponseDto } from '../types';

export function AdminPage() {
    const { user } = useAuth();
    const [users, setUsers] = useState<UserResponseDto[]>([]);

    useEffect(() => {
        if (user?.role === 'Admin') {
            api.getUsers().then(setUsers).catch(console.error);
        }
    }, [user]);

    const handleToggleBan = async (userId: string) => {
        try {
            const res = await api.toggleBan(userId);
            setUsers(prev => prev.map(u => u.id === userId ? { ...u, isBanned: res.isBanned } : u));
        } catch (err) {
            alert((err as Error).message);
        }
    };

    if (user?.role !== 'Admin') return <div className="error">Доступ запрещен.</div>;

    return (
        <div className="card">
            <h2>Панель управления (Админ)</h2>
            <table style={{ width: '100%', textAlign: 'left', marginTop: 16, borderCollapse: 'collapse' }}>
                <thead>
                <tr style={{ borderBottom: '1px solid var(--border)' }}>
                    <th style={{ padding: 8 }}>Пользователь</th>
                    <th style={{ padding: 8 }}>Роль</th>
                    <th style={{ padding: 8 }}>Статус</th>
                    <th style={{ padding: 8 }}>Действия</th>
                </tr>
                </thead>
                <tbody>
                {users.map(u => (
                    <tr key={u.id} style={{ borderBottom: '1px solid var(--border)' }}>
                        <td style={{ padding: 8, color: 'var(--accent)' }} className="mono">@{u.username}</td>
                        <td style={{ padding: 8 }}>{u.role}</td>
                        <td style={{ padding: 8 }}>
                            {u.isBanned ? <span className="badge red">Забанен</span> : <span className="badge green">Активен</span>}
                        </td>
                        <td style={{ padding: 8 }}>
                            {u.role !== 'Admin' && (
                                <button
                                    className="ghost"
                                    onClick={() => handleToggleBan(u.id)}
                                    style={{ color: u.isBanned ? 'var(--green)' : 'var(--red)', borderColor: u.isBanned ? 'var(--green)' : 'var(--red)' }}
                                >
                                    {u.isBanned ? 'Разбанить' : 'Забанить'}
                                </button>
                            )}
                        </td>
                    </tr>
                ))}
                </tbody>
            </table>
        </div>
    );
}