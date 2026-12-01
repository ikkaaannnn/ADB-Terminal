# ADB-Terminal (Minecraft Chatbox Edition)

Aplikasi desktop Windows (WPF .NET 8) bergaya **chatbox & command Minecraft (Brigadier)** untuk menjalankan perintah **ADB, TWRP, dan ADB Sideload** secara interaktif dan real-time.

## Fitur Utama
- **Antarmuka Chatbox HUD ala Minecraft**: jendela semi-transparan, pin always-on-top (`PIN: ON/OFF`), tombol `STOP` untuk proses berjalan, dan status jumlah device aktif (`DEVICES: N`).
- **Live Brigadier Autocomplete & Ghost Hint**: ketik `/` untuk memunculkan daftar perintah, subcommand, nama tombol `/input key`, opsi `/gamerule`, hingga file `.apk`/`.zip` di folder aktif.
- **21 Perintah Lengkap**: `/help` (`/adb`), `/execute`, `/say`, `/stop`, `/clear-chat`, `/exit`, `/dev`, `/app`, `/install`, `/list`, `/clear`, `/kill`, `/battery`, `/stats`, `/screen`, `/input`, `/file`, `/gamerule` (`/set`), `/reboot`, `/log`, `/sideload`, `/twrp`.
- **Target Selector Multi-Device**: `/execute @a run ...`, `@usb`, `@wifi`, `@s`, dan `@d:<serial>`.
- **PowerShell Script Bonus**: versi skrip PowerShell tetap tersedia di `scripts/adb-minecraft-commands.ps1`.

## Download Aplikasi (`.exe`) dari GitHub Actions
Setiap push ke branch `main` atau tag `v*` otomatis mem-build aplikasi di GitHub Actions (`windows-latest`):
1. Buka tab **Actions** pada repository GitHub ini.
2. Pilih run **Build Windows EXE** terbaru yang berstatus hijau.
3. Unduh salah satu artifact:
   - **`ADB-Terminal-EXE`** atau **`ADB-Terminal-win-x64-standalone.zip`** — langsung jalan tanpa perlu install .NET 8 Runtime.
   - **`ADB-Terminal-win-x64-lite.zip`** — ukuran lebih kecil (membutuhkan .NET 8 Desktop Runtime).

> Untuk membuat **GitHub Release** otomatis, buat dan push tag versi:
> ```bash
> git tag v1.0.0
> git push origin v1.0.0
> ```

## Prasyarat
- Windows 10 / 11 (x64).
- `adb.exe` (Android SDK Platform Tools) sudah terpasang dan terdaftar di `PATH` Windows.

## Tombol Cepat di Aplikasi
| Tombol | Fungsi |
| :--- | :--- |
| `/` | Buka popup saran perintah otomatis |
| `Tab` | Autocomplete saran yang terpilih |
| `Up` / `Down` | Pilih saran atau telusuri riwayat perintah (*history*) |
| `Enter` | Eksekusi perintah atau kirim chat |
| `Ctrl+C` | Hentikan proses ADB yang sedang berjalan (mis. `/log`, `/screen rec`) |
| `Esc` | Bersihkan kolom ketik (atau tutup jendela jika kosong) |
