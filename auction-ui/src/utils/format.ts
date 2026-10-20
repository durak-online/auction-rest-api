export function formatMoney(amount: number): string {
    if (amount >= 1_000_000_000) {
        return (amount / 1_000_000_000).toFixed(1).replace(/\.0$/, '') + ' млрд ₽';
    }
    if (amount >= 1_000_000) {
        return (amount / 1_000_000).toFixed(1).replace(/\.0$/, '') + ' млн ₽';
    }
    if (amount >= 10_000) {
        return (amount / 1_000).toFixed(1).replace(/\.0$/, '') + ' тыс. ₽';
    }
    return amount.toLocaleString('ru-RU') + ' ₽';
}