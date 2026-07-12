# GenesysRMManager — PENDING и возврат RM (MANAGER_PENDING_CHANGES)

Документ описывает фактически реализованный клиентский контракт для GenesysRMManager.

---

## 1. Статус PENDING

PENDING — временный статус RM, означающий «зарезервирован за предыдущим владельцем на 60 секунд».

**Состояния RM:**

| Статус | Описание | Busy? |
|--------|----------|-------|
| `FREE` | Свободен | Нет |
| `AUTO` | Автоназначен клиентом | Да |
| `MANUAL` | Назначен вручную оператором | Да |
| `PENDING` | Временно зарезервирован (60 сек) | Да |
| `OFFLINE` | Не отвечает | Да |
| `DISABLED` | Отключён администратором | Нет |

---

## 2. Жизненный цикл RM

### Первый запуск
1. Клиент → `POST /allocate` → сервер назначает `FREE` → `AUTO`
2. Запись в XML, запуск Genesys
3. Heartbeat каждые 30 сек

### Закрытие Genesys (кнопка «Выключить» или процесс завершён)
1. Клиент → `POST /pending` с `reason: "exit"`
2. Сервер: `AUTO` → `PENDING` (60 сек)
3. Через 60 секунд сервер: `PENDING` → `FREE`

### Перезапуск Genesys
1. Остановка Genesys
2. Клиент → `POST /pending` с `reason: "restart"`
3. Сервер: `AUTO` → `PENDING` (60 сек)
4. Клиент → `POST /reclaim` (попытка вернуть прежний RM)
5. Если success → тот же RM, `PENDING` → `AUTO`
6. Если fail → `POST /allocate` для нового RM
7. Запись, запуск, heartbeat

### Ручное изменение RM в Genesys
1. FileSystemWatcher детектирует смену RM в XML
2. Клиент → `POST /manual/change` с `oldRm`, `newRm`
3. Сервер: старый `AUTO` → `PENDING` (60 сек), новый `FREE` → `MANUAL`
4. Клиент обновляет `AssignedRm` на новый RM

---

## 3. Новые маршруты

### POST /pending

Перевод RM в PENDING (временное резервирование, 60 сек).

**Запрос:**
```json
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "rm": "5",
  "reason": "exit"
}
```

Поле `reason`:
- `"exit"` — Genesys закрыт, Launcher продолжает работу
- `"restart"` — перезапуск Genesys

**Ответ (200 OK):**
```json
{
  "success": true,
  "message": ""
}
```

**Логика:**
1. Найти RM по номеру
2. Если статус `AUTO` и `computerName` совпадает → статус = `PENDING`, запомнить `expiresAt` = текущее время + 60 сек
3. Если не найден или принадлежит другому → `success: false`
4. Через 60 секунд: автоматически `PENDING` → `FREE`, очистить все поля

---

### POST /reclaim

Попытка вернуть ранее зарезервированный RM.

**Запрос:**
```json
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "rm": "5"
}
```

**Ответ — успех (200 OK):**
```json
{
  "success": true,
  "assignedRm": "5",
  "message": ""
}
```

**Ответ — невозможен (200 OK):**
```json
{
  "success": false,
  "assignedRm": null,
  "message": "RM больше не зарезервирован"
}
```

**Логика:**
1. Найти RM по номеру
2. Если статус `PENDING` и `computerName` совпадает и не истёк `expiresAt`:
   - Статус → `AUTO`, обновить `lastHeartbeat`, `userFullName`
   - Вернуть `success: true`
3. Иначе → `success: false` с причиной:
   - `"RM больше не зарезервирован"` — статус уже `FREE`
   - `"RM принадлежит другому компьютеру"` — другой владелец
   - `"RM отключён"` — статус `DISABLED`
   - `"Время резерва истекло"` — `expiresAt` прошёл

---

### Обновление POST /heartbeat

Heartbeat теперь возвращает данные о состоянии RM.

**Запрос (без изменений):**
```json
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "rm": "5"
}
```

**Ответ (200 OK):**
```json
{
  "success": true,
  "rm": "5",
  "status": "AUTO",
  "disablePending": false,
  "message": ""
}
```

**Поля ответа:**

| Поле | Тип | Описание |
|------|-----|----------|
| `success` | bool | Heartbeat принят |
| `rm` | string | Номер RM |
| `status` | string | Текущий статус RM |
| `disablePending` | bool | `true` если администратор отключает этот RM |
| `message` | string | Доп. информация |

**Поведение клиента:**
- Если `disablePending = true` → логировать предупреждение, продолжать heartbeat
- При следующем перезапуске/закрытии — не пытаться вернуть этот RM
- Не останавливать работающий Genesys

---

### Обновление POST /manual/change

Сервер выполняет переход старого RM в PENDING автоматически.

**Запрос (без изменений):**
```json
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "oldRm": "5",
  "newRm": "8"
}
```

**Логика сервера:**
1. Старый RM (`AUTO`): статус → `PENDING`, `expiresAt` = +60 сек
2. Новый RM (`FREE`): статус → `MANUAL`, заполнить `computerName`, `userFullName`, `lastHeartbeat`
3. Если новый RM занят → `success: false`

---

### Обновление GET /status

Добавить поле `pending` в статистику и поля `pendingSeconds` / `disablePending` в каждый RM.

```json
{
  "statistics": {
    "total": 10,
    "free": 6,
    "busy": 2,
    "pending": 1,
    "disabled": 1
  },
  "rms": [
    {
      "number": "5",
      "status": "PENDING",
      "computerName": "PC-001",
      "userFullName": "Иванов Иван Иванович",
      "lastHeartbeat": "12.07.2026 13:00",
      "disableReason": "",
      "pendingSeconds": 45,
      "disablePending": false
    }
  ]
}
```

**Новые поля в RmInfo:**

| Поле | Тип | Описание |
|------|-----|----------|
| `pendingSeconds` | int | Секунды до освобождения (только для `PENDING`) |
| `disablePending` | bool | `true` если администратор отключает этот RM |

**Busy** = `AUTO` + `MANUAL` + `PENDING` + `OFFLINE`.

---

## 4. Очистка устаревших RM

Сервер должен автоматически:
- `PENDING` → `FREE` через 60 секунд
- `AUTO` без heartbeat более 120 сек → `PENDING` на 60 сек → `FREE`
- `PENDING` с `disablePending = true` → `DISABLED` вместо `FREE`

---

## 5. GUI Manager

### Таблица: столбец «ФИО оператора»

| RM | Статус | Компьютер | ФИО оператора | Последний heartbeat |
|----|--------|-----------|---------------|---------------------|

### Таблица: столбец «Осталось (сек)»

Для `PENDING` —倒计т до освобождения.

### Статистика

Добавить карточку «PENDING» с текущим числом.

### Журнал событий

```
ALLOCATE: RM 5 → PC-001 (Иванов И.И.)
PENDING:  RM 5 (reason: exit)
RECLAIM:  RM 5 → PC-001 (Иванов И.И.) — успех
RECLAIM:  RM 5 — недоступен: RM больше не зарезервирован
MANUAL:   RM 5 → RM 8 (PC-001, Иванов И.И.)
HEARTBEAT: RM 5 от PC-001
DISABLE:  RM 5 отключается администратором
```

### Кнопка «Обновить»

Принудительно обновить таблицу, статистику и журнал.

---

## 6. JSON-примеры клиентских запросов

### Allocate (без изменений)
```json
POST /allocate
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович"
}
```

### Pending (выход Genesys)
```json
POST /pending
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "rm": "5",
  "reason": "exit"
}
```

### Pending (перезапуск)
```json
POST /pending
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "rm": "5",
  "reason": "restart"
}
```

### Reclaim
```json
POST /reclaim
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "rm": "5"
}
```

### Heartbeat (без изменений в запросе)
```json
POST /heartbeat
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "rm": "5"
}
```

### Manual change (без изменений в запросе)
```json
POST /manual/change
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "oldRm": "5",
  "newRm": "8"
}
```

### Release (без изменений)
```json
POST /release
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "rm": "5"
}
```

---

## 7. Поток перезапуска (детально)

```
Клиент                              Сервер
  │                                   │
  │  Остановка Genesys                │
  │  Остановка heartbeat              │
  │  Остановка XML watcher            │
  │                                   │
  │  POST /pending (reason=restart) ──│  AUTO → PENDING (60 сек)
  │  ← 200 OK                        │
  │                                   │
  │  POST /reclaim ──────────────────│  PENDING → AUTO (если ещё PENDING)
  │  ← 200 OK {success, assignedRm}  │
  │                                   │
  │  [если success=true]              │
  │  Запись RM в XML                  │
  │  Запуск Genesys                   │
  │  Запуск heartbeat                 │
  │                                   │
  │  [если success=false]             │
  │  POST /allocate ─────────────────│  FREE → AUTO
  │  ← 200 OK {assignedRm}           │
  │  Запись нового RM в XML           │
  │  Запуск Genesys                   │
  │  Запуск heartbeat                 │
```

---

## 8. Промпт для ИИ GenesysRMManager

Скопируйте этот промпт и передайте ИИ серверной стороны:

---

**ПРОМПТ:**

Ты разрабатываешь GenesysRMManager — менеджер RM для Genesys SIP Phone на C# / .NET 8 / WinForms с встроенным HTTP API.

**Задача:** Добавить статус PENDING, возврат RM (reclaim), ФИО оператора, обновление heartbeat response, автоматическую очистку.

**Контекст:** Клиент (GenesysLauncher) уже реализован и отправляет запросы к твоему API. Твоя задача — реализовать серверную часть.

---

### Шаг 1: Изучи текущий код

Найди:
- Модель данных RM (RmItem или аналог)
- HTTP-обработчик
- GUI (таблица, статистика, журнал)
- Текущие маршруты

---

### Шаг 2: Расширь модель RmItem

Добавь поля:

```csharp
public string UserFullName { get; set; } = string.Empty;
public DateTime? ExpiresAt { get; set; }          // для PENDING
public bool DisablePending { get; set; }          // отключение админом
```

---

### Шаг 3: Реализуй POST /pending

Маршрут: `POST /pending`

Request:
```json
{
  "computerName": "string",
  "userFullName": "string",
  "rm": "string",
  "reason": "string"   // "exit" или "restart"
}
```

Response: `{ "success": true/false, "message": "" }`

Логика:
1. Найти RM по номеру
2. Если статус `AUTO` и `computerName` совпадает → `PENDING`, `ExpiresAt = now + 60s`
3. Иначе → `success: false`

---

### Шаг 4: Реализуй POST /reclaim

Маршрут: `POST /reclaim`

Request:
```json
{
  "computerName": "string",
  "userFullName": "string",
  "rm": "string"
}
```

Response:
```json
{
  "success": true,
  "assignedRm": "5",
  "message": ""
}
```

Логика:
1. Найти RM по номеру
2. Если `PENDING` и `computerName` совпадает и `ExpiresAt > now`:
   - `AUTO`, обновить heartbeat, userFullName
   - `success: true`
3. Иначе → `success: false`, message = причина

---

### Шаг 5: Обнови POST /heartbeat

Response должен содержать:
```json
{
  "success": true,
  "rm": "5",
  "status": "AUTO",
  "disablePending": false,
  "message": ""
}
```

---

### Шаг 6: Обнови POST /manual/change

Сервер выполняет:
1. Старый RM (`AUTO`) → `PENDING` (`ExpiresAt = now + 60s`)
2. Новый RM (`FREE`) → `MANUAL`
3. Если новый занят → `success: false`

---

### Шаг 7: Автоматическая очистка

Реализуй таймер/фоновую задачу:
- `PENDING` с истёкшим `ExpiresAt` → `FREE`
- `AUTO` без heartbeat > 120 сек → `PENDING` (60 сек) → `FREE`
- `PENDING` с `DisablePending = true` → `DISABLED`

---

### Шаг 8: Обнови GET /status

Добавь в статистику: `pending` (число RM в PENDING).

Добавь в каждый RM:
```json
{
  "pendingSeconds": 45,
  "disablePending": false
}
```

Busy = `AUTO` + `MANUAL` + `PENDING` + `OFFLINE`.

---

### Шаг 9: Обнови GUI

Таблица: добавь столбцы «ФИО оператора» и «Осталось (сек)».

Карточки: добавь «PENDING».

Журнал:
- `ALLOCATE: RM {n} → {pc} ({fio})`
- `PENDING:  RM {n} (reason: {reason})`
- `RECLAIM:  RM {n} → {pc} ({fio}) — успех/причина`
- `MANUAL:   RM {old} → RM {new} ({pc}, {fio})`
- `DISABLE:  RM {n} отключается администратором`

Добавь кнопку «Обновить».

---

### Шаг 10: Обнови API.md

Опиши все маршруты, включая новые.

---

### Шаг 11: Сборка

`dotnet build` → 0 ошибок, 0 предупреждений.

---

### Архитектурные требования

1. **Единый источник данных** — один список RM для API и GUI
2. **Обновление GUI через события** — при изменении данных
3. **Потокобезопасность** — `Invoke`/`BeginInvoke` для WinForms
4. **Сохрани существующие маршруты** — GET /health, GET /, GET /status, OPTIONS *
5. **Сериализация** — System.Text.Json
