#!/bin/sh
# MineGold Launcher — установка на Arch Linux (и другие дистрибутивы).
# Использование: sh install.sh   (попросит sudo-пароль для /opt)
set -e
URL="https://amd.dedyn.io:13377/launcher/MineGoldLauncher-1.1.1-linux-x64.zip"
DST="/opt/minegold-launcher"

echo "==> Проверка зависимостей..."
need=""
have() { command -v "$1" >/dev/null 2>&1; }
pkg()  { pacman -Q "$1" >/dev/null 2>&1 || need="$need $1"; }

have curl || need="$need curl"
have unzip || need="$need unzip"
have java || need="$need jdk21-openjdk"
# Рантайм .NET self-contained (docs: dotnet/core, раздел Arch):
#   glibc gcc krb5 icu openssl libc++ zlib
for p in icu krb5 zlib openssl; do pkg "$p"; done
# Avalonia/X11 (docs.avaloniaui.net): X11-клиент, ICE/SM, шрифты
for p in libx11 libice libsm fontconfig ttf-dejavu; do pkg "$p"; done

if [ -n "$need" ]; then
  echo "Нет пакетов:$need"
  echo "Ставлю: sudo pacman -S --needed$need"
  sudo pacman -S --needed$need
fi
java -version 2>&1 | head -n 1

TMP="$(mktemp -d)"
echo "==> Скачиваю лаунчер..."
curl -L --fail -o "$TMP/mg.zip" "$URL"
echo "==> Устанавливаю в $DST..."
sudo mkdir -p "$DST"
sudo unzip -oq "$TMP/mg.zip" -d "$DST"
sudo chmod +x "$DST/MineGoldLauncher"
sudo ln -sf "$DST/MineGoldLauncher" /usr/local/bin/minegold-launcher
echo "==> Ярлык приложения..."
sudo tee /usr/share/applications/minegold-launcher.desktop >/dev/null <<EOF
[Desktop Entry]
Type=Application
Name=MineGold Launcher
Comment=Minecraft launcher for MineGold servers
Exec=$DST/MineGoldLauncher
Icon=$DST/logo.png
Categories=Game;
Terminal=false
EOF
rm -rf "$TMP"
echo "Готово. Запуск: minegold-launcher (или ярлык в меню)."
echo "Данные игры: ~/.config/MineGold"
