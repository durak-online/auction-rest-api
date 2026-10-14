import { useState } from 'react';
import { CreateLotForm } from './components/CreateLotForm';
import { LotView } from './components/LotView';
import type { LotResponseDto } from './types';
import './App.css';

export default function App() {
  const [activeLot, setActiveLot] = useState<LotResponseDto | null>(null);

  return (
      <div className="app">
        <header>
          <h1>🔨 Auction</h1>
          <p className="muted">MVP для проверки бэкенда</p>
        </header>

        <main>
          {activeLot ? (
              <>
                <button className="ghost" onClick={() => setActiveLot(null)}>
                  ← Создать другой лот
                </button>
                <LotView lotId={activeLot.id} />
              </>
          ) : (
              <CreateLotForm onCreated={setActiveLot} />
          )}
        </main>
      </div>
  );
}