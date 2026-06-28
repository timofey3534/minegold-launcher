# MineGold Launcher

WPF-лаунчер для серверов MineGold. Собирает Forge/Fabric окружение, синхронизирует моды с финского CDN-сервера и запускает Minecraft.

## Функции

- Лобби с двумя серверами: **MineGold Modded** (Forge 1.20.1) и **MineGold Vanilla** (Fabric 26.1.2)
- Автосинхронизация модов и шейдеров перед запуском (MD5-проверка, скачиваются только изменения)
- Проверка обновлений лаунчера при старте
- Пинг серверов и отображение онлайна
- Настройки RAM и JVM-аргументов

## Требования

- Windows 10/11
- .NET 8 Desktop Runtime
- Java 17+ (для Minecraft)

## Сборка

```
dotnet build src/MineGold.Launcher/MineGold.Launcher.csproj
```

---

## Обновление модов на сервере

Скрипт `server-tools/upload-mods.ps1` загружает папку `.jar` файлов на CDN-сервер в Финляндии и автоматически пересчитывает `mods-manifest.json`.

### Требования

- [PuTTY](https://www.putty.org) (нужны `plink` и `pscp` в PATH)

### Использование

**Обновить modded-моды** (папка по умолчанию: `../mods/`):
```powershell
.\server-tools\upload-mods.ps1
```

**Указать папку явно:**
```powershell
.\server-tools\upload-mods.ps1 -ModsDir "C:\Downloads\мои-моды"
```

**Обновить vanilla-моды:**
```powershell
.\server-tools\upload-mods.ps1 -ModsDir "C:\моды-ваниллы" -Server vanilla
```

**Без интерактивного ввода пароля** (для CI или автоматизации):
```powershell
$env:MINEGOLD_SSH_PASS = "пароль"
.\server-tools\upload-mods.ps1
```

### Что делает скрипт

1. Создаёт временную папку `/tmp/mg-upload` на сервере
2. Загружает все `.jar` через `pscp`
3. Копирует их в docker volume контейнера `minegold-updater` (`/data/<server>/mods/`)
4. Запускает Python внутри контейнера — пересчитывает MD5 и записывает `mods-manifest.json`
5. Чистит временные файлы
6. Проверяет доступность манифеста через CDN (`http://185.69.121.200:13377`)

### Структура CDN

```
http://185.69.121.200:13377/
├── modded/
│   ├── mods/               ← .jar файлы Forge 1.20.1
│   └── mods-manifest.json  ← { "files": [{ filename, url, md5, size }] }
└── vanilla/
    ├── mods/               ← .jar файлы Fabric 26.1.2
    ├── mods-manifest.json
    ├── shaderpacks/        ← .zip шейдеры
    └── shaderpacks-manifest.json
```

Манифест не кэшируется (nginx: `no-cache`), `.jar` кэшируются на 1 день.

---

## Структура проекта

```
src/
├── MineGold.Core/
│   ├── Config/ServerConfig.cs       ← адреса серверов, URL манифестов
│   ├── Models/ServerProfile.cs
│   └── Services/
│       ├── LaunchService.cs         ← установка Forge/Fabric, запуск процесса
│       ├── ModSyncService.cs        ← синхронизация модов по манифесту
│       ├── UpdateCheckService.cs    ← проверка обновлений лаунчера
│       ├── ServerStatusService.cs   ← пинг серверов
│       └── ProfileStorage.cs
└── MineGold.Launcher/
    ├── MainWindow.xaml / .cs
    └── Themes/
server-tools/
├── upload-mods.ps1     ← скрипт обновления модов
├── mod-updater.py      ← авто-обновление vanilla-модов с Modrinth (Docker cron)
├── docker-compose.yml
├── nginx.conf
└── Dockerfile
```

## Добавить обновление лаунчера

Чтобы лаунчер показывал кнопку «Скачать», положи на сервер файл:

```
http://185.69.121.200:13377/launcher/version.json
```

Формат:
```json
{
  "version": "1.1.0",
  "downloadUrl": "https://...",
  "changelog": "Описание изменений"
}
```

Лаунчер сравнивает с текущей версией (`UpdateCheckService.CurrentVersion = "1.0.0"`) и показывает зелёный баннер если на сервере версия новее.
