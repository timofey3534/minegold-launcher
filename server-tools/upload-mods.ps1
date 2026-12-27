#Requires -Version 5.1
<#
.SYNOPSIS
    Заливает папку с модами на сервер MineGold и обновляет mods-manifest.json.

.PARAMETER ModsDir
    Путь к папке с .jar файлами. По умолчанию — папка рядом со скриптом.

.PARAMETER Server
    neoforge | vanilla | modded  (default: neoforge)

.EXAMPLE
    .\upload-mods.ps1 -ModsDir "C:\Dev\MineGold_Client\mods" -Server neoforge
    .\upload-mods.ps1 -ModsDir "C:\Downloads\mods (184210 08.06.2026)"
    .\upload-mods.ps1 -ModsDir "C:\mods" -Server vanilla
#>
param(
    [string]$ModsDir   = "",
    [string]$Server    = "neoforge"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

# ── Настройки ────────────────────────────────────────────────────────────────

$SSH_HOST   = "root@138.124.5.20"
# Отпечаток хоста нового сервера неизвестен — при первом подключении plink покажет
# fingerprint, сверь и впиши сюда (формат "ssh-ed25519 255 SHA256:...").
# Пока пусто — проверка hostkey отключена.
$SSH_KEY    = ""
$CDN_HOST   = "https://amd.dedyn.io:13377"
$CONTAINER  = "minegold-updater"
$REMOTE_TMP = "/tmp/mg-upload"

# Пароль — читаем из переменной окружения или просим ввести
if ($env:MINEGOLD_SSH_PASS) {
    $SSH_PASS = $env:MINEGOLD_SSH_PASS
} else {
    $secure = Read-Host "SSH пароль для $SSH_HOST" -AsSecureString
    $SSH_PASS = [Runtime.InteropServices.Marshal]::PtrToStringAuto(
        [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure))
}

# ── Проверяем plink / pscp ───────────────────────────────────────────────────

foreach ($tool in @("plink", "pscp")) {
    if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) {
        Write-Error "$tool не найден. Установи PuTTY: https://www.putty.org"
    }
}

# ── Определяем папку с модами ────────────────────────────────────────────────

if (-not $ModsDir) {
    $ModsDir = Split-Path $PSScriptRoot -Parent | Join-Path -ChildPath "mods"
    if (-not (Test-Path $ModsDir)) {
        Write-Error "Папка с модами не найдена: $ModsDir`nПередай путь через -ModsDir"
    }
}

$jars = Get-ChildItem -Path $ModsDir -Filter "*.jar"
if ($jars.Count -eq 0) {
    Write-Error "В папке '$ModsDir' нет .jar файлов"
}

Write-Host "`nMineGold mod uploader" -ForegroundColor Cyan
Write-Host "Сервер : $Server"
Write-Host "Папка  : $ModsDir"
Write-Host "Файлов : $($jars.Count) .jar"
Write-Host ""

# ── Общие параметры plink/pscp ───────────────────────────────────────────────

$plinkArgs = @("-ssh")
if ($SSH_KEY) { $plinkArgs += @("-hostkey", $SSH_KEY) }
$plinkArgs += @("-pw", $SSH_PASS, "-batch", $SSH_HOST)
$pscpBase  = @()
if ($SSH_KEY) { $pscpBase += @("-hostkey", $SSH_KEY) }
$pscpBase  += @("-pw", $SSH_PASS, "-batch")

function Run-Remote([string]$cmd) {
    $out = & plink @plinkArgs $cmd 2>&1
    if ($LASTEXITCODE -ne 0) { Write-Error "Remote command failed:`n$out" }
    return $out
}

# ── 1. Создаём temp папку на сервере ─────────────────────────────────────────

Write-Host "[1/4] Создаю temp папку на сервере..." -ForegroundColor Yellow
Run-Remote "rm -rf $REMOTE_TMP && mkdir -p $REMOTE_TMP" | Out-Null
Write-Host "      OK"

# ── 2. Загружаем jar ─────────────────────────────────────────────────────────

Write-Host "[2/4] Загружаю $($jars.Count) .jar файлов..." -ForegroundColor Yellow

$jarPattern = Join-Path $ModsDir "*.jar"
& pscp @pscpBase $jarPattern "${SSH_HOST}:${REMOTE_TMP}/"
if ($LASTEXITCODE -ne 0) { Write-Error "pscp завершился с ошибкой" }

$uploaded = Run-Remote "ls $REMOTE_TMP/*.jar | wc -l"
Write-Host "      Загружено: $($uploaded.Trim()) файлов"

# ── 3. Копируем в docker volume ──────────────────────────────────────────────

Write-Host "[3/4] Копирую в контейнер $CONTAINER..." -ForegroundColor Yellow

$volPath = Run-Remote "docker inspect $CONTAINER --format '{{range .Mounts}}{{if eq .Destination \"/data\"}}{{.Source}}{{end}}{{end}}'"
$volPath = $volPath.Trim()
if (-not $volPath) { Write-Error "Не удалось найти путь docker volume в контейнере $CONTAINER" }

Run-Remote "cp $REMOTE_TMP/*.jar $volPath/$Server/mods/" | Out-Null

# Удаляем из volume jar-ы которых нет в новой загрузке (опционально — закомментируй если не нужно)
$newNames  = ($jars | ForEach-Object { $_.Name }) -join "|"
Run-Remote "cd $volPath/$Server/mods && for f in *.jar; do echo `$f; done" | ForEach-Object {
    $name = $_.Trim()
    if ($name -and $name -notmatch ($newNames -replace '\+','\+' -replace '\.','\.' )) {
        Write-Host "      Удаляю устаревший: $name" -ForegroundColor DarkGray
        Run-Remote "rm -f $volPath/$Server/mods/$name" | Out-Null
    }
}

Write-Host "      OK"

# ── 4. Генерируем manifest ───────────────────────────────────────────────────

Write-Host "[4/4] Генерирую mods-manifest.json..." -ForegroundColor Yellow

$genScript = @"
import hashlib, json, time, urllib.parse
from pathlib import Path

mods_dir = Path('/data/$Server/mods')
base_url = '$CDN_HOST/$Server/mods'
manifest_path = Path('/data/$Server/mods-manifest.json')

def md5(p):
    h = hashlib.md5()
    with open(p, 'rb') as f:
        for chunk in iter(lambda: f.read(65536), b''):
            h.update(chunk)
    return h.hexdigest()

entries = []
for jar in sorted(mods_dir.glob('*.jar')):
    entries.append({
        'filename': jar.name,
        'url': f'{base_url}/{urllib.parse.quote(jar.name)}',
        'md5': md5(jar),
        'size': jar.stat().st_size,
    })

manifest = {
    'updated_at': time.strftime('%Y-%m-%dT%H:%M:%SZ', time.gmtime()),
    'files': entries,
}
manifest_path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False))
print(f'manifest: {len(entries)} files -> {manifest_path}')
"@

$tmpScript = [System.IO.Path]::GetTempFileName() + ".py"
$genScript | Out-File -FilePath $tmpScript -Encoding utf8

& pscp @pscpBase $tmpScript "${SSH_HOST}:/tmp/_gen_manifest.py"
Run-Remote "docker cp /tmp/_gen_manifest.py ${CONTAINER}:/tmp/_gen_manifest.py" | Out-Null
$result = Run-Remote "docker exec $CONTAINER python3 /tmp/_gen_manifest.py"
Write-Host "      $($result.Trim())"

# Чистим
Run-Remote "rm -f /tmp/_gen_manifest.py && rm -rf $REMOTE_TMP" | Out-Null
Remove-Item $tmpScript -ErrorAction SilentlyContinue

# ── Проверка через CDN ────────────────────────────────────────────────────────

Write-Host "`nПроверяю CDN..." -ForegroundColor Yellow
try {
    $manifest = Invoke-RestMethod "$CDN_HOST/$Server/mods-manifest.json"
    Write-Host "CDN OK — $($manifest.files.Count) файлов в манифесте" -ForegroundColor Green
} catch {
    Write-Warning "Не удалось проверить CDN: $_"
}

Write-Host "`nГотово!" -ForegroundColor Green
