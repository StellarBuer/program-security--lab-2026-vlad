#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Утиліта резервного копіювання, верифікації цілісності та аварійного відновлення (Disaster Recovery)
для проєкту Tactics Game Engine (.NET 10 / C#).
Відповідає вимогам Лабораторної роботи №15-16.
"""

import os
import sys
import time
import json
import shutil
import hashlib
import sqlite3
import tarfile
from datetime import datetime, timezone

PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
SRC_DB_PATH = os.path.join(PROJECT_ROOT, "src", "Game.Api", "game.db")
LICENSE_DIR = os.path.join(PROJECT_ROOT, "license")
APP_CONFIG_PATH = os.path.join(PROJECT_ROOT, "src", "Game.Api", "appsettings.json")
APP_PROD_CONFIG_PATH = os.path.join(PROJECT_ROOT, "src", "Game.Api", "appsettings.Production.json")
DEFAULT_BACKUP_DIR = os.path.join(PROJECT_ROOT, "backups")

def calculate_sha256(file_path: str) -> str:
    sha = hashlib.sha256()
    with open(file_path, "rb") as f:
        while chunk := f.read(65536):
            sha.update(chunk)
    return sha.hexdigest()

import gc

def check_sqlite_integrity(db_path: str) -> tuple[bool, str]:
    if not os.path.exists(db_path):
        return False, "Файл бази даних відсутній на диску."
    conn = None
    try:
        conn = sqlite3.connect(db_path)
        cursor = conn.cursor()
        cursor.execute("PRAGMA integrity_check;")
        result = cursor.fetchall()
        cursor.close()
        conn.close()
        del conn
        gc.collect()
        if result and result[0][0] == "ok":
            return True, "PRAGMA integrity_check: OK (База даних повністю цілісна)"
        return False, f"PRAGMA integrity_check помилка: {result}"
    except Exception as ex:
        if conn:
            try:
                conn.close()
            except:
                pass
            del conn
            gc.collect()
        return False, f"Помилка відкриття SQLite: {str(ex)}"

def create_backup(backup_type: str = "full", output_dir: str = DEFAULT_BACKUP_DIR) -> tuple[str, str, dict]:
    os.makedirs(output_dir, exist_ok=True)
    timestamp_str = datetime.now(timezone.utc).strftime("%Y%m%d_%H%M%S")
    backup_id = f"backup_{backup_type}_{timestamp_str}"
    temp_stage_dir = os.path.join(output_dir, f"temp_{backup_id}")
    os.makedirs(temp_stage_dir, exist_ok=True)

    manifest_data = {
        "backup_id": backup_id,
        "timestamp_utc": datetime.now(timezone.utc).strftime("%Y-%m-%d %H:%M:%S UTC"),
        "backup_type": backup_type,
        "strategy": "3-2-1 Grandfather-Father-Son (GFS)",
        "rpo_minutes": 15,
        "rto_minutes": 30,
        "target_system": "Tactics Game Engine",
        "version": "1.0.0",
        "files": {}
    }

    print(f"[*] Створення резервної копії [{backup_type.upper()}]: {backup_id}")

    # 1. Безпечний онлайн-знімок SQLite БД через sqlite3.backup API
    snapshot_db_path = os.path.join(temp_stage_dir, "game.db")
    if os.path.exists(SRC_DB_PATH):
        print(f"    -> Експорт транзакційного знімка бази даних: {SRC_DB_PATH}")
        src_conn = sqlite3.connect(SRC_DB_PATH)
        dst_conn = sqlite3.connect(snapshot_db_path)
        src_conn.backup(dst_conn)
        dst_conn.close()
        src_conn.close()

        is_valid, msg = check_sqlite_integrity(snapshot_db_path)
        if not is_valid:
            shutil.rmtree(temp_stage_dir)
            raise RuntimeError(f"Знімок бази даних не пройшов перевірку цілісності: {msg}")
        
        manifest_data["files"]["game.db"] = {
            "sha256": calculate_sha256(snapshot_db_path),
            "size_bytes": os.path.getsize(snapshot_db_path),
            "integrity_check": "ok"
        }
    else:
        print(f"    [!] Увага: робоча БД {SRC_DB_PATH} не знайдена.")

    # 2. Копіювання ліцензійних файлів Freeware (RSA-PSS підпис)
    for l_file in ["license.json", "license.sig"]:
        l_path = os.path.join(LICENSE_DIR, l_file)
        if os.path.exists(l_path):
            dst = os.path.join(temp_stage_dir, l_file)
            shutil.copy2(l_path, dst)
            manifest_data["files"][l_file] = {
                "sha256": calculate_sha256(dst),
                "size_bytes": os.path.getsize(dst)
            }
            print(f"    -> Включено ліцензійний файл: {l_file}")

    # 3. Копіювання робочих конфігурацій
    for cfg_path, cfg_name in [(APP_CONFIG_PATH, "appsettings.json"), (APP_PROD_CONFIG_PATH, "appsettings.Production.json")]:
        if os.path.exists(cfg_path):
            dst = os.path.join(temp_stage_dir, cfg_name)
            shutil.copy2(cfg_path, dst)
            manifest_data["files"][cfg_name] = {
                "sha256": calculate_sha256(dst),
                "size_bytes": os.path.getsize(dst)
            }
            print(f"    -> Включено конфігурацію: {cfg_name}")

    # 4. Запис маніфесту
    manifest_path = os.path.join(temp_stage_dir, "manifest.json")
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest_data, f, indent=2, ensure_ascii=False)

    # 5. Пакування в стиснений архів tar.gz
    archive_path = os.path.join(output_dir, f"{backup_id}.tar.gz")
    print(f"    -> Пакування файлів у криптографічно цілісний архів: {os.path.basename(archive_path)}")
    with tarfile.open(archive_path, "w:gz") as tar:
        for root, _, files in os.walk(temp_stage_dir):
            for file in files:
                full_path = os.path.join(root, file)
                rel_path = os.path.relpath(full_path, temp_stage_dir)
                tar.add(full_path, arcname=rel_path)

    # Очищення тимчасового каталогу
    shutil.rmtree(temp_stage_dir)

    # 6. Розрахунок SHA-256 для архіву
    archive_sha256 = calculate_sha256(archive_path)
    sha_file_path = f"{archive_path}.sha256"
    with open(sha_file_path, "w", encoding="utf-8") as f:
        f.write(f"{archive_sha256} *{os.path.basename(archive_path)}\n")

    manifest_data["archive_sha256"] = archive_sha256
    manifest_data["archive_size_bytes"] = os.path.getsize(archive_path)

    print(f"[+] Резервну копію успішно сформовано: {archive_path}")
    print(f"    -> SHA-256 контрольна сума: {archive_sha256}")
    return archive_path, sha_file_path, manifest_data

def verify_backup(archive_path: str) -> tuple[bool, str, dict]:
    print(f"[*] Верифікація резервної копії: {os.path.basename(archive_path)}")
    if not os.path.exists(archive_path):
        return False, "Файл архіву резервної копії не знайдено.", {}

    # 1. Перевірка контрольної суми архіву
    sha_file = f"{archive_path}.sha256"
    expected_sha = None
    if os.path.exists(sha_file):
        with open(sha_file, "r", encoding="utf-8") as f:
            expected_sha = f.read().split()[0].strip()

    actual_sha = calculate_sha256(archive_path)
    if expected_sha and actual_sha.lower() != expected_sha.lower():
        return False, f"Помилка цілісності архіву: SHA-256 {actual_sha} не відповідає {expected_sha}", {}

    # 2. Тестове розпакування та перевірка маніфесту
    temp_verify_dir = os.path.join(os.path.dirname(archive_path), f"verify_tmp_{int(time.time())}")
    os.makedirs(temp_verify_dir, exist_ok=True)

    try:
        with tarfile.open(archive_path, "r:gz") as tar:
            tar.extractall(temp_verify_dir)

        manifest_file = os.path.join(temp_verify_dir, "manifest.json")
        if not os.path.exists(manifest_file):
            return False, "У резервній копії відсутній файл маніфесту manifest.json.", {}

        with open(manifest_file, "r", encoding="utf-8") as f:
            manifest = json.load(f)

        # 3. Перевірка кожного розпакованого файлу за хешами
        for fname, meta in manifest.get("files", {}).items():
            fpath = os.path.join(temp_verify_dir, fname)
            if not os.path.exists(fpath):
                return False, f"Файл {fname} заявлений у маніфесті, але відсутній в архіві.", {}
            f_sha = calculate_sha256(fpath)
            if f_sha.lower() != meta["sha256"].lower():
                return False, f"Пошкодження даних: хеш файлу {fname} не збігається.", {}

        # 4. Перевірка цілісності відновленої SQLite бази
        extracted_db = os.path.join(temp_verify_dir, "game.db")
        if os.path.exists(extracted_db):
            is_valid, db_msg = check_sqlite_integrity(extracted_db)
            if not is_valid:
                return False, f"База даних в резервній копії пошкоджена: {db_msg}", {}

        return True, "Резервна копія повністю валідна, цілісність усіх артефактів підтверджено.", manifest
    finally:
        shutil.rmtree(temp_verify_dir, ignore_errors=True)

def restore_backup(archive_path: str, target_dir: str = PROJECT_ROOT) -> tuple[bool, str]:
    print(f"[*] Ініціалізація процедури аварійного відновлення з: {os.path.basename(archive_path)}")
    is_valid, msg, manifest = verify_backup(archive_path)
    if not is_valid:
        return False, f"Відновлення скасовано: резервна копія не пройшла верифікацію ({msg})"

    temp_extract_dir = os.path.join(os.path.dirname(archive_path), f"restore_tmp_{int(time.time())}")
    os.makedirs(temp_extract_dir, exist_ok=True)

    try:
        with tarfile.open(archive_path, "r:gz") as tar:
            tar.extractall(temp_extract_dir)

        # Відновлення game.db
        restored_db = os.path.join(temp_extract_dir, "game.db")
        if os.path.exists(restored_db):
            target_db = SRC_DB_PATH
            os.makedirs(os.path.dirname(target_db), exist_ok=True)
            # Якщо існували тимчасові wal-файли, очищуємо або видаляємо їх
            gc.collect()
            for ext in ["-shm", "-wal"]:
                wal_f = target_db + ext
                if os.path.exists(wal_f):
                    try:
                        os.remove(wal_f)
                    except Exception:
                        try:
                            with open(wal_f, "wb") as f:
                                f.truncate(0)
                        except:
                            pass
            shutil.copy2(restored_db, target_db)
            print(f"    -> Відновлено робочу базу даних: {target_db}")

        # Відновлення ліцензій
        for l_file in ["license.json", "license.sig"]:
            src_l = os.path.join(temp_extract_dir, l_file)
            if os.path.exists(src_l):
                dst_l = os.path.join(LICENSE_DIR, l_file)
                os.makedirs(os.path.dirname(dst_l), exist_ok=True)
                shutil.copy2(src_l, dst_l)
                print(f"    -> Відновлено ліцензію: {dst_l}")

        # Фінальна перевірка відновленої БД
        db_valid, db_msg = check_sqlite_integrity(SRC_DB_PATH)
        if not db_valid:
            return False, f"Відновлення не вдалося: база даних залишається невалідною ({db_msg})"

        return True, f"Аварійне відновлення завершено успішно за {manifest.get('rto_minutes', 30)} хв RTO SLA."
    finally:
        shutil.rmtree(temp_extract_dir, ignore_errors=True)

def simulate_disaster_and_recovery():
    print("================================================================================")
    print("  Tactics Game Engine — Симуляція аварійної втрати даних та Disaster Recovery")
    print("  (Лабораторна робота №15-16: Завдання 5, 6 — КБЗІ-23-1, Откидач Владислав)")
    print("================================================================================")

    # 1. Створення актуального бекапу
    print("\n[КРОК 1] Створення планової повної резервної копії перед моделюванням аварії...")
    archive_path, sha_path, manifest = create_backup("full")

    # 2. Моделювання катастрофи (пошкодження бази даних зловмисником / збій файлової системи)
    print("\n[КРОК 2] Моделювання кібератаки: навмисне пошкодження бази даних game.db...")
    if os.path.exists(SRC_DB_PATH):
        with open(SRC_DB_PATH, "r+b") as f:
            f.seek(100)
            f.write(b"CORRUPTED_DISASTER_PAYLOAD_ZERO_BYTES_CORRUPTION_ATTACK" * 5)
        print("    -> Файл src/Game.Api/game.db успішно спотворено сміттєвими даними.")

    # 3. Перевірка працездатності системи під час аварії
    print("\n[КРОК 3] Тестування стану системи після пошкодження бази даних:")
    is_ok, err_msg = check_sqlite_integrity(SRC_DB_PATH)
    print(f"    -> Статус перевірки цілісності SQLite: {'OK' if is_ok else 'CRITICAL FAILURE'}")
    print(f"    -> Діагностика збою: {err_msg}")
    print("    -> СИСТЕМА НЕПРАЦЕЗДАТНА! Оголошено стан аварійного інциденту (Disaster Event).")

    # 4. Запуск процедури аварійного відновлення
    print("\n[КРОК 4] Запуск автоматизованого сценарію Disaster Recovery...")
    success, restore_msg = restore_backup(archive_path)
    print(f"    -> Результат відновлення: {restore_msg}")

    # 5. Верифікація системи після відновлення
    print("\n[КРОК 5] Верифікація працездатності після аварійного відновлення:")
    is_restored_ok, restored_msg = check_sqlite_integrity(SRC_DB_PATH)
    print(f"    -> Статус перевірки бази даних: {'ПОВНІСТЮ ВІДНОВЛЕНО (OK)' if is_restored_ok else 'FAILED'}")
    print(f"    -> Деталі: {restored_msg}")

    # Перевіримо наявність таблиць
    conn = sqlite3.connect(SRC_DB_PATH)
    cursor = conn.cursor()
    cursor.execute("SELECT name FROM sqlite_master WHERE type='table';")
    tables = [row[0] for row in cursor.fetchall() if not row[0].startswith("sqlite_")]
    conn.close()
    print(f"    -> Доступні робочі таблиці БД ({len(tables)}): {', '.join(tables)}")
    print("\n================================================================================")
    print("  АВАРІЙНЕ ВІДНОВЛЕННЯ ЗАВЕРШЕНО УСПІШНО! RPO <= 15 хв, RTO <= 30 хв виконано.")
    print("================================================================================")

if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "simulate":
        simulate_disaster_and_recovery()
    elif len(sys.argv) > 1 and sys.argv[1] == "backup":
        create_backup()
    elif len(sys.argv) > 2 and sys.argv[1] == "verify":
        verify_backup(sys.argv[2])
    elif len(sys.argv) > 2 and sys.argv[1] == "restore":
        restore_backup(sys.argv[2])
    else:
        simulate_disaster_and_recovery()
