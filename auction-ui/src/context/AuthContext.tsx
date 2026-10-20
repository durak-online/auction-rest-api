import { createContext, useContext, useState, type ReactNode, useEffect, useCallback } from 'react';
import type { AuthResponse, WalletResponseDto } from '../types';
import { api } from '../api/client.ts';

interface AuthContextType {
    user: AuthResponse | null;
    wallet: WalletResponseDto | null;
    login: (data: AuthResponse) => void;
    logout: () => void;
    refreshWallet: () => Promise<void>;
}

const AuthContext = createContext<AuthContextType | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
    const [user, setUser] = useState<AuthResponse | null>(() => {
        const saved = localStorage.getItem('user_info');
        return saved ? JSON.parse(saved) : null;
    });

    const [wallet, setWallet] = useState<WalletResponseDto | null>(null);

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
        const handleUnauthorized = () => {
            setUser(null);
            setWallet(null);
        };

        window.addEventListener('auth:unauthorized', handleUnauthorized);
        return () => window.removeEventListener('auth:unauthorized', handleUnauthorized);
    }, []);

    useEffect(() => {
        if (!user) return;

        let active = true;

        const load = async () => {
            try {
                const data = await api.getWallet();
                if (active) setWallet(data);
            } catch (err) {
                console.error('Не удалось загрузить кошелек', err);
            }
        };

        void load();
        const interval = setInterval(() => void load(), 5000);

        return () => {
            active = false;
            clearInterval(interval);
        };
    }, [user]);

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
        <AuthContext.Provider value={{ user, wallet, login, logout, refreshWallet  }}>
            {children}
        </AuthContext.Provider>
    );
}

export function useAuth() {
    const context = useContext(AuthContext);
    if (!context) throw new Error('useAuth must be used within AuthProvider');
    return context;
}