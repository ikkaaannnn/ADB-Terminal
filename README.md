# ADB-Terminal (Minecraft Chatbox Edition)

Aplikasi desktop Windows (WPF .NET 8) bergaya **chatbox & command Minecraft (Brigadier)** untuk menjalankan perintah **ADB, TWRP, dan ADB Sideload** secara interaktif, sudah **termasuk Android Platform Tools (`adb.exe` & DLL pendukung) bawaan** dengan ukuran build yang ringkas.

## Fitur Utama
- **Android Platform Tools Terintegrasi & Ringkas**: `ADB-Terminal.exe` hanya menyematkan komponen inti ADB (`adb.exe`, `AdbWinApi.dll`, `AdbWinUsbApi.dll`, `libwinpthread-1.dll`), dan menyimpannya di folder `platform-tools/` **di folder yang sama dengan `ADB-Terminal.exe`** (jika dijalankan dari paket ZIP sudah langsung tersedia, atau otomatis diekstrak ke sebelah `.exe` pada saat pertama dijalankan; fallback ke `%LOCALAPPDATA%\ADB-Terminal\platform-tools` bila folder `.exe` read-only). Cek lokasi aktif lewat `/dev path`.
- **Kontrol `Tab` Identik dengan Minecraft (Brigadier)**:
  - Mengetik `/` langsung memunculkan daftar saran & *ghost hint* sesuai item yang dipilih.
  - Menekan `Tab` melengkapi saran tanpa spasi akhir jika kandidat lebih dari satu — tekan `Tab` berulang kali untuk **cycle maju**, `Shift+Tab` untuk **cycle mundur**, atau tekan `Spasi` untuk lanjut ke argumen berikutnya.
  - Jika hanya ada 1 saran cocok, `Tab` melengkapinya beserta spasi agar saran argumen berikutnya langsung muncul.
- **Antarmuka Chatbox HUD ala Minecraft**: jendela semi-transparan, `PIN: ON/OFF`, tombol `STOP` saat proses aktif, dan indikator `DEVICES: N`.
- **25 Perintah Lengkap**: `/help` (`/adb`), `/execute`, `/say`, `/stop`, `/clear-chat`, `/exit`, `/dev`, `/app`, `/install`, `/list`, `/clear`, `/kill`, `/battery`, `/stats`, `/screen`, `/input`, `/file`, `/cd`, `/gamerule` (`/set`), `/reboot`, `/log`, `/sideload`, `/twrp`, `/apkeditor`, `/apktool`.
- **Dukungan `APKEditor.jar` & `Apktool` Bawaan**: `APKEditor.jar` dan `apktool.jar` sudah disertakan langsung di folder `tools/` **di folder yang sama dengan `ADB-Terminal.exe`** (langsung tersedia di paket ZIP atau diekstrak otomatis ke `tools\` di sebelah `.exe` pada saat dijalankan pertama kali; tetap mendukung JAR custom di folder kerja `/cd` atau env `APKEDITOR_JAR`/`APKTOOL_JAR`).
- **Folder Kerja APK Otomatis (`Input APK`, `Decompiled APK`, `Output APK`)**: otomatis dibuat di sebelah `ADB-Terminal.exe`:
  - **`Input APK/`** — tempat menaruh `.apk` / `.xapk` / `.apkm` sebelum decompile, merge, protect, atau refactor.
  - **`Decompiled APK/`** — tujuan otomatis hasil `/apkeditor d` dan `/apktool d` (bila tanpa `-o`), sekaligus sumber untuk `/apkeditor b` dan `/apktool b`.
  - **`Output APK/`** — tujuan otomatis APK hasil build/merge/protect/refactor (bila tanpa `-o`), dan otomatis disarankan pada `/install`.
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
| `Tab` | Lengkapi saran / *cycle* maju daftar saran (ala Minecraft) |
| `Shift+Tab` | *Cycle* mundur daftar saran |
| `Up` / `Down` | Pilih item di popup saran atau telusuri riwayat (*history*) |
| `Enter` | Eksekusi perintah atau kirim chat |
| `Ctrl+C` | Hentikan proses ADB yang sedang berjalan (mis. `/log`, `/screen rec`) |
| `Esc` | Bersihkan kolom ketik (atau tutup jendela jika kosong) |
