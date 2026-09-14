#!/usr/bin/env python3
"""
MineGold Mod Auto-Updater
Запускается автоматически через Docker (crond, каждый день в 03:00 UTC).
Вручную: docker exec minegold-updater python3 /app/mod-updater.py
"""

import hashlib
import json
import os
import time
import urllib.parse
import urllib.request
from pathlib import Path

# ─── НАСТРОЙКИ ───────────────────────────────────────────────────────────────

CDN_HOST = os.environ.get("CDN_HOST", "https://amd.dedyn.io:13377")
DATA_DIR  = Path("/data")          # docker volume, nginx раздаёт отсюда

# ── Vanilla (Fabric 1.21.4) ──────────────────────────────────────────────────
VANILLA_GAME_VERSION = "26.1.2"
VANILLA_LOADER       = "fabric"
VANILLA_MODS_DIR     = DATA_DIR / "vanilla" / "mods"
VANILLA_MANIFEST     = DATA_DIR / "vanilla" / "mods-manifest.json"
VANILLA_BASE_URL     = f"{CDN_HOST}/vanilla/mods"

# slug → требуемый префикс version_number (None = последняя)
# Iris 1.10.9 требует Sodium 0.8.x; sodium 0.8.12+mc26.1.2 — последняя совместимая
VANILLA_MODS: list[tuple[str, str | None]] = [
    ("fabric-api", None),
    ("sodium",     "0.8."),  # ищем последнюю 0.8.x по filename
    ("iris",       None),
    # ("slug", None),  — добавляй сюда
]

# ── Shader packs (через Iris/Modrinth) ──────────────────────────────────────
SHADERS_DIR          = DATA_DIR / "vanilla" / "shaderpacks"
SHADERS_MANIFEST     = DATA_DIR / "vanilla" / "shaderpacks-manifest.json"
SHADERS_BASE_URL     = f"{CDN_HOST}/vanilla/shaderpacks"

# slug-и с modrinth.com (шейдеры должны быть на Modrinth с loader=iris)
SHADER_PACKS: list[str] = [
    "complementary-reimagined",
    "complementary-unbound",
    "bsl-shaders",
    "photon-shader",
    "solas-shader",
    "bliss-shader",           # не bliss-shaders
    "rethinking-voxels",
    "makeup-ultra-fast-shaders",  # не makeup-ultra-fast
    "super-duper-vanilla",
    "insanity-shader",
]

# ── Modded (Forge 1.20.1) ── заглушка, пока в разработке ───────────────────
MODDED_GAME_VERSION = "1.20.1"
MODDED_LOADER       = "forge"
MODDED_MODS_DIR     = DATA_DIR / "modded" / "mods"
MODDED_MANIFEST     = DATA_DIR / "modded" / "mods-manifest.json"
MODDED_BASE_URL     = f"{CDN_HOST}/modded/mods"

MODDED_MODS: list[str] = [
    # сюда добавишь моды когда будешь делать modded-сервер
]

# ─────────────────────────────────────────────────────────────────────────────

MODRINTH_API = "https://api.modrinth.com/v2"
UA = {"User-Agent": "MineGold-Updater/1.0 (contact: timozavr2099@gmail.com)"}


def api_get(url: str):
    req = urllib.request.Request(url, headers=UA)
    with urllib.request.urlopen(req, timeout=30) as r:
        return json.loads(r.read())


def md5(path: Path) -> str:
    h = hashlib.md5()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()


def download(url: str, dest: Path):
    req = urllib.request.Request(url, headers=UA)
    with urllib.request.urlopen(req, timeout=120) as r, open(dest, "wb") as f:
        while chunk := r.read(65536):
            f.write(chunk)


def get_versions(slug: str, game_version: str, loader: str) -> list:
    """Возвращает все версии проекта для данной игры/лоадера. Fallback — только по лоадеру."""
    params = urllib.parse.urlencode({
        "game_versions": f'["{game_version}"]',
        "loaders":       f'["{loader}"]',
    })
    try:
        versions = api_get(f"{MODRINTH_API}/project/{slug}/version?{params}")
        if versions:
            return versions
    except Exception as e:
        print(f"    [!] API error: {e}")

    # Fallback для шейдеров и модов без строгой привязки к версии
    try:
        params2 = urllib.parse.urlencode({"loaders": f'["{loader}"]'})
        return api_get(f"{MODRINTH_API}/project/{slug}/version?{params2}") or []
    except Exception as e:
        print(f"    [!] API fallback error: {e}")
        return []


def latest_version(slug: str, game_version: str, loader: str,
                   version_prefix: str | None = None) -> dict | None:
    versions = get_versions(slug, game_version, loader)
    if not versions:
        return None

    if version_prefix:
        # Ищем по version_number ИЛИ по имени файла (Sodium использует разные форматы)
        filtered = [
            v for v in versions
            if v.get("version_number", "").startswith(version_prefix)
            or any(f["filename"].find("-" + version_prefix) != -1 or
                   f["filename"].startswith(version_prefix)
                   for f in v.get("files", []))
        ]
        if not filtered:
            print(f"    [!] нет версии с префиксом {version_prefix!r}, берём последнюю")
        else:
            versions = filtered

    return versions[0]


def sync_one(slug: str, game_version: str, loader: str,
             out_dir: Path, base_url: str,
             version_prefix: str | None = None) -> dict | None:
    print(f"  → {slug}" + (f" [={version_prefix}.x]" if version_prefix else ""))
    ver = latest_version(slug, game_version, loader, version_prefix)
    if not ver:
        print(f"    [!] нет версии для {game_version}/{loader}")
        return None

    files = [f for f in ver["files"] if f["filename"].endswith((".jar", ".zip"))]
    if not files:
        # берём любой файл если нет .jar/.zip
        files = ver["files"]
    if not files:
        return None

    primary   = next((f for f in files if f.get("primary")), files[0])
    filename  = primary["filename"]
    dest      = out_dir / filename
    exp_md5   = primary["hashes"].get("md5", "")

    if dest.exists() and exp_md5 and md5(dest) == exp_md5:
        print(f"    ✓ актуально  ({ver['version_number']})")
    else:
        print(f"    ↓ {filename}  [{ver['version_number']}]")
        download(primary["url"], dest)
        if exp_md5 and md5(dest) != exp_md5:
            dest.unlink()
            print(f"    [!] MD5 не совпал, пропускаю")
            return None

    return {
        "filename": filename,
        "url": f"{base_url}/{urllib.parse.quote(filename)}",
        "md5": md5(dest),
        "size": dest.stat().st_size,
        "version_id": ver["id"],
        "version_name": ver["version_number"],
    }


def sync_list(slugs: list[tuple[str, str | None]] | list[str],
              game_version: str, loader: str,
              out_dir: Path, base_url: str, manifest_path: Path):
    out_dir.mkdir(parents=True, exist_ok=True)
    entries = []
    for item in slugs:
        slug, prefix = (item if isinstance(item, tuple) else (item, None))
        entry = sync_one(slug, game_version, loader, out_dir, base_url, prefix)
        if entry:
            entries.append(entry)
        time.sleep(0.6)  # rate-limit к Modrinth

    # Удаляем файлы которых нет в манифесте
    known = {e["filename"] for e in entries}
    for f in out_dir.glob("*.jar"):
        if f.name not in known:
            f.unlink()
            print(f"  ✗ удалён устаревший {f.name}")

    manifest = {
        "updated_at": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
        "files": entries,
    }
    manifest_path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False))
    print(f"  ✓ manifest: {manifest_path}  ({len(entries)} файлов)")


LOCK_FILE = DATA_DIR / ".last_update"
MIN_INTERVAL_HOURS = 23  # не запускаться чаще одного раза в 23 часа


def should_run() -> bool:
    """Возвращает True если прошло достаточно времени с последнего запуска."""
    if not LOCK_FILE.exists():
        return True
    try:
        last = float(LOCK_FILE.read_text().strip())
        elapsed_h = (time.time() - last) / 3600
        if elapsed_h < MIN_INTERVAL_HOURS:
            print(f"Последнее обновление {elapsed_h:.1f}ч назад, пропускаю (порог: {MIN_INTERVAL_HOURS}ч).")
            return False
    except Exception:
        pass
    return True


def mark_done():
    LOCK_FILE.write_text(str(time.time()))


def main():
    if not should_run():
        return

    print("=" * 55)
    print(f"  MineGold Mod Updater  {time.strftime('%Y-%m-%d %H:%M:%S UTC', time.gmtime())}")
    print("=" * 55)

    print(f"\n[Vanilla / Fabric {VANILLA_GAME_VERSION}]")
    if VANILLA_MODS:
        sync_list(VANILLA_MODS, VANILLA_GAME_VERSION, VANILLA_LOADER,
                  VANILLA_MODS_DIR, VANILLA_BASE_URL, VANILLA_MANIFEST)
    else:
        print("  (нет модов)")

    if SHADER_PACKS:
        print(f"\n[Shader packs]")
        sync_list(SHADER_PACKS, VANILLA_GAME_VERSION, "iris",
                  SHADERS_DIR, SHADERS_BASE_URL, SHADERS_MANIFEST)

    print(f"\n[Modded / Forge {MODDED_GAME_VERSION}]")
    if MODDED_MODS:
        sync_list(MODDED_MODS, MODDED_GAME_VERSION, MODDED_LOADER,
                  MODDED_MODS_DIR, MODDED_BASE_URL, MODDED_MANIFEST)
    else:
        print("  (в разработке, пропускаю)")

    mark_done()
    print("\nГотово.\n")


if __name__ == "__main__":
    main()
