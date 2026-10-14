import { useState } from 'react';
import { api } from '../api/client';
import type { LotResponseDto } from '../types';

interface Props {
    onCreated: (lot: LotResponseDto) => void;
}

export function CreateLotForm({ onCreated }: Props) {
    const [title, setTitle] = useState('Retro console Sega');
    const [startPrice, setStartPrice] = useState(1000);
    const [durationSeconds, setDuration] = useState(60);
    const [loading, setLoading] = useState(false);
    const [error, setError] = useState<string | null>(null);

    async function submit() {
        setLoading(true);
        setError(null);
        try {
            const lot = await api.createLot({ title, startPrice, durationSeconds });
            onCreated(lot);
        } catch (err) {
            setError((err as Error).message);
        } finally {
            setLoading(false);
        }
    }

    return (
        <form
            className="card"
            onSubmit={(e) => {
                e.preventDefault();
                void submit();
            }}
        >
            <h2>Создать лот</h2>

            <label>
                Название
                <input
                    value={title}
                    onChange={(e) => setTitle(e.target.value)}
                    placeholder="Retro console Sega"
                    required
                />
            </label>

            <div className="row">
                <label>
                    Стартовая цена, ₽
                    <input
                        type="number"
                        min={0.01}
                        step={0.01}
                        value={startPrice}
                        onChange={(e) => setStartPrice(Number(e.target.value))}
                        required
                    />
                </label>

                <label>
                    Длительность, сек
                    <input
                        type="number"
                        min={1}
                        value={durationSeconds}
                        onChange={(e) => setDuration(Number(e.target.value))}
                        required
                    />
                </label>
            </div>

            {error && <div className="error">{error}</div>}

            <button type="submit" disabled={loading}>
                {loading ? 'Создание…' : 'Создать'}
            </button>
        </form>
    );
}