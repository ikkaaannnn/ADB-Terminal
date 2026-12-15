# ADB-Terminal (COUI Edition)

Aplikasi desktop Windows (WPF .NET 8) bergaya **COUI (ColorOS 17)** untuk menjalankan perintah **ADB, TWRP, dan ADB Sideload** secara interaktif dengan permukaan *dark acrylic*, kapsul input, dan indikator status perangkat, sudah **termasuk Android Platform Tools (`adb.exe` & DLL pendukung) bawaan** dengan ukuran build yang ringkas.

## Fitur Utama
- **Antarmuka Modern Bergaya COUI (ColorOS 17)**:
  - Kartu mengambang transparan *dark acrylic* dengan sudut membulat (*rounded corners*).
  - Baris input kapsul (`CornerRadius="20"`) dengan border fokus hijau khas ColorOS (`#05C168`).
  - Indikator status perangkat berkapsul hijau, tombol `STOP` untuk proses aktif, `PIN: ON/OFF`, serta dialog pengaturan UI.
  - Tipografi sans-serif modern (`Segoe UI, Inter`) dan *scrollbar thin pill* yang halus.
- **Android Platform Tools & JAR Tools Terpisah & Rapi di `Tools/`**:
  - `Tools/platform-tools/` — berisi komponen inti ADB (`adb.exe`, `AdbWinApi.dll`, `AdbWinUsbApi.dll`, `libwinpthread-1.dll`) **di sebelah `ADB-Terminal.exe`** (langsung tersedia di paket ZIP atau diekstrak otomatis saat pertama dijalankan; fallback ke `%LOCALAPPDATA%\ADB-Terminal\Tools\platform-tools` bila folder `.exe` read-only). Cek lokasi aktif lewat `/dev path`.
  - `Tools/APKEditor.jar`, `Tools/apktool.jar`, & `Tools/uber-apk-signer.jar` — disertakan di folder `Tools/` **di sebelah `ADB-Terminal.exe`** (tetap mendukung JAR custom di folder kerja `/cd` atau env `APKEDITOR_JAR`/`APKTOOL_JAR`/`APKSIGNER_JAR`).
- **Autocompletion `Tab` Cerdas (Brigadier Engine)**:
  - Mengetik `/` langsung memunculkan daftar saran & *ghost hint* sesuai item yang dipilih.
  - Menekan `Tab` melengkapi saran tanpa spasi akhir jika kandidat lebih dari satu — tekan `Tab` berulang kali untuk **cycle maju**, `Shift+Tab` untuk **cycle mundur**, atau tekan `Spasi` untuk lanjut ke argumen berikutnya.
  - Jika hanya ada 1 saran cocok, `Tab` melengkapinya beserta spasi agar saran argumen berikutnya langsung muncul.
- **26 Perintah Lengkap**: `/help` (`/adb`), `/execute`, `/say`, `/stop`, `/clear-chat`, `/exit`, `/dev`, `/app`, `/install`, `/list`, `/clear`, `/kill`, `/battery`, `/stats`, `/screen`, `/input`, `/file`, `/cd`, `/gamerule` (`/set`), `/reboot`, `/log`, `/sideload`, `/twrp`, `/apkeditor`, `/apktool`, `/apksigner` (`/sign`).
- **Struktur Folder Kerja Otomatis di Sebelah `ADB-Terminal.exe`**:
  - **`ADB/`**:
    - **`ADB/Sideload/`** — file `.zip` (ROM/Magisk/GApps) untuk `/sideload`.
    - **`ADB/Install/`** — file `.apk` untuk `/install` dan `/app install|downgrade|multi`.
    - **`ADB/Push/`** — file PC sumber untuk `/file push`.
    - **`ADB/Pull/`** — folder tujuan default `/file pull` saat `[dst]` tidak diisi.
    - **`ADB/Screenshot/`** — lokasi otomatis hasil `/screen ss`.
  - **`APK Modding/`**:
    - **`APK Modding/Input APK/`** — tempat menaruh `.apk` / `.xapk` / `.apkm` sebelum decompile, merge, protect, atau refactor.
    - **`APK Modding/Decompiled APK/`** — tujuan otomatis hasil `/apkeditor d` dan `/apktool d` (bila tanpa `-o`), sekaligus sumber untuk `/apkeditor b` dan `/apktool b`.
    - **`APK Modding/Output APK/`** — tujuan otomatis APK hasil build/merge/protect/refactor (bila tanpa `-o`), dan otomatis disarankan pada `/install`.
- **PowerShell Script Bonus**: versi skrip PowerShell tersedia di `scripts/adb-minecraft-commands.ps1`.

## Download Aplikasi (`.exe`) dari GitHub Actions
Setiap push ke branch `main` atau tag `v*` otomatis mem-build aplikasi di GitHub Actions (`windows-latest`):
1. Buka tab **Actions** pada repository GitHub ini.
2. Pilih run **Build Windows EXE** terbaru yang berstatus hijau.
3. Pilih artifact sesuai kebutuhan ukuran:
   - **`ADB-Terminal-Lite-EXE`** *(paling kecil, ~3–4 MB)* — file tunggal `ADB-Terminal.exe` sudah termasuk ADB bawaan (membutuhkan [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0), umumnya sudah ada di Windows yang pernah dipakai developer).
   - **`ADB-Terminal-Standalone-EXE`** *(terkompresi, *self-contained*)* — langsung jalan di Windows mana pun tanpa perlu install .NET 8 Runtime maupun ADB.
   - **`ADB-Terminal-Windows`** — berisi `ADB-Terminal-win-x64-lite.zip` dan `ADB-Terminal-win-x64-standalone.zip` beserta `README.md` & `scripts/adb-minecraft-commands.ps1`.

> Untuk membuat **GitHub Release** otomatis, buat dan push tag versi:
> ```bash
> git tag v1.0.0
> git push origin v1.0.0
> ```

## Tombol Cepat di Aplikasi
| Tombol | Fungsi |
| :--- | :--- |
| `/` | Buka popup saran perintah otomatis |
| `Tab` | Lengkapi saran / *cycle* maju daftar saran |
| `Shift+Tab` | *Cycle* mundur daftar saran |
| `Up` / `Down` | Pilih item di popup saran atau telusuri riwayat (*history*) |
| `Enter` | Eksekusi perintah |
| `Ctrl+C` | Hentikan proses ADB yang sedang berjalan (mis. `/log`, `/screen rec`) |
| `Esc` | Bersihkan kolom ketik (atau tutup jendela jika kosong) |
