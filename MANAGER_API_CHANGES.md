# GenesysRMManager — Требуемые изменения серверного API  (MANAGER_API_CHANGES)

Документ подготовлен на основе реализованного клиентского кода (GenesysLauncher).

---

## 1. Новое поле: `userFullName`

Поле `userFullName` (string) должно быть добавлено во все серверные модели, связанные с RM.

### Модель `RmItem` (или аналог)

Добавить поле:

```csharp
public string UserFullName { get; set; } = string.Empty;
```

### Ответ `GET /status`

Поле `userFullName` должно возвращаться в каждом элементе массива `rms`:

```json
{
  "number": "5",
  "status": "AUTO",
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "lastHeartbeat": "12.07.2026 13:00",
  "disableReason": ""
}
```

Для свободных RM поле должно быть пустой строкой `""`.

---

## 2. Новые маршруты (POST)

### POST /allocate

Выделение свободного RM клиенту.

**Запрос:**
```json
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович"
}
```

**Ответ (200 OK):**
```json
{
  "success": true,
  "assignedRm": "5",
  "message": ""
}
```

**Ответ — нет свободных RM (200 OK):**
```json
{
  "success": false,
  "assignedRm": null,
  "message": "Нет свободных RM"
}
```

**Логика:**
1. Найти первый RM со статусом `FREE`
2. Если не найден → вернуть `success: false`
3. Установить статус `AUTO`, заполнить `computerName`, `userFullName`, `lastHeartbeat` = текущее время
4. Сохранить в общий источник данных
5. Обновить GUI

---

### POST /heartbeat

Периодический heartbeat от клиента (каждые 30 секунд).

**Запрос:**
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
  "message": ""
}
```

**Логика:**
1. Найти RM по номеру
2. Если статус `AUTO` и `computerName` совпадает → обновить `lastHeartbeat` = текущее время, обновить `userFullName`
3. Если RM не найден или принадлежит другому компьютеру → вернуть `success: false`
4. Обновить GUI (столбец «Последний heartbeat»)

---

### POST /manual/change

Уведомление о ручном изменении RM в Genesys.

**Запрос:**
```json
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "oldRm": "5",
  "newRm": "8"
}
```

**Ответ (200 OK):**
```json
{
  "success": true,
  "message": ""
}
```

**Логика:**
1. Освободить старый RM: статус → `FREE`, очистить `computerName`, `userFullName`, `lastHeartbeat`
2. Назначить новый RM: статус → `MANUAL`, заполнить `computerName`, `userFullName`, `lastHeartbeat` = текущее время
3. Если новый RM уже занят другим клиентом → вернуть `success: false`
4. Сохранить в общий источник данных
5. Обновить GUI

---

### POST /release

Освобождение RM клиентом.

**Запрос:**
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
  "message": ""
}
```

**Логика:**
1. Найти RM по номеру
2. Если статус `AUTO` или `MANUAL` и `computerName` совпадает → статус → `FREE`, очистить `computerName`, `userFullName`, `lastHeartbeat`
3. Если RM не найден или принадлежит другому компьютеру → вернуть `success: false`
4. Сохранить в общий источник данных
5. Обновить GUI

---

## 3. Обновление API.md

После реализации обновить файл `API.md`:

- Добавить описание поле `userFullName` в таблицу `rms` маршрута `GET /status`
- Добавить раздел `POST /allocate` с описанием запроса, ответа и статус-кодов
- Добавить раздел `POST /heartbeat`
- Добавить раздел `POST /manual/change`
- Добавить раздел `POST /release`

---

## 4. Обновление GUI Manager

### Главная таблица

После каждого API-запроса таблица должна автоматически обновляться:

| RM | Статус | Компьютер | ФИО оператора | Последний heartbeat |
|----|--------|-----------|---------------|---------------------|
| 1 | FREE | — | — | — |
| 5 | AUTO | PC-001 | Иванов Иван Иванович | 12.07.2026 13:00 |
| 8 | MANUAL | PC-002 | Петров Пётр Петрович | 12.07.2026 12:58 |

### Таблица управления RM

Та же структура с добавленным столбцом ФИО.

### Карточки статистики

Обновлять counts (total, free, busy, disabled) после каждого изменения.

### Журнал событий

Записывать:
- `ALLOCATE: RM {number} → {computerName} ({userFullName})`
- `HEARTBEAT: RM {number} от {computerName}`
- `MANUAL: RM {oldRm} → {newRm} ({computerName}, {userFullName})`
- `RELEASE: RM {number} от {computerName}`

---

## 5. Архитектурные требования

1. **Единый источник данных** — один список `RmItem`, который используется и HTTP API, и GUI. Не дублировать данные.
2. **Обновление GUI через события** — при изменении данных в источнике подписчики (GUI) получают уведомление и обновляют отображение.
3. **Потокобезопасность WinForms** — обновление GUI только через `Invoke`/`BeginInvoke` из любого потока.
4. **Сохранение существующих маршрутов** — `GET /health`, `GET /`, `GET /status`, `OPTIONS *` остаются без изменений (расширяются полями).
5. **Сериализация** — `System.Text.Json`, формат `application/json; charset=utf-8`.

---

## 6. Промпт для ИИ серверной стороны

Скопируйте этот промпт и передайте ИИ, который разрабатывает GenesysRMManager:

---

**ПРОМПТ:**

Ты разрабатываешь серверное приложение GenesysRMManager на C# / .NET 8 / WinForms. Это менеджер RM (Resource Manager) для Genesys SIP Phone с встроенным HTTP API на порту 8080.

**Задача:** Implement new POST endpoints and extend the data model based on the client specification below.

**Шаг 1: Изучи текущий код**

Изучи текущий GenesysRMManager. Найди:
- Класс/модель данных RM (RmItem или аналог)
- HTTP-обработчик (HTTP listener, маршруты)
- GUI (главная таблица, статистика, журнал)
- Текущие маршруты: GET /health, GET /, GET /status, OPTIONS *

**Шаг 2: Добавь поле `userFullName`**

В модель RM добавь:
```csharp
public string UserFullName { get; set; } = string.Empty;
```

В ответе `GET /status` поле `userFullName` должно возвращаться в каждом RM:
- Для `FREE` — пустая строка `""`
- Для `AUTO` / `MANUAL` — ФИО оператора

**Шаг 3: Реализуй POST /allocate**

Маршрут: `POST /allocate`

Request body:
```json
{
  "computerName": "string",
  "userFullName": "string"
}
```

Response (200 OK):
```json
{
  "success": true,
  "assignedRm": "5",
  "message": ""
}
```

Логика:
1. Найти первый RM со статусом `FREE`
2. Если нет → `{ "success": false, "assignedRm": null, "message": "Нет свободных RM" }`
3. Установить: статус=`AUTO`, computerName, userFullName, lastHeartbeat=текущее время
4. Сохранить в общий источник данных
5. Обновить GUI (таблицу, статистику, журнал)

**Шаг 4: Реализуй POST /heartbeat**

Маршрут: `POST /heartbeat`

Request body:
```json
{
  "computerName": "string",
  "userFullName": "string",
  "rm": "string"
}
```

Response (200 OK):
```json
{
  "success": true,
  "message": ""
}
```

Логика:
1. Найти RM по номеру
2. Если статус `AUTO` и computerName совпадает → обновить lastHeartbeat, userFullName
3. Иначе → `{ "success": false, "message": "RM не найден или принадлежит другому компьютеру" }`
4. Обновить GUI

**Шаг 5: Реализуй POST /manual/change**

Маршрут: `POST /manual/change`

Request body:
```json
{
  "computerName": "string",
  "userFullName": "string",
  "oldRm": "string",
  "newRm": "string"
}
```

Response (200 OK):
```json
{
  "success": true,
  "message": ""
}
```

Логика:
1. Освободить oldRm: статус=`FREE`, очистить computerName, userFullName, lastHeartbeat
2. Назначить newRm: статус=`MANUAL`, заполнить computerName, userFullName, lastHeartbeat
3. Если newRm уже занят → `{ "success": false, "message": "RM занят" }`
4. Сохранить, обновить GUI

**Шаг 6: Реализуй POST /release**

Маршрут: `POST /release`

Request body:
```json
{
  "computerName": "string",
  "userFullName": "string",
  "rm": "string"
}
```

Response (200 OK):
```json
{
  "success": true,
  "message": ""
}
```

Логика:
1. Найти RM по номеру
2. Если статус `AUTO` или `MANUAL` и computerName совпадает → статус=`FREE`, очистить все поля
3. Иначе → `{ "success": false, "message": "RM не найден или принадлежит другому компьютеру" }`
4. Сохранить, обновить GUI

**Шаг 7: Обнови GUI**

После каждого API-запроса автоматически обновляй:
- Таблицу на Главной вкладке
- Таблицу управления RM
- Карточки статистики (total, free, busy, disabled)
- Журнал событий

Структура таблицы:

| RM | Статус | Компьютер | ФИО оператора | Последний heartbeat |
|----|--------|-----------|---------------|---------------------|

Журнал событий:
- `ALLOCATE: RM {number} → {computerName} ({userFullName})`
- `HEARTBEAT: RM {number} от {computerName}`
- `MANUAL: RM {oldRm} → {newRm} ({computerName}, {userFullName})`
- `RELEASE: RM {number} от {computerName}`

**Шаг 8: Архитектурные требования**

1. **Единый источник данных** — один список RM для HTTP API и GUI. Не дублировать.
2. **Обновление GUI через события** — при изменении данных подписчики получают уведомление.
3. **Потокобезопасность** — обновление WinForms контролов только через `Invoke`/`BeginInvoke`.
4. **Сохрани существующие маршруты** — GET /health, GET /, GET /status, OPTIONS * остаются.
5. **Сериализация** — System.Text.Json, `application/json; charset=utf-8`.

**Шаг 9: Обнови API.md**

После реализации обнови файл `API.md`:
- Добавь `userFullName` в таблицу `rms` маршрута `GET /status`
- Опиши POST /allocate, POST /heartbeat, POST /manual/change, POST /release

**Шаг 10: Сборка**

Выполни `dotnet build`. Убедись: 0 ошибок, 0 предупреждений.

---

## 7. JSON-примеры клиентских запросов

Клиент отправляет следующие JSON:

### Allocate
```json
POST /allocate
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович"
}
```

### Heartbeat
```json
POST /heartbeat
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "rm": "5"
}
```

### Manual change
```json
POST /manual/change
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "oldRm": "5",
  "newRm": "8"
}
```

### Release
```json
POST /release
{
  "computerName": "PC-001",
  "userFullName": "Иванов Иван Иванович",
  "rm": "5"
}
```
