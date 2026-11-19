import { useNavigate } from 'react-router-dom';
import { CreateLotForm } from '../components/CreateLotForm';
import type { LotResponseDto } from '../types';

export function CreateLotPage() {
    const navigate = useNavigate();

    const handleCreated = (lot: LotResponseDto) => {
        navigate(`/lots/${lot.id}`);
    };

    return (
        <div style={{ maxWidth: 600, margin: '0 auto' }}>
            <CreateLotForm onCreated={handleCreated} />
        </div>
    );
}