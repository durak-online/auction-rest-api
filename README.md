# Auction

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

# Admin
[WebApi] Publish(StartBotsCommand) 
    └──> Exchange: Auction.Contracts.Events:StartBotsCommand (Fanout)
            └──> Queue: StartBots
                    └──> Queue: StartBots_error (DLQ)

[WebApi] Publish(StopBotsCommand) 
    └──> Exchange: Auction.Contracts.Events:StopBotsCommand (Fanout)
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
```

### Обработка ошибок

1. **Повторные попытки (Retry)**: Для кратковременных сбоев (например, недоступность БД или RabbitMQ) настроены немедленные повторные попытки (`UseMessageRetry`).
2. **Отложенная доставка (Delayed Redelivery)**: Если проблема не исчезла, сообщение будет доставлено повторно с увеличивающимся интервалом (`UseDelayedRedelivery`).
3. **Очередь необработанных сообщений (DLQ)**: Если все повторные попытки исчерпаны, сообщение автоматически перемещается в очередь с суффиксом `_error` (например, `BidPlaced_error`). Это позволяет проанализировать ошибку и при необходимости переотправить сообщение вручную.
4. **Poison Messages**: Сообщения, которые не удалось десериализовать, автоматически изолируются в очередь с суффиксом `_skipped`.