# Auction

## Локальный запуск
Для локального запуска обязательно должны быть установлены Docker и minikube

Для разных ОС есть два скрипта:
- ```deploy-k8s.ps1``` - PowerShell скрипт для Windows
- ```deploy-k8s.sh``` - bash скрипт для Linux и MacOS (не проверялся в действии)

Сам скрипт проверяет доступность нужных ему сервисов, билдит образы (если код не менялся, то из-за кеша сбилдятся быстро),
затем подгружает в minikube только изменившиеся, а потом перезапускает только поды с изменившимися образами.
Если подов/образов еще не было, то они создадутся/подгрузятся

Далее для проброса портов нужна команда ```minikube tunnel```. Клиент будет доступен на http://localhost

## RabbitMQ + MassTransit

### Топология

#### WebApi
```
# Buisness
[WebApi] Publish(LotCreatedEvent) 
    └──> Exchange: Auction.Contracts.Events:LotCreatedEvent (Fanout)
            └──> Queue: LotCreated
                    └──> Queue: LotCreated_error (DLQ)
            └──> Queue: LotCreatedBot
                    └──> Queue: LotCreatedBot_error (DLQ)

[WebApi] Publish(BidPlacedEvent) 
    └──> Exchange: Auction.Contracts.Events:BidPlacedEvent (Fanout)
            └──> Queue: BidPlaced
                    └──> Queue: BidPlaced_error (DLQ)
            └──> Queue: BidPlacedBot
                    └──> Queue: BidPlacedBot_error (DLQ)

[WebApi] Publish(WalletBalanceChangedEvent) 
    └──> Exchange: Auction.Contracts.Events:WalletBalanceChangedEvent (Fanout)
            └──> Queue: WalletBalanceChanged
                    └──> Queue: WalletBalanceChanged_error (DLQ)
            └──> Queue: WalletBalanceChangedBot
                    └──> Queue: WalletBalanceChangedBot_error (DLQ)

[WebApi] Publish(GenerateWalletReportCommand) 
    └──> Exchange: Auction.Contracts.Commands:GenerateWalletReportCommand (Fanout)
            └──> Queue: GenerateWalletReport
                    └──> Queue: WalletBalanceChanged_error (DLQ)

# Admin
[WebApi] Publish(StartBotsCommand) 
    └──> Exchange: Auction.Contracts.Commands:StartBotsCommand (Fanout)
            └──> Queue: StartBots
                    └──> Queue: StartBots_error (DLQ)

[WebApi] Publish(StopBotsCommand) 
    └──> Exchange: Auction.Contracts.Commands:StopBotsCommand (Fanout)
            └──> Queue: StopBots
                    └──> Queue: StopBots_error (DLQ)
```

#### Worker
```
[Worker] Publish(WalletBalanceChangedEvent) 
    └──> Exchange: Auction.Contracts.Events:WalletBalanceChangedEvent (Fanout)
            └──> Queue: WalletBalanceChanged
                    └──> Queue: WalletBalanceChanged_error (DLQ)
            └──> Queue: WalletBalanceChangedBot
                    └──> Queue: WalletBalanceChangedBot_error (DLQ)

[Worker] Publish(LotFinishedEvent) 
    └──> Exchange: Auction.Contracts.Events:LotFinishedEvent (Fanout)
            └──> Queue: LotFinished
                    └──> Queue: LotFinished_error (DLQ)
            └──> Queue: WalletBalanceChangedBot
                    └──> Queue: LotFinishedBot_error (DLQ)

[Worker] Publish(ReportReadyEvent) 
    └──> Exchange: Auction.Contracts.Events:ReportReadyEvent (Fanout)
            └──> Queue: ReportReady
                    └──> Queue: ReportReady_error (DLQ)
```

### Обработка ошибок

1. **Повторные попытки (Retry)**: Для кратковременных сбоев (например, недоступность БД или RabbitMQ) настроены немедленные повторные попытки (`UseMessageRetry`).
2. **Отложенная доставка (Delayed Redelivery)**: Если проблема не исчезла, сообщение будет доставлено повторно с увеличивающимся интервалом (`UseDelayedRedelivery`).
3. **Очередь необработанных сообщений (DLQ)**: Если все повторные попытки исчерпаны, сообщение автоматически перемещается в очередь с суффиксом `_error` (например, `BidPlaced_error`). Это позволяет проанализировать ошибку и при необходимости переотправить сообщение вручную.
4. **Poison Messages**: Сообщения, которые не удалось десериализовать, автоматически изолируются в очередь с суффиксом `_skipped`.

## База данных (PostgreSQL 18 + EF Core)

### 1. Схема данных

Система использует реляционную СУБД **PostgreSQL 18** (через `Npgsql.EntityFrameworkCore.PostgreSQL`). Основные сущности:

- **`Users`** — пользователи и администраторы 
- **`Wallets`** — кошельки пользователей 
- **`Lots`** — аукционные лоты / фоновые задачи 
- **`Bids`** — журнал ставок по лотам 
- **`WalletReports`** - выписки истории ставок за период, запрашиваемые пользователями
- **`OutboxState`, `OutboxMessage`, `InboxState`** — служебные таблицы паттерна **Outbox** для гарантированной доставки доменных событий в RabbitMQ

### 2. Индексы для частых запросов

| Таблица | Индекс | Колонки | Назначение (какие запросы ускоряет) |
| :--- | :--- | :--- | :--- |
| `Users` | `IX_Users_Username` (Unique) | `(Username)` | Быстрый поиск пользователя при логине (`POST /api/auth/login`) и проверка уникальности при регистрации. |
| `Lots` | `IX_Lots_Status_EndsAt` | `(Status, EndsAt)` | Составной индекс под два самых частых запроса: выборку истёкших активных лотов воркером (`WHERE Status = Active AND EndsAt <= now ORDER BY EndsAt`) и пагинацию активных/завершённых торгов (`GET /api/lots/active`, `GET /api/lots/finished`). |
| `Lots` | `IX_Lots_Status`, `IX_Lots_EndsAt` | `(Status)`, `(EndsAt)` | Вспомогательные индексы фильтрации по статусу и сортировки по времени окончания. |
| `Lots` | `IX_Lots_LeaderUserId` | `(LeaderUserId)` | Выборка выигранных пользователем лотов в личном кабинете (`GET /api/lots/won`) и `JOIN` с таблицей `Users`. |
| `Lots` | `IX_Lots_CreatorUserId` | `(CreatorUserId)` | Быстрый `JOIN` с автором лота и контроль ссылочной целостности (`ON DELETE RESTRICT`). |
| `Bids` | `IX_Bids_LotId` | `(LotId)` | Получение истории ставок по конкретному лоту (`GET /api/lots/{id}/bids`). |
| `Bids` | `IX_Bids_UserId` | `(UserId)` | Выборка ставок пользователя и `JOIN` для отображения `Username`. |
| `Bids` | `IX_Bids_UserId_PlacedAt` | `(UserId, PlacedAt)` | Генерация выписок (`GenerateWalletReportConsumer`): позволяет за один шаг найти ставки конкретного пользователя (`UserId`) и отфильтровать их по временному диапазону (`PlacedAt`) без полного сканирования таблицы. |
| `OutboxMessage` | `IX_OutboxMessage_OutboxId_SequenceNumber`, `IX_OutboxMessage_EnqueueTime` | `(OutboxId, SequenceNumber)`, `(EnqueueTime)` | Вычитка очереди исходящих событий фоновым сервисом `BusOutboxDeliveryService`. |

### 3. Транзакции, атомарность и конкурентный доступ

1. **Оптимистичная блокировка ставок (`xmin`)**:
   У сущности `Lot` свойство `Version` привязано к системной колонке PostgreSQL `xmin`. При одновременных ставках на один лот пропускает только одну транзакцию, а конкурирующая получает `DbUpdateConcurrencyException`, отклоняет ставку и размораживает средства.
2. **Атомарные операции с балансом**:
   Резервирование (`TryReserveAsync`), возврат (`ReleaseReservedAsync`) и списание (`CommitReservedAsync`) средств выполняются одним атомарным SQL-запросом без состояния гонки (lost update). На уровне схемы БД дополнительно действуют ограничения `"AvailableBalance" >= 0` и `"ReservedBalance" >= 0`.
3. **Transactional Outbox**:
   Изменения таблиц (`Lots`, `Bids`, `Wallets`) и запись событий для RabbitMQ (`OutboxMessage`) сохраняются в **одной транзакции БД**. Это исключает потерю событий или рассинхрон между БД и брокером сообщений.

### 4. State Management и Lease-механизм для Worker

Для безопасной работы нескольких реплик `Auction.Worker` (`replicas: 2` в Kubernetes) используется механизм аренды (**Lease**) и отслеживания состояния прямо в таблице `Lots`:
- **`Status`**: жизненный цикл лота (`Active` → `Finished` / `Cancelled`).
- **`LeaseOwner` и `LeaseUntil`**: перед обработкой истёкшего лота воркер атомарно захватывает аренду (`TryAcquireLeaseAsync`) на `LeaseTtlSeconds` (10 сек) с проверкой `xmin`. Другая реплика воркера пропускает лоты с активным `LeaseUntil > UtcNow`. Если реплика упадёт в середине обработки, после истечения `LeaseUntil` лот автоматически подхватит живая реплика.
- **`Attempts`**: счётчик попыток финализации лота (увеличивается при каждом захвате lease). При достижении лимита (`Attempts >= 10`) проблемный лот исключается из выборки воркера, предотвращая бесконечный цикл ошибок.
- **`LastUpdated`**: временная метка последнего изменения состояния лота.

## Телеметрия

Единая настройка телеметрии вынесена в библиотеку `Auction.Observability` (`AddAuctionObservability` / `UseAuctionObservability`) и подключена ко всем сервисам (`Auction.WebApi`, `Auction.Worker`, `Auction.SignalR`, `Auction.Bots`).

### 1. Логирование (Serilog → stdout JSON → Filebeat → Elasticsearch → Grafana)

- **Формирование логов (`JsonLogFormatter` + `ActivityEnricher`)**:
  Все микросервисы пишут структурированные однострочные JSON-логи в `stdout`. Каждая запись автоматически обогащается полями:
    - `timestamp`, `level`, `message`, `exception`;
    - `serviceName` (`auction-webapi`, `auction-worker`, `auction-signalr`, `auction-bots`), `sourceContext`;
    - `traceId`, `spanId` (из текущего `Activity.Current` OpenTelemetry);
    - `correlationId` (сквозной `X-Correlation-ID`)
- **Сбор и доставка логов (Filebeat → Elasticsearch)**:
    - **В Kubernetes (`monitoring/filebeat-k8s.yml`, `k8s/33-filebeat.yaml`)**: Filebeat читает контейнерные логи из `/var/log/containers/*_auction_(webapi|worker|signalr|bots)-*.log` (`format: auto`), обогащает их метаданными подов через `add_kubernetes_metadata` и распаковывает JSON из поля `message` в корень документа через процессор `decode_json_fields`.
    - **В Docker Compose (`monitoring/filebeat.yml`)**: Filebeat читает `/var/lib/docker/containers/*/*.log`, обогащает события через `add_docker_metadata` (`unix:///var/run/docker.sock`), фильтрует только контейнеры `auction_webapi`, `auction_worker`, `auction_signalr`, `auction_bots` через `drop_event` и аналогично парсит JSON через `decode_json_fields`.
- **Визуализация и связка Logs ↔ Traces в Grafana (`datasources.yml`)**:
    - В Grafana настроен источник данных Elasticsearch по индексу `auction-app-logs-*`.
    - Поле `traceId` в логах настроено как `DataLink` на источник Jaeger (*Open Trace in Jaeger*).

### 2. Метрики (OpenTelemetry → Prometheus `/metrics` → Grafana)

Каждый сервис публикует метрики на эндпоинте `/metrics`:
- **Инфраструктурные метрики**: `http_server_request_duration_seconds` (RPS, коды ответов), метрики `HttpClient`, `.NET Runtime` и `MassTransit`, а также метрики очередей RabbitMQ (`rabbitmq_queue_messages_ready`, `rabbitmq_queue_messages_unacked`).
- **Кастомные бизнес-метрики (`AuctionTelemetry`)**:
    - `auction_lots_created_total` — количество созданных лотов;
    - `auction_bids_total{status="accepted|rejected"}` — количество принятых и отклонённых ставок;
    - `auction_lots_finished_total{has_winner="true|false"}` — количество завершённых торгов;
    - `auction_lot_finish_duration_seconds` — гистограмма времени обработки истёкшего лота воркером;
    - `auction_lots_active` и `auction_lots_pending_expiration` — текущее число активных лотов и очередь истёкших лотов, ожидающих финализации;
    - `auction_signalr_connections_active` и `auction_signalr_messages_sent_total{event=...}` — активные WebSocket-подключения и отправленные real-time уведомления.

### 3. Трассировки (OpenTelemetry → Jaeger) и примеры сквозных трасс

Контекст трассировки (`traceparent`) и `correlation_id` автоматически пробрасываются через HTTP, EF Core / Npgsql, MassTransit Outbox / RabbitMQ и SignalR. Шумовые фоновые запросы (`/health`, `/metrics` и корневые `Client`-спаны поллинга) отсекаются кастомным `DropOrphanClientRootSampler`.

### Пример сквозной распределённой трассы: ###

Ниже приведена реальная трасса фоновой финализации истёкшего лота с победителем (`ProcessExpiredLot`), проходящая через **PostgreSQL → Transactional Outbox → RabbitMQ → SignalR & Bots**:

```text
auction-worker  ProcessExpiredLot (13.51ms)
├── postgresql (2.46ms)  — захват lease-блокировки лота (TryAcquireLeaseAsync)
├── postgresql (437µs)   — открытие транзакции БД (BeginTransactionAsync)
├── postgresql (527µs)   — перевод лота в статус Finished (MarkFinishedAsync)
├── postgresql (166µs)   — списание замороженных средств победителя (CommitReservedAsync)
├── postgresql (796µs)   — зачисление средств продавцу лота (DepositAsync)
├── postgresql (345µs)   — чтение обновлённого баланса покупателя (GetByUserIdAsync)
├── postgresql (370µs)   — чтение обновлённого баланса продавца (GetByUserIdAsync)
├── postgresql (281µs)   — подготовка состояния MassTransit EF Outbox
│
├── outbox send (279µs)  — постановка события баланса покупателя в Outbox
│   └── outbox process (3.98ms) — асинхронная доставка из Outbox в RabbitMQ после коммита
│       └── Auction.Contracts.Events:WalletBalanceChangedEvent send (3.86ms)
│           ├── auction-signalr  WalletBalance receive (368µs)
│           │   └── WalletBalance process (125µs)
│           │       └── SignalR.BroadcastWalletBalanceChanged (6µs)
│           └── auction-bots     WalletBalanceChangedBotEvent receive (279µs)
│               └── WalletBalanceChangedBotEvent process (56µs)
│
├── auction-worker  outbox send (14µs) — постановка события баланса продавца в Outbox
│   └── outbox process (3.78ms)
│       └── Auction.Contracts.Events:WalletBalanceChangedEvent send (3.59ms)
│           ├── auction-signalr  WalletBalance receive (464µs)
│           │   └── WalletBalance process (145µs)
│           │       └── SignalR.BroadcastWalletBalanceChanged (9µs)
│           └── auction-bots     WalletBalanceChangedBotEvent receive (348µs)
│               └── WalletBalanceChangedBotEvent process (59µs)
│
├── auction-worker  outbox send (92µs) — постановка события завершения лота в Outbox
│   └── outbox process (4.77ms)
│       └── Auction.Contracts.Events:LotFinishedEvent send (4.61ms)
│           ├── auction-bots     LotFinishedBot receive (2.49ms)
│           │   └── LotFinishedBot process (1.89ms)
│           └── auction-signalr  LotFinished receive (654µs)
│               └── LotFinished process (301µs)
│                   └── SignalR.BroadcastLotFinished (135µs)
│
├── auction-worker  postgresql (175µs) — сохранение записей OutboxMessage (SaveChangesAsync)
├── postgresql (2.19ms)  — фиксация транзакции БД (CommitAsync)
└── postgresql (452µs)   — освобождение lease-блокировки в блоке finally (ReleaseLeaseAsync)
```

## Тестирование и покрытие кода

В проекте используются NUnit-тесты (`Auction.Tests/Auction.Tests.csproj`), включая интеграционные тесты на базе `WebApplicationFactory` и `Testcontainers` (PostgreSQL + RabbitMQ).

### Запуск тестов

```bash
# Только unit-тесты (быстро, без Docker)
dotnet test Auction.Tests/Auction.Tests.csproj --filter "Category!=Integration"

# Только интеграционные тесты (требуется запущенный Docker)
dotnet test Auction.Tests/Auction.Tests.csproj --filter "Category=Integration"

# Все тесты (unit + integration)
dotnet test Auction.Tests/Auction.Tests.csproj
```

### Проверка покрытия кода (Coverlet)

Замер покрытия с выводом сводной таблицы в консоль (автогенерируемые файлы из `Migrations/` и `obj/` исключены в `Auction.Tests.csproj`, флаг `--tl:off` отключает Terminal Logger .NET 10, скрывающий таблицу):

```bash
dotnet test Auction.Tests/Auction.Tests.csproj --tl:off -p:CollectCoverage=true
```