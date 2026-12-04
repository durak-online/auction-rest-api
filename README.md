# Auction

## Тестирование и покрытие кода

В проекте используются NUnit-тесты (`Tests/Auction.Tests.csproj`), включая интеграционные тесты на базе `WebApplicationFactory` и `Testcontainers` (PostgreSQL + RabbitMQ).

### Запуск тестов

```bash
# Только unit-тесты (быстро, без Docker)
dotnet test Tests/Auction.Tests.csproj --filter "Category!=Integration"

# Только интеграционные тесты (требуется запущенный Docker)
dotnet test Tests/Auction.Tests.csproj --filter "Category=Integration"

# Все тесты (unit + integration)
dotnet test Tests/Auction.Tests.csproj
```

### Проверка покрытия кода (Coverlet)

Замер покрытия с выводом сводной таблицы в консоль (автогенерируемые файлы из `Migrations/` и `obj/` исключены в `Auction.Tests.csproj`, флаг `--tl:off` отключает Terminal Logger .NET 10, скрывающий таблицу):

```bash
dotnet test Tests/Auction.Tests.csproj --tl:off -p:CollectCoverage=true
```