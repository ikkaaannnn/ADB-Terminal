# ADB-Terminal (Minecraft Chatbox Edition)

Aplikasi desktop Windows (WPF .NET 8) bergaya **chatbox & command Minecraft (Brigadier)** untuk menjalankan perintah **ADB, TWRP, dan ADB Sideload** secara interaktif, sudah **termasuk Android Platform Tools (`adb.exe` & `fastboot.exe`) bawaan** di dalam aplikasi.

## Fitur Utama
- **Android Platform Tools Terintegrasi**: tidak perlu install `adb` secara terpisah. `ADB-Terminal.exe` sudah membawa `platform-tools` di dalam paketnya (menggunakan folder `platform-tools/` di samping aplikasi jika ada, atau mengekstrak otomatis dari resource tertanam ke `%LOCALAPPDATA%\ADB-Terminal\platform-tools`, dengan fallback ke `PATH`). Cek lokasi aktif lewat `/dev path`.
- **Kontrol `Tab` Identik dengan Minecraft (Brigadier)**:
  - Mengetik `/` langsung memunculkan daftar saran & *ghost hint* sesuai item yang dipilih.
  - Menekan `Tab` melengkapi saran tanpa langsung melompat jika ada banyak kandidat — tekan `Tab` berulang kali untuk **cycle maju**, `Shift+Tab` untuk **cycle mundur**, atau ketik `Spasi` untuk lanjut ke argumen berikutnya.
  - Jika hanya ada 1 saran yang cocok, `Tab` otomatis melengkapinya beserta spasi agar saran argumen berikutnya langsung muncul.
- **Antarmuka Chatbox HUD ala Minecraft**: jendela semi-transparan, `PIN: ON/OFF`, tombol `STOP` saat proses aktif, dan indikator `DEVICES: N`.
- **22 Perintah Lengkap**: `/help` (`/adb`), `/execute`, `/say`, `/stop`, `/clear-chat`, `/exit`, `/dev`, `/app`, `/install`, `/list`, `/clear`, `/kill`, `/battery`, `/stats`, `/screen`, `/input`, `/file`, `/gamerule` (`/set`), `/reboot`, `/log`, `/sideload`, `/twrp`.
- **PowerShell Script Bonus**: versi skrip PowerShell tersedia di `scripts/adb-minecraft-commands.ps1`.

## Download Aplikasi (`.exe`) dari GitHub Actions
Setiap push ke branch `main` atau tag `v*` otomatis mem-build aplikasi di GitHub Actions (`windows-latest`):
1. Buka tab **Actions** pada repository GitHub ini.
2. Pilih run **Build Windows EXE** terbaru yang berstatus hijau.
3. Unduh salah satu artifact:
   - **`ADB-Terminal-EXE`** (`ADB-Terminal.exe`) atau **`ADB-Terminal-win-x64-standalone.zip`** — langsung jalan tanpa perlu install .NET 8 Runtime maupun ADB terpisah.
   - **`ADB-Terminal-win-x64-lite.zip`** — ukuran lebih kecil (membutuhkan .NET 8 Desktop Runtime, sudah termasuk `platform-tools`).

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
