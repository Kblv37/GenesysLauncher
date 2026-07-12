# Genesys Launcher

Автоматический запуск Genesys SIP Phone с управлением RM через GenesysRMManager.

## Назначение

- Выделяет RM (Resource Manager) через API GenesysRMManager
- Поддерживает heartbeat и reconnect при потере связи
- Управляет PENDING/reclaim при перезапуске
- Работает в fallback-режиме без сервера

## Структура папок

```
GenesysLauncher\
├── GenesysLauncher.exe
├── .env
└── Genesys SIP Phone\
    ├── GenesysSIPPhone.exe
    ├── Config\
    │   └── genesys_phoneConfig.xml
    └── остальные файлы Genesys
```

## Настройка

### .env

Скопируйте `.env.example` в `.env` и заполните:

```ini
SERVER_HOST=GENESYS-RM-SERVER
SERVER_PORT=8080
GENESYS_FOLDER=Genesys SIP Phone
```

| Параметр | Описание | По умолчанию |
|----------|----------|--------------|
| `SERVER_HOST` | Имя компьютера или IP сервера GenesysRMManager | — |
| `SERVER_PORT` | Порт HTTP API сервера | `8080` |
| `GENESYS_FOLDER` | Папка с Genesys SIP Phone (относительно EXE или абсолютный путь) | `Genesys SIP Phone` |

Приоритет: `.env` → `LauncherSettings` → автоматический поиск.

### Автоматический поиск

Если `.env` отсутствует, Launcher ищет Genesys SIP Phone рядом с `GenesysLauncher.exe`:

```
<папка EXE>\Genesys SIP Phone\GenesysSIPPhone.exe
```

## Первый запуск

1. Положите `GenesysLauncher.exe` в папку рядом с `Genesys SIP Phone\`
2. Создайте `.env` (см. выше)
3. Запустите `GenesysLauncher.exe`
4. Введите ФИО оператора (необязательно)
5. Нажмите «Запустить Genesys»

## Поведение

### Работа с сервером

| Сценарий | Поведение |
|----------|-----------|
| Сервер доступен | Allocate → heartbeat каждые 30 сек |
| Сервер недоступен | Fallback: запуск с текущим RM из XML |
| Сервер отключился | Heartbeat останавливается, запускается опрос /health каждые 10 сек |
| Сервер вернулся | Синхронизация текущего RM через /manual/change, heartbeat |

### Перезапуск

1. Остановка Genesys
2. Текущий RM → PENDING на сервере
3. Поиск PENDING RM для этого компьютера
4. Reclaim (возврат того же RM) или allocate нового
5. Очистка старых RM
6. Запуск Genesys

### Ручная смена RM

1. Измените RM в XML-конфигурации Genesys
2. FileSystemWatcher обнаружит изменение
3. Клиент уведомит сервер через `/manual/change`
4. Старый RM → PENDING, новый → MANUAL

### Закрытие Launcher

Если Genesys работает, Launcher предупредит. При закрытии:
- Heartbeat прекращается
- RM не освобождается (Genesys продолжает работать)
- При следующем запуске Launcher восстановит связь

## Production-сборка

```powershell
.\scripts\publish-win-x64.ps1
```

Результат: `publish\win-x64\` — self-contained сборка без необходимости .NET Runtime.

## Исходный код

```
GenesysLauncher/
├── Form1.cs              — главная форма (GUI, lifecycle)
├── Form1.Designer.cs     — дизайнер
├── Program.cs            — точка входа, загрузка .env
├── EnvLoader.cs          — чтение .env
├── ApiModels.cs          — DTO для HTTP API
├── RmServerClient.cs     — HTTP-клиент
├── LauncherSettings.cs   — модель настроек
├── LauncherSettingsService.cs — чтение/запись settings.json
├── LauncherSessionState.cs    — состояние сессии
├── GenesysConfigService.cs    — чтение/запись XML
├── GenesysProcessService.cs   — запуск/остановка процесса
├── GenesysPathResolver.cs     — поиск Genesys SIP Phone
├── GenesysPaths.cs            — модель путей
├── CardPanel.cs               — UI-компонент
├── SettingsForm.cs            — форма настроек
├── Assets/
│   └── launcher.ico           — иконка приложения
├── scripts/
│   └── publish-win-x64.ps1   — скрипт сборки
├── MANAGER_API_CHANGES.md     — серверный API (v1)
├── MANAGER_PENDING_CHANGES.md — серверный API (PENDING/reclaim)
└── SERVER_RECONNECT_CHANGES.md — серверный API (reconnect)
```

## Требования

- GenesysRMManager с HTTP API на порту 8080
- Genesys SIP Phone в папке `Genesys SIP Phone\`
- Windows x64
