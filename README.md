# MineGold Launcher

Лаунчер для серверов MineGold. Собирает NeoForge/Fabric окружение, синхронизирует моды с CDN-сервера и запускает Minecraft.

- Windows: WPF-версия (`src/MineGold.Launcher`)
- Linux (Arch): Avalonia-версия (`src/MineGold.Avalonia`, ветка `avalonia`) — тот же функционал

## Функции

- Лобби с двумя серверами: **MineGold Modded** (NeoForge 1.21.1, 197 модов) и **MineGold Vanilla** (Fabric 26.2)
- Автосинхронизация модов и шейдеров перед запуском (MD5-проверка, скачиваются только изменения)
- Проверка обновлений лаунчера при старте
- Пинг серверов и отображение онлайна
- Настройки RAM и JVM-аргументов

## Требования

- Windows 10/11 или Linux (Arch, X11/Wayland)
- Java 21+ (для Minecraft, на Arch: `sudo pacman -S jdk21-openjdk`)

Лаунчер self-contained — .NET ставить не нужно (рантайм внутри).

## Сборка

Windows (WPF):

```
dotnet build src/MineGold.Launcher/MineGold.Launcher.csproj
```

Linux (Avalonia, ветка `avalonia`):

```
dotnet publish src/MineGold.Avalonia/MineGold.Avalonia.csproj -c Release -r linux-x64 --self-contained
```

Установка на Arch:

```
sh installer/linux/install.sh
```

Зависимости установки: `curl`, `unzip`, Java 17+. Данные игры: `~/.config/MineGold`.

---

## Обновление модов на сервере

Скрипт `server-tools/upload-mods.ps1` загружает папку `.jar` файлов на CDN-сервер в Финляндии и автоматически пересчитывает `mods-manifest.json`.

### Требования

- [PuTTY](https://www.putty.org) (нужны `plink` и `pscp` в PATH)

### Использование

**Обновить neoforge-моды** (сборка нового сезона 1.21.1):
```powershell
.\server-tools\upload-mods.ps1 -ModsDir "C:\Dev\MineGold_Client\mods" -Server neoforge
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
6. Проверяет доступность манифеста через CDN (`https://amd.dedyn.io:13377`)

### Структура CDN

```
https://amd.dedyn.io:13377/
├── neoforge/
│   ├── mods/               ← .jar файлы NeoForge 1.21.1 (198 модов)
│   ├── mods-manifest.json  ← { "files": [{ filename, url, md5, size }] }
│   ├── shaderpacks/        ← .zip шейдеры
│   ├── shaderpacks-manifest.json
│   ├── configs/            ← серверные конфиги (синхронизируются поверх, без удаления)
│   └── configs-manifest.json
├── modded/                 ← старый сезон Forge 1.20.1 (legacy)
│   ├── mods/
│   └── mods-manifest.json
├── vanilla/
│   ├── mods/               ← .jar файлы Fabric 26.2
│   ├── mods-manifest.json
│   ├── shaderpacks/        ← .zip шейдеры
│   └── shaderpacks-manifest.json
└── launcher/               ← version.json и zip-архивы автообновления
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
│       ├── LaunchService.cs         ← установка NeoForge/Fabric/Forge, запуск процесса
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
https://amd.dedyn.io:13377/launcher/version.json
```

Формат:
```json
{
  "version": "1.1.0",
  "downloadUrl": "https://...",
  "changelog": "Описание изменений"
}
```

Лаунчер сравнивает с текущей версией (`UpdateCheckService.CurrentVersion = "1.1.3"`) и показывает зелёный баннер если на сервере версия новее.
