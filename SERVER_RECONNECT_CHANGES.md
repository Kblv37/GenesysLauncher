# GenesysRMManager — Восстановление связи и поиск PENDING по ComputerName (SERVER_RECONNECT_CHANGES)

Документ описывает серверные требования для поддержки восстановления связи клиент↔сервер и поиска PENDING RM по ComputerName.

---

## 1. Контекст

Клиент (GenesysLauncher) реализует два сценария, требующих серверной поддержки:

### Сценарий A: Сервер запускается позже клиента
1. Genesys запущен в fallback-режиме (сервер недоступен)
2. Сервер запускается позже
3. Клиент обнаруживает сервер через опрос `/health` каждые 10 секунд
4. Клиент синхронизирует текущий RM через `/manual/change` (с пустым `oldRm`)
5. Запускается heartbeat

### Сценарий B: Перезапуск с возвратом PENDING RM
1. Клиент останавливает Genesys
2. Клиент отправляет `/pending` для текущего RM
3. Клиент ищет PENDING RM, принадлежащий этому ComputerName, через `GET /status`
4. Если найден → `/reclaim`
5. Если не найден → `/allocate`

---

## 2. Требования к серверу

### 2.1. GET /status — PENDING RMs с computerName

Клиент фильтрует PENDING RMs по `computerName` из ответа `GET /status`.

**Требование:** Массив `rms` в ответе `GET /status` должен включать RM со статусом `PENDING` с заполненным полем `computerName`.

```json
{
  "rms": [
    {
      "number": "799974",
      "status": "PENDING",
      "computerName": "PC-001",
      "userFullName": "Иванов Иван Иванович",
      "lastHeartbeat": "12.07.2026 13:00",
      "pendingSeconds": 45,
      "disablePending": false
    }
  ]
}
```

Если текущая реализация `GET /status` **не включает** PENDING RMs в массив `rms` или не заполняет `computerName` для PENDING, необходимо расширить.

### 2.2. POST /manual/change — поддержка пустого oldRm

Клиент вызывает `/manual/change` с пустым `oldRm` для регистрации RM, которого нет на сервере:

```json
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "oldRm": "",
  "newRm": "799974"
}
```

**Ожидаемое поведение:**
- Шаг 1 (освобождение oldRm): пропустить, если `oldRm` пуст
- Шаг 2 (назначение newRm): статус → `MANUAL`, заполнить `computerName`, `userFullName`, `lastHeartbeat`

**Если сервер не поддерживает пустой `oldRm`:**

Создать дополнительный маршрут:

```
POST /register
```

**Request:**
```json
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "rm": "799974"
}
```

**Response:**
```json
{
  "success": true,
  "message": ""
}
```

**Логика:**
1. Найти RM по номеру
2. Если статус `FREE` → статус = `MANUAL`, заполнить `computerName`, `userFullName`, `lastHeartbeat`
3. Если уже занят другим клиентом → `success: false`
4. Если RM уже принадлежит этому компьютеру → `success: true` (идемпотентно)

---

## 3. Клиентский код (реализовано)

### Опрос сервера
```
Фоновый цикл: /health каждые 10 сек
Одно CancellationTokenSource, без дублирования
Тихий режим: ошибки не логируются
```

### Синхронизация при восстановлении
```
1. /health → OK
2. ReadRm из XML
3. GET /status → проверить, есть ли RM с этим number + computerName
4. Если нет → POST /manual/change (oldRm="", newRm=currentRm)
5. AssignedRm = currentRm, HasServerAssignment = true
6. Запуск heartbeat
7. Лог: "Связь с сервером восстановлена. RM синхронизирован: {rm}."
```

### Поиск PENDING при перезапуске
```
1. GET /status → фильтр: status=PENDING, computerName=мой
2. OrderByDescending(LastHeartbeat) → самый новый
3. POST /reclaim для найденного PENDING RM
4. Если не найден или reclaim fail → POST /allocate
5. CleanupOldRmsAsync: освободить все остальные RMs этого компьютера
```

---

## 4. Промпт для ИИ серверной стороны

---

**ПРОМПТ:**

Ты разрабатываешь GenesysRMManager — менеджер RM для Genesys SIP Phone на C# / .NET 8 / WinForms с встроенным HTTP API.

**Задача:** Расширить серверную логику для поддержки восстановления связи клиент↔сервер и поиска PENDING RM по ComputerName.

---

### Текущее поведение (проверить)

1. `GET /status` — включает ли массив `rms` RM со статусом `PENDING`? Заполнено ли `computerName` для PENDING?
2. `POST /manual/change` — обрабатывает ли пустой `oldRm`? Или возвращает ошибку?

---

### Если GET /status НЕ включает PENDING RMs

Добавить в массив `rms` все RM, включая PENDING:

```json
{
  "number": "799974",
  "status": "PENDING",
  "computerName": "PC-001",
  "userFullName": "...",
  "lastHeartbeat": "...",
  "pendingSeconds": 45,
  "disablePending": false
}
```

---

### Если POST /manual/change НЕ обрабатывает пустой oldRm

Добавить маршрут `POST /register`:

Request:
```json
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "rm": "799974"
}
```

Response:
```json
{
  "success": true,
  "message": ""
}
```

Логика:
1. Найти RM по номеру
2. Если `FREE` → статус = `MANUAL`, заполнить все поля
3. Если занят другим → `success: false`
4. Если уже принадлежит этому компьютеру → `success: true`

---

### Или: изменить POST /manual/change для поддержки пустого oldRm

В существующем обработчике `POST /manual/change`:

```csharp
// Текущая логика (предполагаемая):
// 1. Освободить oldRm (FREE)
// 2. Назначить newRm (MANUAL)

// Новая логика:
if (!string.IsNullOrEmpty(oldRm))
{
    // Шаг 1: освободить старый RM
    var oldItem = rms.FirstOrDefault(r => r.Number == oldRm);
    if (oldItem != null)
    {
        oldItem.Status = "PENDING";
        oldItem.ExpiresAt = DateTime.Now.AddSeconds(60);
    }
}

// Шаг 2: назначить новый RM (без изменений)
var newItem = rms.FirstOrDefault(r => r.Number == newRm);
if (newItem != null && newItem.Status == "FREE")
{
    newItem.Status = "MANUAL";
    newItem.ComputerName = computerName;
    newItem.UserFullName = userFullName;
    newItem.LastHeartbeat = DateTime.Now;
    return Success();
}
```

---

### Шаги реализации

1. Проверить текущий `GET /status` — возвращает ли PENDING RMs с computerName
2. Проверить `POST /manual/change` — обрабатывает ли пустой oldRm
3. Внести необходимые изменения
4. `dotnet build` → 0 ошибок, 0 предупреждений

---

### Архитектурные требования

1. **Единый источник данных** — один список RM для API и GUI
2. **PENDING RMs в /status** — клиент должен видеть PENDING RMs для фильтрации по ComputerName
3. **Идемпотентность** — повторный вызов `/manual/change` или `/register` для того же RM и компьютера не должен ломать данные
4. **Потокобезопасность** — обновление GUI через `Invoke`/`BeginInvoke`
5. **Сериализация** — System.Text.Json, `application/json; charset=utf-8`

---

## 5. Тестирование

### Сценарий A: Сервер запускается позже
1. Запустить Genesys без сервера (fallback)
2. Запустить сервер
3. Через максимум 10 секунд: RM появляется в Manager
4. В журнале клиента: "Связь с сервером восстановлена. RM синхронизирован: {rm}."

### Сценарий B: Перезапуск с возвратом PENDING
1. Genesys запущен с RM 799974
2. Нажать "Перезапустить"
3. Клиент: `/pending` для 799974
4. Клиент: `GET /status` → находит PENDING 799974 для этого компьютера
5. Клиент: `/reclaim` → RM 799974 возвращён
6. Genesys запущен с RM 799974
7. В Manager: за компьютером только один активный RM (799974)
