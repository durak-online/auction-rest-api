import { createContext, useContext, useState, type ReactNode, useEffect, useCallback } from 'react';
import type { AuthResponse, WalletBalanceChangedEvent, WalletResponseDto } from '../types';
import { api } from '../api/client.ts';
import * as signalR from '@microsoft/signalr';

interface AuthContextType {
    user: AuthResponse | null;
    wallet: WalletResponseDto | null;
    login: (data: AuthResponse) => void;
    logout: () => void;
    refreshWallet: () => Promise<void>;
    connection: signalR.HubConnection | null;
}

const AuthContext = createContext<AuthContextType | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
    const [user, setUser] = useState<AuthResponse | null>(() => {
        const saved = localStorage.getItem('user_info');
        return saved ? JSON.parse(saved) : null;
    });

    const [wallet, setWallet] = useState<WalletResponseDto | null>(null);
    const [connection, setConnection] = useState<signalR.HubConnection | null>(null);

    const refreshWallet = useCallback(async () => {
        if (!localStorage.getItem('jwt_token')) return;
        try {
            const data = await api.getWallet();
            setWallet(data);
        } catch (err) {
            console.error('Не удалось загрузить кошелек', err);
        }
    }, []);

    useEffect(() => {
        if (!user) return;
        const token = localStorage.getItem('jwt_token');
        if (!token) return;

        let cancelled = false;

        const conn = new signalR.HubConnectionBuilder()
            .withUrl('/hubs/auction', { accessTokenFactory: () => token })
            .withAutomaticReconnect()
            .build();

        conn.on('BalanceChanged', (evt: WalletBalanceChangedEvent) => {
            if (evt.userId !== user.userId) return;
            setWallet(prev => prev ? {
                ...prev,
                availableBalance: evt.availableBalance,
                reservedBalance: evt.reservedBalance,
                totalBalance: evt.availableBalance + evt.reservedBalance,
            } : null);
        });

        conn.onclose(() => setConnection(null));

        conn.onreconnected(() => {
            void Promise.all([
                conn.invoke('JoinUserGroup', user.userId),
                conn.invoke('JoinLotsGroup'),
            ]).catch(console.error);
        });

        conn.start()
            .then(() => Promise.all([
                conn.invoke('JoinUserGroup', user.userId),
                conn.invoke('JoinLotsGroup'),
            ]))
            .then(() => {
                if (cancelled) {
                    void conn.stop().catch(() => {
                    });
                    return;
                }
                setConnection(conn);
                void refreshWallet();
            })
            .catch(err => console.error('SignalR Connection Error: ', err));

        return () => {
            cancelled = true;
            void conn.stop().catch(() => {
            });
        };
    }, [user, refreshWallet]);

    useEffect(() => {
        const handleUnauthorized = () => {
            setUser(null);
            setWallet(null);
        };

        window.addEventListener('auth:unauthorized', handleUnauthorized);
        return () => window.removeEventListener('auth:unauthorized', handleUnauthorized);
    }, []);

    const login = (data: AuthResponse) => {
        localStorage.setItem('jwt_token', data.token);
        localStorage.setItem('user_info', JSON.stringify(data));
        setUser(data);
    };

    const logout = () => {
        localStorage.removeItem('jwt_token');
        localStorage.removeItem('user_info');
        setUser(null);
        setWallet(null);
    };

    return (
        <AuthContext.Provider value={{ user, wallet, login, logout, refreshWallet, connection }}>
            {children}
        </AuthContext.Provider>
    );
}

export function useAuth() {
    const context = useContext(AuthContext);
    if (!context) throw new Error('useAuth must be used within AuthProvider');
    return context;
}