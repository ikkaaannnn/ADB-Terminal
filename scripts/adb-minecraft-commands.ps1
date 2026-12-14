# ============================================================================
# MINECRAFT-STYLE ADB, TWRP & SIDELOAD COMMANDS UNTUK POWERSHELL
# Ketik "/help" atau "/adb" untuk daftar perintah, tekan Tab untuk saran.
# ============================================================================

# --- 0. Engine Internal & Konfigurasi Autocomplete ---
$script:McAdbTarget = $null

# Aktifkan menu dropdown saat tekan Tab (mirip kotak saran command Minecraft)
if (Get-Module -ListAvailable -Name PSReadLine) {
    try {
        Set-PSReadLineKeyHandler -Key Tab -Function MenuComplete
        Set-PSReadLineOption -ShowToolTips
    } catch {}
}

function script:Invoke-McAdb {
    param([string[]]$AdbArgs)
    if ($script:McAdbTarget) {
        & adb -s $script:McAdbTarget @AdbArgs
    } else {
        & adb @AdbArgs
    }
}

function script:Write-McLog {
    param([string]$Message, [string]$Color = 'Gray')
    $tag = if ($script:McAdbTarget) { "[ADB:$($script:McAdbTarget)]" } else { "[ADB]" }
    Write-Host "$tag $Message" -ForegroundColor $Color
}

function script:Write-McError {
    param([string]$Message, [string]$Preview)
    Write-Host $Message -ForegroundColor Red
    if ($Preview) {
        Write-Host $Preview -ForegroundColor DarkGray -NoNewline
        Write-Host "<--[HERE]" -ForegroundColor Red
    }
}

# Daftar metadata lengkap untuk /help
$script:McHelpAliasMap = @{
    '/adb'  = '/help'
    '/set'  = '/gamerule'
    '/sign' = '/apksigner'
}

$script:McHelpData = [ordered]@{
    '/help' = @{
        Category = 'Meta & Eksekusi'
        Usage    = '/help [all|halaman|command|kata_kunci]'
        Desc     = 'Menampilkan daftar lengkap perintah, detail subcommand, atau pencarian.'
        Aliases  = @('/adb')
        Subs     = [ordered]@{
            'all'          = 'Tampilkan semua perintah dikelompokkan per kategori (default)'
            '<1-4>'        = 'Tampilkan daftar perintah per halaman ala Minecraft'
            '<command>'    = 'Tampilkan detail sintaks, semua subcommand, dan contoh pemakaian'
            '<kata_kunci>' = 'Cari perintah atau subcommand berdasarkan kata kunci'
        }
        Examples = @('/help', '/help /app', '/help set', '/help 2', '/help wifi')
    }
    '/chat' = @{
        Category = 'Meta & Eksekusi'
        Usage    = '/chat [tui|gui]'
        Desc     = 'Buka custom chatbox interaktif ala Minecraft (terminal TUI atau overlay GUI).'
        Aliases  = @()
        Subs     = [ordered]@{
            'tui' = 'Mode chatbox langsung di terminal PowerShell (default)'
            'gui' = 'Mode overlay jendela semi-transparan ala HUD Minecraft (WPF)'
        }
        Examples = @('/chat', '/chat tui', '/chat gui')
    }
    '/say' = @{
        Category = 'Meta & Eksekusi'
        Usage    = '/say <pesan...>'
        Desc     = 'Kirim pesan broadcast [Server] ala chat Minecraft.'
        Aliases  = @()
        Subs     = [ordered]@{
            '<pesan...>' = 'Teks pesan yang akan ditampilkan sebagai [Server]'
        }
        Examples = @('/say Halo semua!', '/say Memulai backup TWRP...')
    }
    '/execute' = @{
        Category = 'Meta & Eksekusi'
        Usage    = '/execute <@a|@s|@usb|@wifi|@d:serial> run <cmd> [args...]'
        Desc     = 'Menjalankan perintah pada satu atau banyak target perangkat.'
        Aliases  = @()
        Subs     = [ordered]@{
            '@a'          = 'Semua perangkat yang sedang tersambung (device/recovery/sideload)'
            '@s'          = 'Perangkat default aktif (tanpa -s)'
            '@usb'        = 'Semua perangkat yang tersambung melalui kabel USB'
            '@wifi'       = 'Semua perangkat yang tersambung melalui ADB Wi-Fi (host:port)'
            '@d:<serial>' = 'Perangkat spesifik berdasarkan serial/alamat'
        }
        Examples = @(
            '/execute @a run /screen ss'
            '/execute @usb run /install app.apk'
            '/execute @d:emulator-5554 run /reboot recovery'
        )
    }
    '/dev' = @{
        Category = 'Koneksi & Perangkat'
        Usage    = '/dev [list|wifi|pair|connect|disconnect|reload] [arg]'
        Desc     = 'Kelola koneksi perangkat ADB (USB/Wi-Fi) dan server ADB.'
        Aliases  = @()
        Subs     = [ordered]@{
            'list'              = 'Tampilkan daftar perangkat tersambung lengkap (adb devices -l)'
            'wifi <ip>'         = 'Aktifkan tcpip 5555 lalu connect ke <ip>:5555'
            'pair <host:port>'  = 'Pairing Wireless Debugging Android 11+'
            'connect <host:port>'    = 'Hubungkan ADB ke perangkat melalui jaringan'
            'disconnect [host:port]' = 'Putuskan koneksi ADB Wi-Fi tertentu atau semua'
            'reload'            = 'Restart server ADB (kill-server & start-server)'
        }
        Examples = @('/dev list', '/dev wifi 192.168.1.10', '/dev pair 192.168.1.10:37123', '/dev reload')
    }
    '/app' = @{
        Category = 'Manajemen Aplikasi'
        Usage    = '/app <install|downgrade|multi|uninstall|list|clear|debloat|enable|path|grant|revoke|open|kill> ...'
        Desc     = 'Manajemen aplikasi Android lengkap (PM & AM).'
        Aliases  = @()
        Subs     = [ordered]@{
            'install <apk>'               = 'Install atau update APK (adb install -r)'
            'downgrade <apk>'             = 'Install versi APK lebih lama (adb install -r -d)'
            'multi <apk1> <apk2>...'      = 'Install banyak APK / split APK (install-multiple)'
            'uninstall <pkg> [keep]'      = 'Hapus aplikasi (tambah "keep" untuk simpan data -k)'
            'list [all|3rd|system] [flt]' = 'Daftar paket (semua, pihak ke-3, sistem) + filter opsional'
            'clear <pkg>'                 = 'Hapus data & cache aplikasi (pm clear)'
            'debloat <pkg>'               = 'Nonaktifkan app sistem untuk user 0 (disable-user)'
            'enable <pkg>'                = 'Aktifkan kembali aplikasi yang dinonaktifkan'
            'path <pkg>'                  = 'Lihat lokasi file APK terpasang di perangkat'
            'grant <pkg> <perm>'          = 'Berikan runtime permission ke aplikasi'
            'revoke <pkg> <perm>'         = 'Cabut runtime permission dari aplikasi'
            'open <pkg/activity>'         = 'Buka activity tertentu (am start -n)'
            'kill <pkg|@a>'               = 'Force-stop aplikasi atau @a untuk kill-all background'
        }
        Examples = @(
            '/app install app-release.apk'
            '/app list 3rd whatsapp'
            '/app grant com.example.app android.permission.CAMERA'
            '/app kill @a'
        )
    }
    '/install' = @{
        Category = 'Manajemen Aplikasi'
        Usage    = '/install <file.apk>'
        Desc     = 'Shortcut cepat untuk /app install <file.apk>.'
        Aliases  = @()
        Subs     = [ordered]@{
            '<file.apk>' = 'Path atau nama file APK (mendukung Tab autocomplete file .apk)'
        }
        Examples = @('/install app.apk', '/execute @usb run /install app.apk')
    }
    '/list' = @{
        Category = 'Manajemen Aplikasi'
        Usage    = '/list [all|3rd|system] [filter]'
        Desc     = 'Shortcut cepat untuk melihat daftar paket aplikasi.'
        Aliases  = @()
        Subs     = [ordered]@{
            'all'    = 'Semua paket terpasang (default)'
            '3rd'    = 'Hanya aplikasi pihak ketiga (-3)'
            'system' = 'Hanya aplikasi sistem (-s)'
        }
        Examples = @('/list', '/list 3rd', '/list system google')
    }
    '/clear' = @{
        Category = 'Manajemen Aplikasi'
        Usage    = '/clear <pkg>'
        Desc     = 'Shortcut cepat untuk menghapus data & cache aplikasi (/app clear).'
        Aliases  = @()
        Subs     = [ordered]@{
            '<pkg>' = 'Nama package aplikasi (mis. com.android.chrome)'
        }
        Examples = @('/clear com.whatsapp')
    }
    '/kill' = @{
        Category = 'Manajemen Aplikasi'
        Usage    = '/kill <pkg|@a>'
        Desc     = 'Paksa berhenti satu aplikasi atau semua proses latar belakang (@a).'
        Aliases  = @()
        Subs     = [ordered]@{
            '<pkg>' = 'Force-stop package aplikasi tertentu'
            '@a'    = 'Hentikan semua proses latar belakang (am kill-all)'
        }
        Examples = @('/kill com.instagram.android', '/kill @a')
    }
    '/battery' = @{
        Category = 'Baterai & Monitoring'
        Usage    = '/battery [info|set <0-100>|reset]'
        Desc     = 'Cek status baterai atau simulasi level baterai.'
        Aliases  = @()
        Subs     = [ordered]@{
            'info'        = 'Tampilkan detail status baterai (default)'
            'set <0-100>' = 'Simulasikan persentase baterai (dumpsys battery set level)'
            'reset'       = 'Kembalikan status baterai ke pembacaan sensor asli'
        }
        Examples = @('/battery', '/battery set 15', '/battery reset')
    }
    '/stats' = @{
        Category = 'Baterai & Monitoring'
        Usage    = '/stats <ram|fps|cpu|prop> [arg]'
        Desc     = 'Monitoring penggunaan RAM, performa FPS, beban CPU, dan properti sistem.'
        Aliases  = @()
        Subs     = [ordered]@{
            'ram <pkg>'  = 'Detail penggunaan memori aplikasi (dumpsys meminfo)'
            'fps <pkg>'  = 'Statistik render frame/grafis aplikasi (dumpsys gfxinfo)'
            'cpu'        = 'Snapshot proses & penggunaan CPU (top -n 1)'
            'prop [key]' = 'Baca semua properti sistem atau key getprop spesifik'
        }
        Examples = @('/stats cpu', '/stats ram com.android.systemui', '/stats prop ro.product.model')
    }
    '/screen' = @{
        Category = 'Layar & Input'
        Usage    = '/screen <res|dpi|ss|rec> [val]'
        Desc     = 'Atur resolusi/DPI, ambil screenshot ke ADB\Screenshot, atau rekam layar.'
        Aliases  = @()
        Subs     = [ordered]@{
            'res [WxH|reset]'   = 'Cek atau ubah resolusi layar (wm size)'
            'dpi [nilai|reset]' = 'Cek atau ubah kerapatan DPI layar (wm density)'
            'ss'                = 'Ambil screenshot PNG langsung ke folder ADB\Screenshot'
            'rec [nama.mp4]'    = 'Rekam layar ke /sdcard/<nama.mp4> (Ctrl+C untuk stop)'
        }
        Examples = @('/screen ss', '/screen res 1080x2400', '/screen dpi 420', '/screen rec demo.mp4')
    }
    '/input' = @{
        Category = 'Layar & Input'
        Usage    = '/input <tap|swipe|text|key|home|back|power> [args...]'
        Desc     = 'Simulasi sentuhan layar, geser, ketikan teks, dan tombol fisik.'
        Aliases  = @()
        Subs     = [ordered]@{
            'tap <x> <y>'                = 'Ketuk koordinat layar (x, y)'
            'swipe <x1> <y1> <x2> <y2> [ms]' = 'Geser dari (x1,y1) ke (x2,y2) dengan durasi opsional'
            'text <teks...>'             = 'Ketik teks ke kolom input aktif (spasi otomatis di-encode)'
            'key <kode|nama>'            = 'Kirim keyevent: home, back, power, volup, voldown, enter, menu, atau angka'
            'home'                       = 'Shortcut tekan tombol Home (keyevent 3)'
            'back'                       = 'Shortcut tekan tombol Back (keyevent 4)'
            'power'                      = 'Shortcut tekan tombol Power (keyevent 26)'
        }
        Examples = @('/input tap 540 1200', '/input swipe 500 1500 500 400 250', '/input key home', '/input text halo dunia')
    }
    '/file' = @{
        Category = 'File & Storage'
        Usage    = '/file <push|pull|ls|rm> [args...]'
        Desc     = 'Transfer file PC <-> perangkat dan kelola isi penyimpanan.'
        Aliases  = @()
        Subs     = [ordered]@{
            'push <src> <dst>' = 'Kirim file/folder dari PC ke perangkat (otomatis cari di ADB\Push)'
            'pull <src> [dst]' = 'Ambil file/folder dari perangkat ke PC (default folder ADB\Pull)'
            'ls [path]'        = 'Lihat isi direktori perangkat (default /sdcard/)'
            'rm <path>'        = 'Hapus file atau folder secara rekursif di perangkat (rm -rf)'
        }
        Examples = @('/file ls /sdcard/Download', '/file push rom.zip /sdcard/', '/file pull /sdcard/adb_rec.mp4')
    }
    '/cd' = @{
        Category = 'File & Storage'
        Usage    = '/cd [folder]'
        Desc     = 'Lihat atau pindah folder kerja lokal PC (mempermudah /sideload & /install).'
        Aliases  = @()
        Subs     = [ordered]@{
            '[folder]' = 'Path folder tujuan (mendukung relative path, D:\..., atau ~)'
        }
        Examples = @('/cd', '/cd D:\ROMs', '/cd ~/Downloads')
    }
    '/gamerule' = @{
        Category = 'Pengaturan Sistem'
        Usage    = '/gamerule <anim|brightness|airplane|wifi|data> <val>'
        Desc     = 'Ubah pengaturan sistem perangkat secara cepat.'
        Aliases  = @('/set')
        Subs     = [ordered]@{
            'anim <scale>'                 = 'Atur skala animasi window, transisi, & animator (0 / 0.5 / 1 / 1.5 / 2)'
            'brightness <0-255>'           = 'Atur tingkat kecerahan layar'
            'airplane <on|off|true|false|1|0>' = 'Ubah status mode pesawat (settings airplane_mode_on)'
            'wifi <enable|disable|on|off>' = 'Nyalakan atau matikan Wi-Fi perangkat'
            'data <enable|disable|on|off>' = 'Nyalakan atau matikan Data Seluler perangkat'
        }
        Examples = @('/gamerule anim 0.5', '/set wifi disable', '/gamerule brightness 180', '/set airplane off')
    }
    '/reboot' = @{
        Category = 'Booting & Log'
        Usage    = '/reboot [system|recovery|bootloader|edl]'
        Desc     = 'Reboot perangkat ke sistem normal atau mode servis.'
        Aliases  = @()
        Subs     = [ordered]@{
            'system'     = 'Reboot normal ke OS Android (default)'
            'recovery'   = 'Reboot masuk ke Recovery / TWRP'
            'bootloader' = 'Reboot masuk ke mode Fastboot / Bootloader'
            'edl'        = 'Reboot masuk ke mode Emergency Download (EDL)'
        }
        Examples = @('/reboot', '/reboot recovery', '/reboot bootloader')
    }
    '/log' = @{
        Category = 'Booting & Log'
        Usage    = '/log [show [filter]|error|clear]'
        Desc     = 'Lihat log sistem real-time (logcat) atau bersihkan buffer log.'
        Aliases  = @()
        Subs     = [ordered]@{
            'show [filter]' = 'Tampilkan logcat (default), bisa disertai filter tag'
            'error'         = 'Tampilkan hanya log level Error (*:E)'
            'clear'         = 'Bersihkan buffer logcat saat ini (logcat -c)'
        }
        Examples = @('/log', '/log error', '/log clear', '/log show ActivityManager:I')
    }
    '/sideload' = @{
        Category = 'TWRP & Sideload'
        Usage    = '/sideload <file.zip|folder>'
        Desc     = 'Flash paket ZIP (ROM/Magisk/GApps) lewat ADB Sideload (otomatis cari di ADB\Sideload).'
        Aliases  = @()
        Subs     = [ordered]@{
            '<file.zip>' = 'Path/nama file ZIP (otomatis cari di ADB\Sideload + Tab autocomplete)'
            '<folder>'   = 'Isi path folder: otomatis flash jika ada 1 ZIP, atau tampilkan daftar ZIP'
        }
        Examples = @('/sideload rom.zip', '/sideload D:\ROMs', '/sideload "ADB\Sideload\Magisk.zip"')
    }
    '/twrp' = @{
        Category = 'TWRP & Sideload'
        Usage    = '/twrp <sideload|install|wipe|backup|restore|decrypt|raw> [args...]'
        Desc     = 'Kontrol TWRP recovery melalui CLI saat perangkat berada di TWRP.'
        Aliases  = @()
        Subs     = [ordered]@{
            'sideload'                   = 'Aktifkan mode ADB Sideload di TWRP'
            'install <zipPath>'          = 'Flash file ZIP yang ada di penyimpanan perangkat'
            'wipe [both|cache|dalvik]'   = 'Wipe cache & dalvik (both = default), atau salah satu/partisi lain'
            'backup [nama]'              = 'Backup partisi SDB (default nama: backup_adb)'
            'restore <nama>'             = 'Restore folder backup TWRP berdasarkan nama'
            'decrypt <pin>'              = 'Dekripsi partisi /data dengan PIN atau password'
            'raw <args...>'              = 'Kirim argumen mentah langsung ke perintah twrp'
        }
        Examples = @('/twrp sideload', '/twrp wipe both', '/twrp install /sdcard/rom.zip', '/twrp backup pre_flash')
    }
    '/apkeditor' = @{
        Category = 'APK & Modding'
        Usage    = '/apkeditor <d|b|m|p|x|info|raw|path> <input> [-o <out>] [args...]'
        Desc     = 'Decompile, build, merge split APK/XAPK/APKM, protect, & refactor (APK Modding).'
        Aliases  = @()
        Subs     = [ordered]@{
            'd <apk> [-o <dir>]'          = 'Decompile APK (baca Input APK, default output ke Decompiled APK)'
            'b <dir> [-o <apk>]'          = 'Build folder project (baca Decompiled APK, default output ke Output APK)'
            'm <dir|xapk|apkm> [-o <apk>]'= 'Merge split APK / XAPK / APKM / APKS ke Output APK'
            'p <apk> [-o <apk>]'          = 'Protect / obfuscate file APK ke Output APK'
            'x <apk> [-o <apk>]'          = 'Refactor resource & nama APK ke Output APK'
            'info <apk>'                  = 'Tampilkan informasi detail APK'
            'raw <args...>'               = 'Kirim argumen mentah langsung ke APKEditor.jar'
            'path'                        = 'Cek lokasi APKEditor.jar, java.exe, & folder APK Modding'
        }
        Examples = @('/apkeditor d app.apk', '/apkeditor b app', '/apkeditor m "APK Modding\Input APK\app.xapk"', '/apkeditor path')
    }
    '/apktool' = @{
        Category = 'APK & Modding'
        Usage    = '/apktool <d|b|if|empty-framework-dir|version|raw|path> [args...]'
        Desc     = 'Decode & rebuild APK lewat Apktool (APK Modding).'
        Aliases  = @()
        Subs     = [ordered]@{
            'd <apk> [-o <dir>] [-f]' = 'Decode APK (baca Input APK, default output ke Decompiled APK)'
            'b <dir> [-o <apk>]'      = 'Build folder project (baca Decompiled APK, default output ke Output APK)'
            'if <framework.apk>'      = 'Install framework-res.apk ke cache Apktool'
            'empty-framework-dir'     = 'Hapus cache framework Apktool'
            'version'                 = 'Tampilkan versi Apktool'
            'raw <args...>'           = 'Kirim argumen mentah langsung ke Apktool'
            'path'                    = 'Cek lokasi apktool.jar / apktool, java.exe, & folder APK Modding'
        }
        Examples = @('/apktool d app.apk -f', '/apktool b app', '/apktool if framework-res.apk', '/apktool path')
    }
    '/apksigner' = @{
        Category = 'APK & Modding'
        Usage    = '/apksigner <sign|verify|raw|path> <apk|folder> [opsi...]'
        Desc     = 'Sign & zipalign APK (debug default atau custom --ks) serta verifikasi signature.'
        Aliases  = @('/sign')
        Subs     = [ordered]@{
            'sign <apk|folder>'   = 'Sign & zipalign APK (baca Output/Input APK, default output ke Output APK)'
            'verify <apk|folder>' = 'Verifikasi signature & zipalign APK (--onlyVerify)'
            'raw <args...>'       = 'Kirim argumen mentah langsung ke uber-apk-signer.jar'
            'path'                = 'Cek lokasi uber-apk-signer.jar, java.exe, & folder Input/Output APK'
        }
        Examples = @('/apksigner sign app.apk', '/sign sign app.apk --ks release.jks --ksAlias mykey', '/apksigner verify app-aligned-debugSigned.apk', '/apksigner path')
    }
}

# --- 1. /help & /execute ---
function /help {
    param(
        [Parameter(Position = 0)] [string]$Topic = 'all'
    )

    $trimmed = if ($Topic) { $Topic.Trim() } else { 'all' }

    # Mode 1: /help atau /help all -> daftar lengkap per kategori
    if (-not $trimmed -or $trimmed -eq 'all') {
        Write-Host "=== BANTUAN LENGKAP MINECRAFT-STYLE ADB, TWRP & SIDELOAD ===" -ForegroundColor Green
        $categories = @($script:McHelpData.Values | ForEach-Object { $_.Category } | Select-Object -Unique)
        foreach ($cat in $categories) {
            Write-Host ""
            Write-Host "[ $cat ]" -ForegroundColor Cyan
            foreach ($entry in $script:McHelpData.GetEnumerator()) {
                $item = $entry.Value
                if ($item.Category -ne $cat) { continue }
                $aliasTag = if ($item.Aliases.Count -gt 0) { " (alias: $($item.Aliases -join ', '))" } else { '' }
                Write-Host "  $($item.Usage)" -ForegroundColor Yellow -NoNewline
                Write-Host "$aliasTag - $($item.Desc)" -ForegroundColor Gray
                if ($item.Subs.Count -gt 0) {
                    $subSummary = @($item.Subs.Keys) -join ', '
                    Write-Host "    Sub: $subSummary" -ForegroundColor DarkCyan
                }
            }
        }
        Write-Host ""
        Write-Host "[ Target Selector (/execute) ]" -ForegroundColor Cyan
        Write-Host "  @a " -ForegroundColor Yellow -NoNewline; Write-Host "Semua device  " -ForegroundColor Gray -NoNewline
        Write-Host "@s " -ForegroundColor Yellow -NoNewline; Write-Host "Default  " -ForegroundColor Gray -NoNewline
        Write-Host "@usb " -ForegroundColor Yellow -NoNewline; Write-Host "Via USB  " -ForegroundColor Gray -NoNewline
        Write-Host "@wifi " -ForegroundColor Yellow -NoNewline; Write-Host "Via Wi-Fi  " -ForegroundColor Gray -NoNewline
        Write-Host "@d:<serial> " -ForegroundColor Yellow -NoNewline; Write-Host "Serial spesifik" -ForegroundColor Gray
        Write-Host ""
        $totalPages = [math]::Ceiling($script:McHelpData.Count / 6)
        Write-Host "Tips: " -ForegroundColor Green -NoNewline
        Write-Host "/help <command>" -ForegroundColor Yellow -NoNewline
        Write-Host " (detail & contoh) | " -ForegroundColor Gray -NoNewline
        Write-Host "/help <1-$totalPages>" -ForegroundColor Yellow -NoNewline
        Write-Host " (halaman) | " -ForegroundColor Gray -NoNewline
        Write-Host "/help <kata>" -ForegroundColor Yellow -NoNewline
        Write-Host " (cari) | " -ForegroundColor Gray -NoNewline
        Write-Host "Tab" -ForegroundColor Cyan -NoNewline
        Write-Host " (autocomplete)" -ForegroundColor Gray
        return
    }

    # Mode 2: /help <angka> -> pagination ala Minecraft
    if ($trimmed -match '^\d+$') {
        $perPage = 6
        $keys = @($script:McHelpData.Keys)
        $totalPages = [math]::Ceiling($keys.Count / $perPage)
        $page = [int]$trimmed
        if ($page -lt 1 -or $page -gt $totalPages) {
            Write-McError "Halaman tidak valid (1-$totalPages)" "/help $trimmed"
            return
        }
        Write-Host "--- Menampilkan bantuan halaman $page dari $totalPages (/help <halaman> | /help all) ---" -ForegroundColor Green
        $start = ($page - 1) * $perPage
        $end = [math]::Min($start + $perPage - 1, $keys.Count - 1)
        for ($i = $start; $i -le $end; $i++) {
            $k = $keys[$i]
            $item = $script:McHelpData[$k]
            Write-Host $item.Usage -ForegroundColor Yellow -NoNewline
            Write-Host " - $($item.Desc)" -ForegroundColor Gray
            if ($item.Subs.Count -gt 0) {
                $subSummary = @($item.Subs.Keys) -join ', '
                Write-Host "  Sub: $subSummary" -ForegroundColor DarkCyan
            }
        }
        return
    }

    # Mode 3: /help <command atau alias> -> detail lengkap subcommand & contoh
    $candidate = if ($trimmed.StartsWith('/')) { $trimmed.ToLower() } else { "/$($trimmed.ToLower())" }
    if ($script:McHelpAliasMap.ContainsKey($candidate)) {
        $candidate = $script:McHelpAliasMap[$candidate]
    }
    if ($script:McHelpData.Contains($candidate)) {
        $item = $script:McHelpData[$candidate]
        Write-Host "=== Bantuan Detail: $candidate ===" -ForegroundColor Green
        Write-Host "Kategori : " -ForegroundColor Gray -NoNewline
        Write-Host $item.Category -ForegroundColor Cyan
        if ($item.Aliases.Count -gt 0) {
            Write-Host "Alias    : " -ForegroundColor Gray -NoNewline
            Write-Host ($item.Aliases -join ', ') -ForegroundColor Yellow
        }
        Write-Host "Sintaks  : " -ForegroundColor Gray -NoNewline
        Write-Host $item.Usage -ForegroundColor Yellow
        Write-Host "Fungsi   : $($item.Desc)" -ForegroundColor Gray
        if ($item.Subs.Count -gt 0) {
            Write-Host ""
            Write-Host "Subcommand & Opsi:" -ForegroundColor Green
            $maxLen = ($item.Subs.Keys | ForEach-Object { $_.Length } | Measure-Object -Maximum).Maximum
            foreach ($sub in $item.Subs.GetEnumerator()) {
                $padded = $sub.Key.PadRight($maxLen + 2)
                Write-Host "  $padded" -ForegroundColor Yellow -NoNewline
                Write-Host "- $($sub.Value)" -ForegroundColor Gray
            }
        }
        if ($item.Examples.Count -gt 0) {
            Write-Host ""
            Write-Host "Contoh Pemakaian:" -ForegroundColor Green
            foreach ($ex in $item.Examples) {
                Write-Host "  $ex" -ForegroundColor DarkCyan
            }
        }
        return
    }

    # Mode 4: Pencarian kata kunci across command, kategori, deskripsi, dan subcommand
    $kw = $trimmed
    $foundItems = @()
    foreach ($entry in $script:McHelpData.GetEnumerator()) {
        $k = $entry.Key
        $item = $entry.Value
        $matchedSubs = @()
        foreach ($sub in $item.Subs.GetEnumerator()) {
            if ($sub.Key -imatch [regex]::Escape($kw) -or $sub.Value -imatch [regex]::Escape($kw)) {
                $matchedSubs += $sub
            }
        }
        $cmdMatch = ($k -imatch [regex]::Escape($kw)) -or
                    ($item.Desc -imatch [regex]::Escape($kw)) -or
                    ($item.Category -imatch [regex]::Escape($kw)) -or
                    (($item.Aliases -join ' ') -imatch [regex]::Escape($kw))
        if ($cmdMatch -or $matchedSubs.Count -gt 0) {
            $foundItems += [pscustomobject]@{
                Key  = $k
                Item = $item
                Subs = $matchedSubs
            }
        }
    }

    if ($foundItems.Count -gt 0) {
        Write-Host "--- Hasil pencarian '/help $trimmed' ($($foundItems.Count) perintah cocok) ---" -ForegroundColor Green
        foreach ($m in $foundItems) {
            Write-Host "  $($m.Item.Usage)" -ForegroundColor Yellow -NoNewline
            Write-Host " - $($m.Item.Desc)" -ForegroundColor Gray
            foreach ($sub in $m.Subs) {
                Write-Host "    > $($sub.Key)" -ForegroundColor DarkCyan -NoNewline
                Write-Host " : $($sub.Value)" -ForegroundColor Gray
            }
        }
        Write-Host "Ketik '/help <command>' untuk melihat detail lengkap." -ForegroundColor DarkGray
    } else {
        Write-McError "Unknown command atau kata kunci '$Topic'. Ketik '/help' untuk daftar lengkap." "/help $Topic"
    }
}

function /execute {
    param(
        [Parameter(Position = 0)] [string]$Selector,
        [Parameter(Position = 1)] [string]$Keyword,
        [Parameter(Position = 2)] [string]$Command,
        [Parameter(ValueFromRemainingArguments = $true)] [string[]]$Rest
    )
    if (-not $Selector -or $Keyword -ne 'run' -or -not $Command) {
        Write-McError "Expected '/execute <@a|@s|@usb|@wifi|@d:serial> run <command> [args...]'" "/execute $Selector $Keyword $Command"
        return
    }
    $cmdName = if ($Command.StartsWith('/')) { $Command } else { "/$Command" }
    if (-not (Get-Command $cmdName -ErrorAction SilentlyContinue)) {
        Write-McError "Unknown command '$Command'" "/execute $Selector run $Command"
        return
    }

    if ($Selector -eq '@s') {
        & $cmdName @Rest
        return
    }

    $lines = & adb devices | Select-Object -Skip 1 | Where-Object { $_ -match '\S+\s+(device|recovery|sideload)' }
    $devices = @($lines | ForEach-Object { ($_ -split '\s+')[0] })

    $targets = switch -Wildcard ($Selector) {
        '@a'    { $devices }
        '@usb'  { @($devices | Where-Object { $_ -notmatch ':' }) }
        '@wifi' { @($devices | Where-Object { $_ -match ':' }) }
        '@d:*'  { @($Selector.Substring(3)) }
        default {
            Write-McError "Unknown selector '$Selector'. Gunakan @a, @s, @usb, @wifi, atau @d:<serial>" "/execute $Selector"
            return
        }
    }

    if ($targets.Count -eq 0) {
        Write-McError "No entity/device was found matching '$Selector'" "/execute $Selector"
        return
    }

    foreach ($serial in $targets) {
        Write-McLog "Menjalankan $cmdName pada target '$serial'..." 'Cyan'
        $script:McAdbTarget = $serial
        try {
            & $cmdName @Rest
        } finally {
            $script:McAdbTarget = $null
        }
    }
}

# --- 2. Koneksi & Perangkat (/dev) ---
function /dev {
    param(
        [Parameter(Position = 0)] [string]$Action = 'list',
        [Parameter(Position = 1)] [string]$Arg1
    )
    switch ($Action.ToLower()) {
        'list'       { adb devices -l }
        'wifi'       {
            if (-not $Arg1) { Write-McError "Expected IP address" "/dev wifi "; return }
            Invoke-McAdb @('tcpip', '5555')
            adb connect "${Arg1}:5555"
        }
        'pair'       {
            if (-not $Arg1) { Write-McError "Expected host:port" "/dev pair "; return }
            adb pair $Arg1
        }
        'connect'    {
            if (-not $Arg1) { Write-McError "Expected host:port" "/dev connect "; return }
            adb connect $Arg1
        }
        'disconnect' {
            if ($Arg1) { adb disconnect $Arg1 } else { adb disconnect }
        }
        'reload'     {
            Write-McLog "Reloading ADB server..." 'Yellow'
            adb kill-server
            adb start-server
            Write-McLog "ADB server siap!" 'Green'
        }
        default { Write-McError "Unknown subcommand '$Action'" "/dev $Action" }
    }
}

# --- 3. Manajemen Aplikasi (/app + Shortcut) ---
function /app {
    param(
        [Parameter(Position = 0)] [string]$Action,
        [Parameter(Position = 1)] [string]$Arg1,
        [Parameter(Position = 2)] [string]$Arg2,
        [Parameter(ValueFromRemainingArguments = $true)] [string[]]$Rest
    )
    if (-not $Action) {
        Write-McError "Incomplete command. Gunakan '/help /app' untuk daftar subcommand." "/app"
        return
    }
    switch ($Action.ToLower()) {
        'install' {
            if (-not $Arg1) { Write-McError "Expected file APK" "/app install "; return }
            $apk = Resolve-McApkInstallPath $Arg1
            Invoke-McAdb @('install', '-r', $apk)
        }
        'downgrade' {
            if (-not $Arg1) { Write-McError "Expected file APK" "/app downgrade "; return }
            $apk = Resolve-McApkInstallPath $Arg1
            Invoke-McAdb @('install', '-r', '-d', $apk)
        }
        'multi' {
            $apks = @()
            if ($Arg1) { $apks += (Resolve-McApkInstallPath $Arg1) }
            if ($Arg2) { $apks += (Resolve-McApkInstallPath $Arg2) }
            if ($Rest) { foreach ($r in $Rest) { $apks += (Resolve-McApkInstallPath $r) } }
            if ($apks.Count -eq 0) { Write-McError "Expected daftar file APK" "/app multi "; return }
            Invoke-McAdb (@('install-multiple') + $apks)
        }
        'uninstall' {
            if (-not $Arg1) { Write-McError "Expected package name" "/app uninstall "; return }
            if ($Arg2 -eq 'keep') { Invoke-McAdb @('uninstall', '-k', $Arg1) }
            else { Invoke-McAdb @('uninstall', $Arg1) }
        }
        'list' {
            $scope = if ($Arg1) { $Arg1.ToLower() } else { 'all' }
            $filter = $Arg2
            $pmArgs = switch ($scope) {
                'all'    { @('shell', 'pm', 'list', 'packages') }
                '3rd'    { @('shell', 'pm', 'list', 'packages', '-3') }
                'system' { @('shell', 'pm', 'list', 'packages', '-s') }
                default  { $filter = $Arg1; @('shell', 'pm', 'list', 'packages') }
            }
            if ($filter) { Invoke-McAdb $pmArgs | Select-String $filter }
            else { Invoke-McAdb $pmArgs }
        }
        'clear' {
            if (-not $Arg1) { Write-McError "Expected package name" "/app clear "; return }
            Invoke-McAdb @('shell', 'pm', 'clear', $Arg1)
        }
        'debloat' {
            if (-not $Arg1) { Write-McError "Expected package name" "/app debloat "; return }
            Invoke-McAdb @('shell', 'pm', 'disable-user', '--user', '0', $Arg1)
        }
        'enable' {
            if (-not $Arg1) { Write-McError "Expected package name" "/app enable "; return }
            Invoke-McAdb @('shell', 'pm', 'enable', $Arg1)
        }
        'path' {
            if (-not $Arg1) { Write-McError "Expected package name" "/app path "; return }
            Invoke-McAdb @('shell', 'pm', 'path', $Arg1)
        }
        'grant' {
            if (-not $Arg1 -or -not $Arg2) { Write-McError "Expected <pkg> <permission>" "/app grant $Arg1 $Arg2"; return }
            Invoke-McAdb @('shell', 'pm', 'grant', $Arg1, $Arg2)
            Write-McLog "Granted '$Arg2' to $Arg1" 'Green'
        }
        'revoke' {
            if (-not $Arg1 -or -not $Arg2) { Write-McError "Expected <pkg> <permission>" "/app revoke $Arg1 $Arg2"; return }
            Invoke-McAdb @('shell', 'pm', 'revoke', $Arg1, $Arg2)
            Write-McLog "Revoked '$Arg2' from $Arg1" 'Yellow'
        }
        'open' {
            if (-not $Arg1) { Write-McError "Expected component (pkg/activity)" "/app open "; return }
            Invoke-McAdb @('shell', 'am', 'start', '-n', $Arg1)
        }
        'kill' {
            if (-not $Arg1) { Write-McError "Expected <pkg> atau @a" "/app kill "; return }
            if ($Arg1 -eq '@a') {
                Invoke-McAdb @('shell', 'am', 'kill-all')
                Write-McLog "Killed all background processes" 'Green'
            } else {
                Invoke-McAdb @('shell', 'am', 'force-stop', $Arg1)
                Write-McLog "Killed $Arg1" 'Green'
            }
        }
        default { Write-McError "Unknown subcommand '$Action'" "/app $Action" }
    }
}

# Shortcut populer ala Minecraft
function /install { param([Parameter(Position = 0)][string]$Apk) /app install $Apk }
function /list    { param([Parameter(Position = 0)][string]$Scope = 'all', [Parameter(Position = 1)][string]$Filter) /app list $Scope $Filter }
function /clear   { param([Parameter(Position = 0)][string]$Pkg) /app clear $Pkg }
function /kill    { param([Parameter(Position = 0)][string]$Target) /app kill $Target }

# --- 4. Baterai & Monitoring (/battery, /stats) ---
function /battery {
    param(
        [Parameter(Position = 0)] [string]$Action = 'info',
        [Parameter(Position = 1)] [string]$Level
    )
    switch ($Action.ToLower()) {
        'info'  { Invoke-McAdb @('shell', 'dumpsys', 'battery') }
        'set'   {
            if ($Level -notmatch '^\d+$') { Write-McError "Expected angka level (0-100)" "/battery set $Level"; return }
            Invoke-McAdb @('shell', 'dumpsys', 'battery', 'set', 'level', $Level)
            Write-McLog "Set battery level to $Level%" 'Green'
        }
        'reset' {
            Invoke-McAdb @('shell', 'dumpsys', 'battery', 'reset')
            Write-McLog "Battery status di-reset ke kondisi asli" 'Green'
        }
        default { Write-McError "Unknown subcommand '$Action'" "/battery $Action" }
    }
}

function /stats {
    param(
        [Parameter(Position = 0)] [string]$Metric,
        [Parameter(Position = 1)] [string]$Arg1
    )
    switch ($Metric.ToLower()) {
        'ram'  {
            if (-not $Arg1) { Write-McError "Expected package name" "/stats ram "; return }
            Invoke-McAdb @('shell', 'dumpsys', 'meminfo', $Arg1)
        }
        'fps'  {
            if (-not $Arg1) { Write-McError "Expected package name" "/stats fps "; return }
            Invoke-McAdb @('shell', 'dumpsys', 'gfxinfo', $Arg1)
        }
        'cpu'  { Invoke-McAdb @('shell', 'top', '-n', '1') }
        'prop' {
            if ($Arg1) { Invoke-McAdb @('shell', 'getprop', $Arg1) }
            else { Invoke-McAdb @('shell', 'getprop') }
        }
        default { Write-McError "Unknown metric '$Metric'. Pilih: ram, fps, cpu, prop" "/stats $Metric" }
    }
}

# --- 5. Layar & Simulasi Input (/screen, /input) ---
function /screen {
    param(
        [Parameter(Position = 0)] [string]$Action,
        [Parameter(Position = 1)] [string]$Arg1
    )
    switch ($Action.ToLower()) {
        'res' {
            if ($Arg1) { Invoke-McAdb @('shell', 'wm', 'size', $Arg1) }
            else { Invoke-McAdb @('shell', 'wm', 'size') }
        }
        'dpi' {
            if ($Arg1) { Invoke-McAdb @('shell', 'wm', 'density', $Arg1) }
            else { Invoke-McAdb @('shell', 'wm', 'density') }
        }
        'ss' {
            $ssDir = (Get-McAdbWorkspaceDirs).ScreenshotDir
            $suffix = if ($script:McAdbTarget) { "_$($script:McAdbTarget -replace '[:\\/*?<>|]', '_')" } else { "" }
            $file = Join-Path $ssDir "ss_$(Get-Date -Format 'yyyyMMdd_HHmmss')$suffix.png"
            $targetArg = if ($script:McAdbTarget) { "-s $($script:McAdbTarget) " } else { "" }
            cmd /c "adb ${targetArg}exec-out screencap -p > `"$file`""
            Write-McLog "Screenshot tersimpan: $file" 'Green'
        }
        'rec' {
            if ($script:McInChatbox) {
                Write-McLog "Perintah '/screen rec' butuh Ctrl+C interaktif; jalankan langsung di terminal utama." 'Yellow'
                return
            }
            $name = if ($Arg1) { $Arg1 } else { 'adb_rec.mp4' }
            Write-McLog "Merekam layar ke /sdcard/$name (Tekan Ctrl+C untuk berhenti)..." 'Yellow'
            Invoke-McAdb @('shell', 'screenrecord', "/sdcard/$name")
        }
        default { Write-McError "Unknown subcommand '$Action'. Pilih: res, dpi, ss, rec" "/screen $Action" }
    }
}

function /input {
    param(
        [Parameter(Position = 0)] [string]$Action,
        [Parameter(ValueFromRemainingArguments = $true)] [string[]]$Rest
    )
    $keyMap = @{
        home = '3'; back = '4'; power = '26'; volup = '24'
        voldown = '25'; enter = '66'; menu = '82'
    }
    switch ($Action.ToLower()) {
        'tap' {
            if ($Rest.Count -lt 2) { Write-McError "Expected <x> <y>" "/input tap $($Rest -join ' ')"; return }
            Invoke-McAdb @('shell', 'input', 'tap', $Rest[0], $Rest[1])
        }
        'swipe' {
            if ($Rest.Count -lt 4) { Write-McError "Expected <x1> <y1> <x2> <y2> [ms]" "/input swipe $($Rest -join ' ')"; return }
            $ms = if ($Rest.Count -ge 5) { $Rest[4] } else { '300' }
            Invoke-McAdb @('shell', 'input', 'swipe', $Rest[0], $Rest[1], $Rest[2], $Rest[3], $ms)
        }
        'text' {
            if ($Rest.Count -eq 0) { Write-McError "Expected teks" "/input text "; return }
            $encoded = ($Rest -join ' ') -replace ' ', '%s'
            Invoke-McAdb @('shell', 'input', 'text', $encoded)
        }
        'key' {
            if ($Rest.Count -lt 1) { Write-McError "Expected kode tombol atau nama (home/back/power/...)" "/input key "; return }
            $k = $Rest[0].ToLower()
            $code = if ($keyMap.ContainsKey($k)) { $keyMap[$k] } else { $Rest[0] }
            Invoke-McAdb @('shell', 'input', 'keyevent', $code)
        }
        'home'  { Invoke-McAdb @('shell', 'input', 'keyevent', '3') }
        'back'  { Invoke-McAdb @('shell', 'input', 'keyevent', '4') }
        'power' { Invoke-McAdb @('shell', 'input', 'keyevent', '26') }
        default { Write-McError "Unknown subcommand '$Action'" "/input $Action" }
    }
}

# --- 6. File & Storage (/file) ---
function /file {
    param(
        [Parameter(Position = 0)] [string]$Action,
        [Parameter(Position = 1)] [string]$Arg1,
        [Parameter(Position = 2)] [string]$Arg2
    )
    switch ($Action.ToLower()) {
        'push' {
            if (-not $Arg1 -or -not $Arg2) { Write-McError "Expected <src> <dst>" "/file push $Arg1 $Arg2"; return }
            $src = Resolve-McWorkspacePath $Arg1 (Get-McAdbWorkspaceDirs).PushDir
            Invoke-McAdb @('push', $src, $Arg2)
        }
        'pull' {
            if (-not $Arg1) { Write-McError "Expected <src> [dst]" "/file pull "; return }
            $dst = if ($Arg2) { $Arg2 } else { (Get-McAdbWorkspaceDirs).PullDir }
            Invoke-McAdb @('pull', $Arg1, $dst)
        }
        'ls' {
            $path = if ($Arg1) { $Arg1 } else { '/sdcard/' }
            Invoke-McAdb @('shell', 'ls', '-la', $path)
        }
        'rm' {
            if (-not $Arg1) { Write-McError "Expected <path>" "/file rm "; return }
            Invoke-McAdb @('shell', 'rm', '-rf', $Arg1)
        }
        default { Write-McError "Unknown subcommand '$Action'. Pilih: push, pull, ls, rm" "/file $Action" }
    }
}

# --- 7. Pengaturan Sistem (/gamerule | alias /set) ---
function /gamerule {
    param(
        [Parameter(Position = 0)] [string]$Rule,
        [Parameter(Position = 1)] [string]$Value
    )
    if (-not $Rule -or -not $Value) {
        Write-McError "Expected '/gamerule <anim|brightness|airplane|wifi|data> <value>'" "/gamerule $Rule $Value"
        return
    }
    switch ($Rule.ToLower()) {
        'anim' {
            Invoke-McAdb @('shell', 'settings', 'put', 'global', 'window_animation_scale', $Value)
            Invoke-McAdb @('shell', 'settings', 'put', 'global', 'transition_animation_scale', $Value)
            Invoke-McAdb @('shell', 'settings', 'put', 'global', 'animator_duration_scale', $Value)
            Write-McLog "Gamerule anim is now set to: ${Value}x" 'Green'
        }
        'brightness' {
            Invoke-McAdb @('shell', 'settings', 'put', 'system', 'screen_brightness', $Value)
            Write-McLog "Gamerule brightness is now set to: $Value" 'Green'
        }
        'airplane' {
            $v = switch ($Value.ToLower()) {
                { $_ -in '1', 'on', 'true' }   { '1' }
                { $_ -in '0', 'off', 'false' } { '0' }
                default { Write-McError "Expected true/false/on/off/1/0" "/gamerule airplane $Value"; return }
            }
            Invoke-McAdb @('shell', 'settings', 'put', 'global', 'airplane_mode_on', $v)
            Write-McLog "Gamerule airplane is now set to: $Value" 'Green'
        }
        'wifi' {
            $v = switch ($Value.ToLower()) {
                { $_ -in 'enable', 'on', 'true', '1' }   { 'enable' }
                { $_ -in 'disable', 'off', 'false', '0' } { 'disable' }
                default { Write-McError "Expected enable/disable/on/off" "/gamerule wifi $Value"; return }
            }
            Invoke-McAdb @('shell', 'svc', 'wifi', $v)
            Write-McLog "Gamerule wifi is now set to: $v" 'Green'
        }
        'data' {
            $v = switch ($Value.ToLower()) {
                { $_ -in 'enable', 'on', 'true', '1' }   { 'enable' }
                { $_ -in 'disable', 'off', 'false', '0' } { 'disable' }
                default { Write-McError "Expected enable/disable/on/off" "/gamerule data $Value"; return }
            }
            Invoke-McAdb @('shell', 'svc', 'data', $v)
            Write-McLog "Gamerule data is now set to: $v" 'Green'
        }
        default { Write-McError "Unknown gamerule '$Rule'" "/gamerule $Rule" }
    }
}

# --- 8. Booting & Log (/reboot, /log) ---
function /reboot {
    param(
        [Parameter(Position = 0)] [string]$Mode = 'system'
    )
    switch ($Mode.ToLower()) {
        'system'     { Invoke-McAdb @('reboot') }
        'recovery'   { Invoke-McAdb @('reboot', 'recovery') }
        'bootloader' { Invoke-McAdb @('reboot', 'bootloader') }
        'edl'        { Invoke-McAdb @('reboot', 'edl') }
        default      { Write-McError "Unknown reboot mode '$Mode'. Pilih: system, recovery, bootloader, edl" "/reboot $Mode" }
    }
}

function /log {
    param(
        [Parameter(Position = 0)] [string]$Action = 'show',
        [Parameter(Position = 1)] [string]$Filter
    )
    switch ($Action.ToLower()) {
        'show'  {
            if ($script:McInChatbox) {
                Write-McLog "Mode chatbox: menampilkan 40 baris logcat terakhir." 'Yellow'
                if ($Filter) { Invoke-McAdb @('logcat', '-d', '-t', '40', $Filter) }
                else { Invoke-McAdb @('logcat', '-d', '-t', '40') }
                return
            }
            if ($Filter) { Invoke-McAdb @('logcat', $Filter) }
            else { Invoke-McAdb @('logcat') }
        }
        'error' {
            if ($script:McInChatbox) {
                Write-McLog "Mode chatbox: menampilkan 40 baris logcat error (*:E) terakhir." 'Yellow'
                Invoke-McAdb @('logcat', '-d', '-t', '40', '*:E')
                return
            }
            Invoke-McAdb @('logcat', '*:E')
        }
        'clear' {
            Invoke-McAdb @('logcat', '-c')
            Write-McLog "Logcat dibersihkan" 'Green'
        }
        default { Invoke-McAdb @('logcat', $Action) }
    }
}

function script:Resolve-McLocalPath {
    param([string]$RawPath)
    $t = $RawPath.Trim()
    if ($t -eq '~' -or $t -like '~/*' -or $t -like '~\*') {
        $homeDir = $HOME
        $t = if ($t.Length -eq 1) { $homeDir } else { Join-Path $homeDir $t.Substring(2) }
    }
    if ([System.IO.Path]::IsPathRooted($t)) {
        return [System.IO.Path]::GetFullPath($t)
    }
    return [System.IO.Path]::GetFullPath((Join-Path (Get-Location).Path $t))
}

function /cd {
    param([Parameter(ValueFromRemainingArguments = $true)] [string[]]$Folder)
    $raw = if ($Folder) { ($Folder -join ' ').Trim() } else { '' }
    if (-not $raw) {
        Write-McLog "Folder aktif: $((Get-Location).Path)" 'Cyan'
        return
    }
    try {
        $resolved = Resolve-McLocalPath $raw
        if (-not (Test-Path -LiteralPath $resolved -PathType Container)) {
            Write-McError "Folder tidak ditemukan: '$raw'" "/cd $raw"
            return
        }
        Set-Location -LiteralPath $resolved
        Write-McLog "Folder aktif diubah ke: $resolved" 'Green'
    } catch {
        Write-McError "Gagal membuka folder '$raw': $($_.Exception.Message)" "/cd $raw"
    }
}

# --- 9. TWRP & Sideload (/sideload, /twrp) ---
function /sideload {
    param([Parameter(ValueFromRemainingArguments = $true)] [string[]]$ZipOrFolder)
    $raw = if ($ZipOrFolder) { ($ZipOrFolder -join ' ').Trim() } else { '' }
    if (-not $raw) { Write-McError "Expected file ZIP atau folder berisi ZIP" "/sideload "; return }

    $resolved = Resolve-McWorkspacePath $raw (Get-McAdbWorkspaceDirs).SideloadDir
    if (Test-Path -LiteralPath $resolved -PathType Container) {
        $zips = @(Get-ChildItem -LiteralPath $resolved -Filter '*.zip' -File -ErrorAction SilentlyContinue | Sort-Object Name)
        if ($zips.Count -eq 0) {
            $zips = @(Get-ChildItem -LiteralPath $resolved -Filter '*.zip' -File -Recurse -ErrorAction SilentlyContinue | Sort-Object FullName)
        }
        if ($zips.Count -eq 0) {
            Write-McError "Tidak ada file .zip ditemukan di folder '$resolved'." "/sideload $raw"
            return
        }
        if ($zips.Count -eq 1) {
            Write-McLog "Menemukan 1 ZIP di folder: $($zips[0].Name)" 'Cyan'
            Invoke-McAdb @('sideload', $zips[0].FullName)
            return
        }
        Write-McLog "Ditemukan $($zips.Count) file .zip di '$resolved'. Pilih salah satu:" 'Yellow'
        $cwd = (Get-Location).Path.TrimEnd('\', '/') + '\'
        foreach ($z in $zips) {
            $disp = if ($z.FullName.StartsWith($cwd, [System.StringComparison]::OrdinalIgnoreCase)) { $z.FullName.Substring($cwd.Length) } else { $z.FullName }
            $hint = if ($disp -match '\s') { "/sideload `"$disp`"" } else { "/sideload $disp" }
            Write-Host "  - $hint" -ForegroundColor Cyan
        }
        return
    }

    $targetZip = if (Test-Path -LiteralPath $resolved -PathType Leaf) { $resolved } else { $raw }
    Invoke-McAdb @('sideload', $targetZip)
}

function /twrp {
    param(
        [Parameter(Position = 0)] [string]$Action,
        [Parameter(Position = 1)] [string]$Arg1,
        [Parameter(ValueFromRemainingArguments = $true)] [string[]]$Rest
    )
    if (-not $Action) { Write-McError "Expected subcommand TWRP" "/twrp"; return }
    switch ($Action.ToLower()) {
        'sideload' { Invoke-McAdb @('shell', 'twrp', 'sideload') }
        'install'  {
            if (-not $Arg1) { Write-McError "Expected path file ZIP di HP" "/twrp install "; return }
            Invoke-McAdb @('shell', 'twrp', 'install', $Arg1)
        }
        'wipe' {
            $target = if ($Arg1) { $Arg1.ToLower() } else { 'both' }
            switch ($target) {
                'both'   { Invoke-McAdb @('shell', 'twrp', 'wipe', 'cache'); Invoke-McAdb @('shell', 'twrp', 'wipe', 'dalvik') }
                'cache'  { Invoke-McAdb @('shell', 'twrp', 'wipe', 'cache') }
                'dalvik' { Invoke-McAdb @('shell', 'twrp', 'wipe', 'dalvik') }
                default  { Invoke-McAdb @('shell', 'twrp', 'wipe', $target) }
            }
        }
        'backup' {
            $name = if ($Arg1) { $Arg1 } else { 'backup_adb' }
            Invoke-McAdb @('shell', 'twrp', 'backup', 'SDB', $name)
        }
        'restore' {
            if (-not $Arg1) { Write-McError "Expected nama backup" "/twrp restore "; return }
            Invoke-McAdb @('shell', 'twrp', 'restore', $Arg1)
        }
        'decrypt' {
            if (-not $Arg1) { Write-McError "Expected PIN/password" "/twrp decrypt "; return }
            Invoke-McAdb @('shell', 'twrp', 'decrypt', $Arg1)
        }
        'raw' {
            $rawArgs = @()
            if ($Arg1) { $rawArgs += $Arg1 }
            if ($Rest) { $rawArgs += $Rest }
            Invoke-McAdb (@('shell', 'twrp') + $rawArgs)
        }
        default { Write-McError "Unknown subcommand '$Action'" "/twrp $Action" }
    }
}

function script:Resolve-McFastbootExe {
    if ($script:McAdbPath) {
        $parent = Split-Path $script:McAdbPath -Parent
        $cand = Join-Path $parent 'fastboot.exe'
        if (Test-Path -LiteralPath $cand -PathType Leaf) { return $cand }
    }
    $cmd = Get-Command 'fastboot.exe' -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    return $null
}

function /fastboot {
    param(
        [Parameter(Position = 0)] [string]$Action,
        [Parameter(ValueFromRemainingArguments = $true)] [string[]]$Rest
    )
    if (-not $Action) {
        Write-McError "Expected subcommand Fastboot (devices, reboot, getvar, flash, boot, erase, format, oem, flashing, set_active, raw, path)" "/fastboot "
        return
    }

    $act = $Action.ToLower()
    $fb = Resolve-McFastbootExe
    $ws = Get-McAdbWorkspaceDirs

    if ($act -eq 'path') {
        Write-McLog "Fastboot Executable : $(if ($fb) { $fb } else { 'Tidak ditemukan' })" $(if ($fb) { 'Cyan' } else { 'Yellow' })
        Write-McLog "Install Dir         : $($ws.InstallDir)" 'Gray'
        return
    }

    if (-not $fb) {
        Write-McError "fastboot.exe tidak ditemukan di folder platform-tools atau PATH." "/fastboot $Action"
        return
    }

    $fbArgs = @()
    if ($script:McTargetSerial) {
        $fbArgs += @('-s', $script:McTargetSerial)
    }

    switch ($act) {
        { $_ -in @('devices', 'list') } { $fbArgs += @('devices', '-l') }
        'reboot' {
            $fbArgs += 'reboot'
            if ($Rest) { $fbArgs += $Rest[0] }
        }
        'getvar' {
            $fbArgs += 'getvar'
            $fbArgs += $(if ($Rest) { $Rest[0] } else { 'all' })
        }
        'flash' {
            if (-not $Rest -or $Rest.Count -lt 2) { Write-McError "Expected partisi & file image untuk '/fastboot flash <partisi> <file_img>'" "/fastboot flash "; return }
            $fbArgs += 'flash'
            $fbArgs += $Rest[0]
            $img = Resolve-McWorkspacePath $Rest[1] $ws.InstallDir
            $fbArgs += $img
            if ($Rest.Count -gt 2) { $fbArgs += $Rest[2..($Rest.Count - 1)] }
        }
        'boot' {
            if (-not $Rest -or $Rest.Count -lt 1) { Write-McError "Expected file image untuk '/fastboot boot <file_img>'" "/fastboot boot "; return }
            $fbArgs += 'boot'
            $img = Resolve-McWorkspacePath $Rest[0] $ws.InstallDir
            $fbArgs += $img
            if ($Rest.Count -gt 1) { $fbArgs += $Rest[1..($Rest.Count - 1)] }
        }
        'erase' {
            if (-not $Rest -or $Rest.Count -lt 1) { Write-McError "Expected nama partisi untuk '/fastboot erase <partisi>'" "/fastboot erase "; return }
            $fbArgs += @('erase', $Rest[0])
        }
        'format' {
            if (-not $Rest -or $Rest.Count -lt 1) { Write-McError "Expected nama partisi untuk '/fastboot format <partisi>'" "/fastboot format "; return }
            $fbArgs += @('format', $Rest[0])
        }
        'oem' {
            if (-not $Rest) { Write-McError "Expected perintah OEM" "/fastboot oem "; return }
            $fbArgs += 'oem'
            $fbArgs += $Rest
        }
        'flashing' {
            if (-not $Rest) { Write-McError "Expected perintah flashing" "/fastboot flashing "; return }
            $fbArgs += 'flashing'
            $fbArgs += $Rest
        }
        'set_active' {
            if (-not $Rest) { Write-McError "Expected slot (a|b)" "/fastboot set_active "; return }
            $fbArgs += @('set_active', $Rest[0])
        }
        'raw' {
            if (-not $Rest) { Write-McError "Expected argumen fastboot" "/fastboot raw "; return }
            $fbArgs += $Rest
        }
        default {
            Write-McError "Unknown subcommand '$Action'. Pilih: devices, reboot, getvar, flash, boot, erase, format, oem, flashing, set_active, raw, path" "/fastboot $Action"
            return
        }
    }

    Write-McLog "Menjalankan fastboot $($fbArgs -join ' ')..." 'Cyan'
    & $fb @fbArgs
}

# --- 9b. APK Modding Tools (/apkeditor, /apktool) ---
function script:Resolve-McJavaExe {
    if ($env:JAVA_HOME) {
        $cand = Join-Path $env:JAVA_HOME 'bin\java.exe'
        if (Test-Path -LiteralPath $cand -PathType Leaf) { return $cand }
    }
    $cmd = Get-Command 'java.exe' -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    return $null
}

function script:Resolve-McJarTool {
    param([string]$EnvVar, [string[]]$Patterns)
    $envVal = [Environment]::GetEnvironmentVariable($EnvVar)
    if ($envVal) {
        $clean = $envVal.Trim('"')
        if (Test-Path -LiteralPath $clean -PathType Leaf) { return $clean }
    }
    $wsRoot = Get-McWorkspaceRoot
    $dirs = @(
        (Get-Location).Path,
        (Join-Path $wsRoot 'Tools'),
        $wsRoot,
        $PSScriptRoot,
        (Join-Path $wsRoot 'tools'),
        (Join-Path $env:LOCALAPPDATA 'ADB-Terminal\Tools'),
        (Join-Path $env:LOCALAPPDATA 'ADB-Terminal\tools')
    ) | Where-Object { $_ -and (Test-Path -LiteralPath $_ -PathType Container) }
    foreach ($d in $dirs) {
        foreach ($pat in $Patterns) {
            $hit = Get-ChildItem -LiteralPath $d -Filter $pat -File -ErrorAction SilentlyContinue | Sort-Object Name | Select-Object -First 1
            if ($hit) { return $hit.FullName }
        }
    }
    return $null
}

function script:Resolve-McApktool {
    $jar = Resolve-McJarTool 'APKTOOL_JAR' @('apktool.jar', 'apktool_*.jar', 'apktool*.jar')
    if ($jar) { return [pscustomobject]@{ Kind = 'jar'; Path = $jar } }
    foreach ($name in @('apktool.exe', 'apktool.bat', 'apktool.cmd')) {
        $local = Join-Path (Get-Location).Path $name
        if (Test-Path -LiteralPath $local -PathType Leaf) {
            return [pscustomobject]@{ Kind = $(if ($name -like '*.exe') { 'exe' } else { 'bat' }); Path = $local }
        }
        $cmd = Get-Command $name -ErrorAction SilentlyContinue
        if ($cmd) {
            return [pscustomobject]@{ Kind = $(if ($name -like '*.exe') { 'exe' } else { 'bat' }); Path = $cmd.Source }
        }
    }
    return $null
}

function script:Get-McWorkspaceRoot {
    if ($PSScriptRoot) {
        $parent = Split-Path -Parent $PSScriptRoot
        if ((Split-Path -Leaf $PSScriptRoot) -ieq 'scripts' -and $parent -and (
            (Test-Path -LiteralPath (Join-Path $parent 'ADB-Terminal.exe') -PathType Leaf) -or
            (Test-Path -LiteralPath (Join-Path $parent 'Tools') -PathType Container)
        )) {
            return $parent
        }
        return $PSScriptRoot
    }
    return (Get-Location).Path
}

function script:Ensure-McDirs {
    param([string[]]$Paths)
    foreach ($d in $Paths) {
        if (-not (Test-Path -LiteralPath $d -PathType Container)) {
            New-Item -ItemType Directory -Force -Path $d -ErrorAction SilentlyContinue | Out-Null
        }
    }
}

function script:Get-McAdbWorkspaceDirs {
    $base = Join-Path (Get-McWorkspaceRoot) 'ADB'
    $slDir = Join-Path $base 'Sideload'
    $inDir = Join-Path $base 'Install'
    $pushDir = Join-Path $base 'Push'
    $pullDir = Join-Path $base 'Pull'
    $ssDir = Join-Path $base 'Screenshot'
    Ensure-McDirs @($slDir, $inDir, $pushDir, $pullDir, $ssDir)
    return [pscustomobject]@{ SideloadDir = $slDir; InstallDir = $inDir; PushDir = $pushDir; PullDir = $pullDir; ScreenshotDir = $ssDir }
}

function script:Get-McApkWorkspaceDirs {
    $base = Join-Path (Get-McWorkspaceRoot) 'APK Modding'
    $inDir = Join-Path $base 'Input APK'
    $outDir = Join-Path $base 'Output APK'
    $decDir = Join-Path $base 'Decompiled APK'
    Ensure-McDirs @($inDir, $outDir, $decDir)
    return [pscustomobject]@{ InputDir = $inDir; OutputDir = $outDir; DecompiledDir = $decDir }
}

function script:Resolve-McWorkspacePath {
    param([string]$RawPath, [string[]]$WorkspaceDirs)
    try {
        $expanded = Resolve-McLocalPath $RawPath
        if (Test-Path -LiteralPath $expanded) { return $expanded }
        foreach ($dir in $WorkspaceDirs) {
            if (-not $dir) { continue }
            $wsCand = [System.IO.Path]::GetFullPath((Join-Path $dir $RawPath))
            if (Test-Path -LiteralPath $wsCand) { return $wsCand }
        }
        $rootCand = [System.IO.Path]::GetFullPath((Join-Path (Get-McWorkspaceRoot) $RawPath))
        if (Test-Path -LiteralPath $rootCand) { return $rootCand }
    } catch {}
    return $RawPath
}

function script:Resolve-McApkInstallPath {
    param([string]$RawPath)
    $adbIn = (Get-McAdbWorkspaceDirs).InstallDir
    $apkWs = Get-McApkWorkspaceDirs
    try {
        $expanded = Resolve-McLocalPath $RawPath
        if (Test-Path -LiteralPath $expanded -PathType Leaf) { return $expanded }
        foreach ($d in @($adbIn, $apkWs.OutputDir, $apkWs.InputDir, (Get-McWorkspaceRoot))) {
            $cand = [System.IO.Path]::GetFullPath((Join-Path $d $RawPath))
            if (Test-Path -LiteralPath $cand -PathType Leaf) { return $cand }
        }
    } catch {}
    return $RawPath
}

function /apkeditor {
    param(
        [Parameter(Position = 0)] [string]$Action,
        [Parameter(ValueFromRemainingArguments = $true)] [string[]]$Rest
    )
    if (-not $Action) { Write-McError "Expected subcommand APKEditor (d, b, m, p, x, info, raw, path)" "/apkeditor "; return }
    $act = $Action.ToLower()
    $jar = Resolve-McJarTool 'APKEDITOR_JAR' @('APKEditor.jar', 'APKEditor*.jar', 'apkeditor*.jar')
    $java = Resolve-McJavaExe
    $ws = Get-McApkWorkspaceDirs

    if ($act -eq 'path') {
        Write-McLog "APKEditor.jar : $(if ($jar) { $jar } else { 'Tidak ditemukan' })" $(if ($jar) { 'Cyan' } else { 'Yellow' })
        Write-McLog "Java runtime  : $(if ($java) { $java } else { 'Tidak ditemukan' })" $(if ($java) { 'Cyan' } else { 'Yellow' })
        Write-McLog "Input APK     : $($ws.InputDir)" 'Gray'
        Write-McLog "Decompiled    : $($ws.DecompiledDir)" 'Gray'
        Write-McLog "Output APK    : $($ws.OutputDir)" 'Gray'
        return
    }
    if (-not $jar) { Write-McError "APKEditor.jar tidak ditemukan di folder Tools/script atau env APKEDITOR_JAR." "/apkeditor $Action"; return }
    if (-not $java) { Write-McError "java.exe tidak ditemukan di PATH atau JAVA_HOME." "/apkeditor"; return }

    $jarArgs = @('-jar', $jar)
    $autoOut = $null
    if ($act -eq 'raw') {
        if (-not $Rest -or $Rest.Count -eq 0) { Write-McError "Expected argumen untuk '/apkeditor raw'" "/apkeditor raw "; return }
        $jarArgs += $Rest
    } elseif ($act -in @('d', 'b', 'm', 'p', 'x', 'info')) {
        if (-not $Rest -or $Rest.Count -eq 0) { Write-McError "Expected input file/folder untuk '/apkeditor $act'" "/apkeditor $act "; return }
        $jarArgs += $act
        $hasI = $Rest | Where-Object { $_ -ieq '-i' }
        $hasO = $Rest | Where-Object { $_ -ieq '-o' }
        $inBase = if ($act -eq 'b') { $ws.DecompiledDir } else { $ws.InputDir }
        if (-not $hasI -and -not $Rest[0].StartsWith('-')) {
            $inp = Resolve-McWorkspacePath $Rest[0] $inBase
            $jarArgs += @('-i', $inp)
            if ($Rest.Count -gt 1) { $jarArgs += $Rest[1..($Rest.Count - 1)] }
            if (-not $hasO -and $act -ne 'info') {
                $clean = $inp.TrimEnd('\', '/')
                $name = if ($act -eq 'b') { [System.IO.Path]::GetFileName($clean) } else { [System.IO.Path]::GetFileNameWithoutExtension($clean) }
                if (-not $name) { $name = 'output' }
                $autoOut = switch ($act) {
                    'd' { Join-Path $ws.DecompiledDir $name }
                    'b' { Join-Path $ws.OutputDir "$name.apk" }
                    'm' { Join-Path $ws.OutputDir "${name}_merged.apk" }
                    'p' { Join-Path $ws.OutputDir "${name}_protected.apk" }
                    'x' { Join-Path $ws.OutputDir "${name}_refactored.apk" }
                }
                if ($autoOut) { $jarArgs += @('-o', $autoOut) }
            }
        } else {
            $jarArgs += $Rest
        }
    } else {
        Write-McError "Unknown subcommand '$Action'. Pilih: d, b, m, p, x, info, raw, path" "/apkeditor $Action"
        return
    }

    Write-McLog "Menjalankan APKEditor ($(Split-Path $jar -Leaf))..." 'Yellow'
    if ($autoOut) { Write-McLog "Output -> $autoOut" 'DarkCyan' }
    & $java @jarArgs
}

function /apktool {
    param(
        [Parameter(Position = 0)] [string]$Action,
        [Parameter(ValueFromRemainingArguments = $true)] [string[]]$Rest
    )
    if (-not $Action) { Write-McError "Expected subcommand Apktool (d, b, if, empty-framework-dir, version, raw, path)" "/apktool "; return }
    $act = $Action.ToLower()
    $tool = Resolve-McApktool
    $java = Resolve-McJavaExe
    $ws = Get-McApkWorkspaceDirs

    if ($act -eq 'path') {
        Write-McLog "Apktool       : $(if ($tool) { "$($tool.Path) ($($tool.Kind))" } else { 'Tidak ditemukan' })" $(if ($tool) { 'Cyan' } else { 'Yellow' })
        Write-McLog "Java runtime  : $(if ($java) { $java } else { 'Tidak ditemukan' })" $(if ($java) { 'Cyan' } else { 'Yellow' })
        Write-McLog "Input APK     : $($ws.InputDir)" 'Gray'
        Write-McLog "Decompiled    : $($ws.DecompiledDir)" 'Gray'
        Write-McLog "Output APK    : $($ws.OutputDir)" 'Gray'
        return
    }
    if (-not $tool) { Write-McError "Apktool tidak ditemukan (apktool.jar / apktool.bat / PATH)." "/apktool $Action"; return }

    $toolArgs = @()
    $autoOut = $null
    switch ($act) {
        { $_ -in 'd', 'b', 'if' } {
            if (-not $Rest -or $Rest.Count -eq 0) { Write-McError "Expected target file/folder untuk '/apktool $act'" "/apktool $act "; return }
            $toolArgs += $act
            $tgt = $Rest[0]
            $hasO = $Rest | Where-Object { $_ -ieq '-o' -or $_ -ieq '--output' }
            if (-not $tgt.StartsWith('-')) {
                $wsBase = if ($act -eq 'b') { $ws.DecompiledDir } else { $ws.InputDir }
                $tgt = Resolve-McWorkspacePath $tgt $wsBase
            }
            $toolArgs += $tgt
            if ($Rest.Count -gt 1) { $toolArgs += $Rest[1..($Rest.Count - 1)] }
            if (-not $hasO -and -not $tgt.StartsWith('-') -and $act -in @('d', 'b')) {
                $clean = $tgt.TrimEnd('\', '/')
                $name = if ($act -eq 'b') { [System.IO.Path]::GetFileName($clean) } else { [System.IO.Path]::GetFileNameWithoutExtension($clean) }
                if (-not $name) { $name = 'output' }
                $autoOut = if ($act -eq 'd') { Join-Path $ws.DecompiledDir $name } else { Join-Path $ws.OutputDir "$name.apk" }
                $toolArgs += @('-o', $autoOut)
            }
        }
        { $_ -in 'empty-framework-dir', 'list-frameworks' } {
            $toolArgs += $act
            if ($Rest) { $toolArgs += $Rest }
        }
        'version' { $toolArgs += '--version' }
        'raw' {
            if (-not $Rest -or $Rest.Count -eq 0) { Write-McError "Expected argumen untuk '/apktool raw'" "/apktool raw "; return }
            $toolArgs += $Rest
        }
        default { Write-McError "Unknown subcommand '$Action'" "/apktool $Action"; return }
    }

    Write-McLog "Menjalankan Apktool ($(Split-Path $tool.Path -Leaf))..." 'Magenta'
    if ($autoOut) { Write-McLog "Output -> $autoOut" 'DarkCyan' }
    if ($tool.Kind -eq 'jar') {
        if (-not $java) { Write-McError "java.exe tidak ditemukan di PATH atau JAVA_HOME." "/apktool"; return }
        & $java -jar $tool.Path @toolArgs
    } else {
        & $tool.Path @toolArgs
    }
}

function /apksigner {
    param(
        [Parameter(Position = 0)] [string]$Action,
        [Parameter(ValueFromRemainingArguments = $true)] [string[]]$Rest
    )
    if (-not $Action) { Write-McError "Expected subcommand APKSigner (sign, verify, raw, path)" "/apksigner "; return }
    $act = $Action.ToLower()
    $jar = Resolve-McJarTool 'APKSIGNER_JAR' @('uber-apk-signer.jar', 'uber-apk-signer*.jar', 'apksigner*.jar')
    $java = Resolve-McJavaExe
    $ws = Get-McApkWorkspaceDirs

    if ($act -eq 'path') {
        Write-McLog "APKSigner     : $(if ($jar) { $jar } else { 'Tidak ditemukan' })" $(if ($jar) { 'Cyan' } else { 'Yellow' })
        Write-McLog "Java runtime  : $(if ($java) { $java } else { 'Tidak ditemukan' })" $(if ($java) { 'Cyan' } else { 'Yellow' })
        Write-McLog "Input APK     : $($ws.InputDir)" 'Gray'
        Write-McLog "Output APK    : $($ws.OutputDir)" 'Gray'
        return
    }
    if (-not $jar) { Write-McError "uber-apk-signer.jar tidak ditemukan di folder Tools/script atau env APKSIGNER_JAR." "/apksigner $Action"; return }
    if (-not $java) { Write-McError "java.exe tidak ditemukan di PATH atau JAVA_HOME." "/apksigner"; return }

    $jarArgs = @('-jar', $jar)
    $autoOut = $null
    if ($act -eq 'raw') {
        if (-not $Rest -or $Rest.Count -eq 0) { Write-McError "Expected argumen untuk '/apksigner raw'" "/apksigner raw "; return }
        $jarArgs += $Rest
    } elseif ($act -in @('sign', 'verify')) {
        if (-not $Rest -or $Rest.Count -eq 0) { Write-McError "Expected file/folder APK untuk '/apksigner $act'" "/apksigner $act "; return }
        $hasApks = $Rest | Where-Object { $_ -ieq '-a' -or $_ -ieq '--apks' }
        $hasOut = $Rest | Where-Object { $_ -ieq '-o' -or $_ -ieq '--out' -or $_ -ieq '--overwrite' }
        $hasResign = $Rest | Where-Object { $_ -ieq '--allowResign' }
        $hasVerify = $Rest | Where-Object { $_ -ieq '-y' -or $_ -ieq '--onlyVerify' }

        if (-not $hasApks -and -not $Rest[0].StartsWith('-')) {
            $inp = Resolve-McWorkspacePath $Rest[0] @($ws.OutputDir, $ws.InputDir)
            $jarArgs += @('-a', $inp)
            if ($Rest.Count -gt 1) { $jarArgs += $Rest[1..($Rest.Count - 1)] }
        } else {
            $jarArgs += $Rest
        }

        if ($act -eq 'verify') {
            if (-not $hasVerify) { $jarArgs += '--onlyVerify' }
        } else {
            if (-not $hasResign -and -not $hasVerify) { $jarArgs += '--allowResign' }
            if (-not $hasOut -and -not $hasVerify) {
                $autoOut = $ws.OutputDir
                $jarArgs += @('-o', $autoOut)
            }
        }
    } else {
        Write-McError "Unknown subcommand '$Action'. Pilih: sign, verify, raw, path" "/apksigner $Action"
        return
    }

    Write-McLog "Menjalankan APKSigner ($(Split-Path $jar -Leaf))..." 'Cyan'
    if ($autoOut) { Write-McLog "Output -> $autoOut" 'DarkCyan' }
    & $java @jarArgs
}

function /tools {
    $adbSrc = if ($script:McAdbPath) { $script:McAdbPath } else { (Get-Command adb.exe -ErrorAction SilentlyContinue).Source }
    if (-not $adbSrc) { $adbSrc = "System PATH (adb tidak ditemukan)" }
    $ed = Resolve-McJarTool 'APKEDITOR_JAR' @('APKEditor.jar', 'APKEditor*.jar', 'apkeditor*.jar')
    $at = Resolve-McApktool
    $sg = Resolve-McJarTool 'APKSIGNER_JAR' @('uber-apk-signer.jar', 'uber-apk-signer*.jar', 'apksigner*.jar')

    Write-Host "[ADB] " -NoNewline -ForegroundColor Green
    Write-Host "Platform Tools: $adbSrc" -ForegroundColor DarkCyan
    Write-Host "[APKEditor] " -NoNewline -ForegroundColor Yellow
    Write-Host "$(if ($ed) { $ed } else { 'Belum ditemukan (/apkeditor path)' })" -ForegroundColor $(if ($ed) { 'DarkCyan' } else { 'Gray' })
    Write-Host "[Apktool] " -NoNewline -ForegroundColor Magenta
    Write-Host "$(if ($at) { "$($at.Path) ($($at.Kind))" } else { 'Belum ditemukan (/apktool path)' })" -ForegroundColor $(if ($at) { 'DarkCyan' } else { 'Gray' })
    Write-Host "[APKSigner] " -NoNewline -ForegroundColor Cyan
    Write-Host "$(if ($sg) { $sg } else { 'Belum ditemukan (/apksigner path)' })" -ForegroundColor $(if ($sg) { 'DarkCyan' } else { 'Gray' })
}

# --- 10. Custom Chatbox ala Minecraft (/chat, /say) ---
$script:McInChatbox = $false

function /say {
    param([Parameter(ValueFromRemainingArguments = $true)] [string[]]$Message)
    if (-not $Message -or $Message.Count -eq 0) {
        Write-McError "Expected pesan untuk '/say <pesan>'" "/say "
        return
    }
    Write-Host "[Server] " -ForegroundColor Magenta -NoNewline
    Write-Host ($Message -join ' ') -ForegroundColor White
}

function script:Split-McCommandLine {
    param([string]$Text)
    $result = New-Object System.Collections.Generic.List[string]
    if ([string]::IsNullOrWhiteSpace($Text)) { return @() }
    $regexMatches = [regex]::Matches($Text, '"([^"]*)"|''([^'']*)''|(\S+)')
    foreach ($m in $regexMatches) {
        if ($m.Groups[1].Success) { $result.Add($m.Groups[1].Value) }
        elseif ($m.Groups[2].Success) { $result.Add($m.Groups[2].Value) }
        else { $result.Add($m.Groups[3].Value) }
    }
    return @($result.ToArray())
}

function script:Get-McSuggestions {
    param([string]$Buffer)

    $empty = [pscustomobject]@{
        Items       = @()
        GhostHint   = ''
        TokenStart  = if ($Buffer) { $Buffer.Length } else { 0 }
        TokenLength = 0
    }
    if ([string]::IsNullOrEmpty($Buffer) -or -not $Buffer.StartsWith('/')) {
        return $empty
    }

    $tokenMatches = [regex]::Matches($Buffer, '"[^"]*"?|''[^'']*''?|\S+')
    $tokens = @($tokenMatches | ForEach-Object { $_.Value })
    $hasTrailingSpace = ($Buffer -match '\s$')

    if ($hasTrailingSpace) {
        $activeIdx = $tokens.Count
        $tokenStart = $Buffer.Length
        $tokenLen = 0
        $prefix = ''
    } else {
        $activeIdx = [math]::Max(0, $tokens.Count - 1)
        $last = $tokenMatches[$tokenMatches.Count - 1]
        $tokenStart = $last.Index
        $tokenLen = $last.Length
        $prefix = $last.Value
    }

    $items = New-Object System.Collections.Generic.List[object]
    $addItem = {
        param([string]$Insert, [string]$Tip)
        $items.Add([pscustomobject]@{
            Insert = $Insert
            Label  = $Insert
            Tip    = $Tip
        })
    }

    $addCommandList = {
        param([string]$Word, [bool]$IncludeChatBuiltins)
        $seen = @{}
        foreach ($k in $script:McHelpData.Keys) {
            if ($k -like "$Word*" -and -not $seen.ContainsKey($k)) {
                $seen[$k] = $true
                & $addItem $k $script:McHelpData[$k].Desc
            }
        }
        foreach ($ak in ($script:McHelpAliasMap.Keys | Sort-Object)) {
            if ($ak -like "$Word*" -and -not $seen.ContainsKey($ak)) {
                $seen[$ak] = $true
                $tgt = $script:McHelpAliasMap[$ak]
                & $addItem $ak "Alias untuk $tgt"
            }
        }
        if ($IncludeChatBuiltins) {
            $builtins = [ordered]@{
                '/clear-chat' = 'Bersihkan riwayat log chatbox'
                '/exit'       = 'Keluar dari chatbox'
            }
            foreach ($bk in $builtins.Keys) {
                if ($bk -like "$Word*" -and -not $seen.ContainsKey($bk)) {
                    $seen[$bk] = $true
                    & $addItem $bk $builtins[$bk]
                }
            }
        }
    }

    $resolveCmd = {
        param([string]$Raw)
        $lc = $Raw.ToLower()
        if ($script:McHelpAliasMap.ContainsKey($lc)) { return $script:McHelpAliasMap[$lc] }
        return $lc
    }

    $addLocalPathSuggestions = {
        param([string]$FilePattern, [string]$FileTip, [string]$RawToken, [bool]$IncludeFiles, [scriptblock]$EmitFn = $addItem)
        try {
            $quoteChar = if ($RawToken.Length -gt 0 -and ($RawToken[0] -eq '"' -or $RawToken[0] -eq "'")) { $RawToken[0] } else { $null }
            $unquoted = if ($quoteChar) { $RawToken.Substring(1) } else { $RawToken }
            if ($quoteChar -and $unquoted.Length -gt 0 -and $unquoted[$unquoted.Length - 1] -eq $quoteChar) {
                $unquoted = $unquoted.Substring(0, $unquoted.Length - 1)
            }
            if ($unquoted.Length -eq 2 -and [char]::IsLetter($unquoted[0]) -and $unquoted[1] -eq ':') {
                $unquoted += '\'
            }

            $lastSep = [math]::Max($unquoted.LastIndexOf('\'), $unquoted.LastIndexOf('/'))
            $dirPart = if ($lastSep -ge 0) { $unquoted.Substring(0, $lastSep + 1) } else { '' }
            $namePrefix = if ($lastSep -ge 0) { $unquoted.Substring($lastSep + 1) } else { $unquoted }

            $cwd = (Get-Location).Path
            $searchDir = if (-not $dirPart) {
                $cwd
            } else {
                $exp = $dirPart
                if ($exp -eq '~' -or $exp -like '~/*' -or $exp -like '~\*') {
                    $exp = if ($exp.Length -eq 1) { $HOME } else { Join-Path $HOME $exp.Substring(2) }
                }
                if ([System.IO.Path]::IsPathRooted($exp)) { $exp } else {
                    $cwdCand = [System.IO.Path]::GetFullPath((Join-Path $cwd $exp))
                    if (Test-Path -LiteralPath $cwdCand -PathType Container) { $cwdCand }
                    else { [System.IO.Path]::GetFullPath((Join-Path (Get-McWorkspaceRoot) $exp)) }
                }
            }

            if (-not (Test-Path -LiteralPath $searchDir -PathType Container)) { return }

            $formatInsert = {
                param([string]$Cand, [bool]$IsDir)
                if ($quoteChar -or $Cand.Contains(' ')) {
                    $q = if ($quoteChar) { $quoteChar } else { '"' }
                    if ($IsDir) { return "$q$Cand" } else { return "$q$Cand$q" }
                }
                return $Cand
            }

            Get-ChildItem -LiteralPath $searchDir -Directory -ErrorAction SilentlyContinue |
                Sort-Object Name |
                ForEach-Object {
                    if ($_.Name.StartsWith('.')) { return }
                    if ($_.Name -like "$namePrefix*") {
                        $cand = "$dirPart$($_.Name)\"
                        & $EmitFn (& $formatInsert $cand $true) 'Folder (Tab untuk buka isi)'
                    }
                }

            if ($IncludeFiles -and $FilePattern) {
                $patterns = $FilePattern -split ';' | Where-Object { $_ }
                $files = $patterns | ForEach-Object {
                    Get-ChildItem -LiteralPath $searchDir -Filter $_.Trim() -File -ErrorAction SilentlyContinue
                } | Sort-Object Name -Unique
                $files | ForEach-Object {
                    if ($_.Name -like "$namePrefix*") {
                        $cand = "$dirPart$($_.Name)"
                        & $EmitFn (& $formatInsert $cand $false) $FileTip
                    }
                }
            }
        } catch {}
    }

    $addWorkspaceAndLocalPathSuggestions = {
        param([string]$FilePattern, [string]$FileTip, [string]$RawToken, [bool]$IncludeFiles, [object[]]$WorkspaceDirs)
        $seen = @{}
        $addUnique = {
            param([string]$Insert, [string]$Tip)
            if (-not $seen.ContainsKey($Insert)) {
                $seen[$Insert] = $true
                & $addItem $Insert $Tip
            }
        }
        $formatWs = {
            param([string]$Label, [string]$ItemName, [bool]$TrailingSlash)
            $comb = if ($TrailingSlash) { "$Label\$ItemName\" } else { "$Label\$ItemName" }
            if ($comb.Contains(' ')) { return "`"$comb`"" }
            return $comb
        }

        if ($RawToken -notmatch '[\\/:]') {
            $cleanPrefix = $RawToken.TrimStart('"', "'")
            foreach ($wsEntry in $WorkspaceDirs) {
                $wsPath = $wsEntry.Path
                $wsLabel = $wsEntry.Label
                if (-not $wsPath -or -not (Test-Path -LiteralPath $wsPath -PathType Container)) { continue }
                try {
                    if ($IncludeFiles -and $FilePattern) {
                        $patterns = $FilePattern -split ';' | Where-Object { $_ }
                        $files = $patterns | ForEach-Object {
                            Get-ChildItem -LiteralPath $wsPath -Filter $_.Trim() -File -ErrorAction SilentlyContinue
                        } | Sort-Object Name -Unique
                        foreach ($f in $files) {
                            if ($f.Name -like "$cleanPrefix*") {
                                & $addUnique (& $formatWs $wsLabel $f.Name $false) $wsLabel
                            }
                        }
                    }
                    Get-ChildItem -LiteralPath $wsPath -Directory -ErrorAction SilentlyContinue |
                        Sort-Object Name |
                        ForEach-Object {
                            if ($_.Name.StartsWith('.')) { return }
                            if ($_.Name -like "$cleanPrefix*") {
                                & $addUnique (& $formatWs $wsLabel $_.Name $IncludeFiles) $wsLabel
                            }
                        }
                } catch {}
            }
        }

        & $addLocalPathSuggestions $FilePattern $FileTip $RawToken $IncludeFiles $addUnique
    }

    if ($activeIdx -eq 0) {
        & $addCommandList $prefix $true
    } else {
        $cmd = & $resolveCmd $tokens[0]
        if ($activeIdx -eq 1) {
            switch ($cmd) {
                '/install' {
                    $adbWs = Get-McAdbWorkspaceDirs
                    $apkWs = Get-McApkWorkspaceDirs
                    & $addWorkspaceAndLocalPathSuggestions '*.apk' 'File APK' $prefix $true @(
                        @{ Path = $adbWs.InstallDir; Label = 'ADB\Install' },
                        @{ Path = $apkWs.OutputDir;  Label = 'APK Modding\Output APK' },
                        @{ Path = $apkWs.InputDir;   Label = 'APK Modding\Input APK' }
                    )
                }
                '/sideload' {
                    $adbWs = Get-McAdbWorkspaceDirs
                    & $addWorkspaceAndLocalPathSuggestions '*.zip' 'Paket Flashable ZIP' $prefix $true @(
                        @{ Path = $adbWs.SideloadDir; Label = 'ADB\Sideload' }
                    )
                }
                '/cd' {
                    & $addLocalPathSuggestions $null 'Folder' $prefix $false
                }
                '/help' {
                    $totalPages = [math]::Ceiling($script:McHelpData.Count / 6)
                    $helpPool = @('all') + @(1..$totalPages | ForEach-Object { "$_" }) + @($script:McHelpData.Keys) + @($script:McHelpAliasMap.Keys)
                    foreach ($hp in $helpPool) {
                        if ($hp -like "$prefix*") {
                            $tip = if ($hp -eq 'all') { 'Tampilkan semua perintah per kategori' }
                                   elseif ($script:McHelpData.Contains($hp)) { $script:McHelpData[$hp].Desc }
                                   elseif ($script:McHelpAliasMap.ContainsKey($hp)) { "Alias untuk $($script:McHelpAliasMap[$hp])" }
                                   else { "Halaman bantuan $hp" }
                            & $addItem $hp $tip
                        }
                    }
                }
                default {
                    if ($script:McHelpData.Contains($cmd)) {
                        $subs = $script:McHelpData[$cmd].Subs
                        foreach ($sk in $subs.Keys) {
                            $wordKey = ($sk -split '\s+')[0]
                            if ($wordKey.StartsWith('<') -or $wordKey.StartsWith('[')) { continue }
                            if ($wordKey -like "$prefix*") {
                                & $addItem $wordKey $subs[$sk]
                            }
                        }
                    }
                }
            }
        } elseif ($activeIdx -eq 2) {
            $arg1 = $tokens[1].ToLower()
            switch ($cmd) {
                '/execute' {
                    if ('run' -like "$prefix*") { & $addItem 'run' 'Jalankan perintah pada target' }
                }
                '/gamerule' {
                    $vals = switch ($arg1) {
                        'anim'     { @('0', '0.5', '1', '1.5', '2') }
                        'airplane' { @('on', 'off', 'true', 'false') }
                        'wifi'     { @('enable', 'disable', 'on', 'off') }
                        'data'     { @('enable', 'disable', 'on', 'off') }
                        default    { @() }
                    }
                    foreach ($v in $vals) {
                        if ($v -like "$prefix*") { & $addItem $v "Set $arg1 = $v" }
                    }
                }
                '/app' {
                    if ($arg1 -in @('install', 'downgrade', 'multi')) {
                        $adbWs = Get-McAdbWorkspaceDirs
                        $apkWs = Get-McApkWorkspaceDirs
                        & $addWorkspaceAndLocalPathSuggestions '*.apk' 'File APK' $prefix $true @(
                            @{ Path = $adbWs.InstallDir; Label = 'ADB\Install' },
                            @{ Path = $apkWs.OutputDir;  Label = 'APK Modding\Output APK' },
                            @{ Path = $apkWs.InputDir;   Label = 'APK Modding\Input APK' }
                        )
                    } elseif ($arg1 -eq 'list') {
                        foreach ($sc in @('all', '3rd', 'system')) {
                            if ($sc -like "$prefix*") { & $addItem $sc "Filter paket: $sc" }
                        }
                    } elseif ($arg1 -eq 'kill') {
                        if ('@a' -like "$prefix*") { & $addItem '@a' 'Hentikan semua proses latar belakang' }
                    }
                }
                '/file' {
                    if ($arg1 -eq 'push') {
                        $adbWs = Get-McAdbWorkspaceDirs
                        & $addWorkspaceAndLocalPathSuggestions '*' 'File lokal' $prefix $true @(
                            @{ Path = $adbWs.PushDir; Label = 'ADB\Push' }
                        )
                    }
                }
                '/input' {
                    if ($arg1 -eq 'key') {
                        $keyHints = [ordered]@{
                            home = 'Keyevent 3 (Home)'; back = 'Keyevent 4 (Back)'; power = 'Keyevent 26 (Power)'
                            volup = 'Keyevent 24 (Volume Up)'; voldown = 'Keyevent 25 (Volume Down)'
                            enter = 'Keyevent 66 (Enter)'; menu = 'Keyevent 82 (Menu)'
                        }
                        foreach ($kh in $keyHints.Keys) {
                            if ($kh -like "$prefix*") { & $addItem $kh $keyHints[$kh] }
                        }
                    }
                }
                '/twrp' {
                    if ($arg1 -eq 'wipe') {
                        $wipeHints = [ordered]@{ both = 'Wipe cache dan dalvik'; cache = 'Wipe cache saja'; dalvik = 'Wipe dalvik saja' }
                        foreach ($wh in $wipeHints.Keys) {
                            if ($wh -like "$prefix*") { & $addItem $wh $wipeHints[$wh] }
                        }
                    }
                }
                '/apkeditor' {
                    $apkWs = Get-McApkWorkspaceDirs
                    if ($arg1 -in @('d', 'p', 'x', 'info')) {
                        & $addWorkspaceAndLocalPathSuggestions '*.apk' 'File APK' $prefix $true @(@{ Path = $apkWs.InputDir; Label = 'APK Modding\Input APK' })
                    } elseif ($arg1 -eq 'm') {
                        & $addWorkspaceAndLocalPathSuggestions '*.xapk;*.apkm;*.apks;*.zip;*.apk' 'Split APK / Archive' $prefix $true @(@{ Path = $apkWs.InputDir; Label = 'APK Modding\Input APK' })
                    } elseif ($arg1 -eq 'b') {
                        & $addWorkspaceAndLocalPathSuggestions $null 'Folder Project' $prefix $false @(@{ Path = $apkWs.DecompiledDir; Label = 'APK Modding\Decompiled APK' })
                    }
                }
                '/apktool' {
                    $apkWs = Get-McApkWorkspaceDirs
                    if ($arg1 -in @('d', 'if')) {
                        & $addWorkspaceAndLocalPathSuggestions '*.apk' 'File APK' $prefix $true @(@{ Path = $apkWs.InputDir; Label = 'APK Modding\Input APK' })
                    } elseif ($arg1 -eq 'b') {
                        & $addWorkspaceAndLocalPathSuggestions $null 'Folder Project' $prefix $false @(@{ Path = $apkWs.DecompiledDir; Label = 'APK Modding\Decompiled APK' })
                    }
                }
                '/apksigner' {
                    $apkWs = Get-McApkWorkspaceDirs
                    if ($arg1 -in @('sign', 'verify')) {
                        & $addWorkspaceAndLocalPathSuggestions '*.apk' 'File APK / Folder' $prefix $true @(
                            @{ Path = $apkWs.OutputDir; Label = 'APK Modding\Output APK' },
                            @{ Path = $apkWs.InputDir;  Label = 'APK Modding\Input APK' }
                        )
                    }
                }
            }
        } elseif ($activeIdx -eq 3) {
            $cmd0 = & $resolveCmd $tokens[0]
            if ($cmd0 -eq '/execute' -and $tokens[2] -eq 'run') {
                & $addCommandList $prefix $false
            }
        }
    }

    $ghostHint = ''
    if ($activeIdx -eq 0) {
        $resolved0 = & $resolveCmd $prefix
        if ($script:McHelpData.Contains($resolved0) -and $prefix.ToLower() -eq $resolved0) {
            $usage = $script:McHelpData[$resolved0].Usage
            if ($usage.Length -gt $prefix.Length) {
                $ghostHint = $usage.Substring($prefix.Length)
            }
        } elseif ($items.Count -gt 0 -and $items[0].Insert.StartsWith($prefix, [System.StringComparison]::OrdinalIgnoreCase)) {
            $ghostHint = $items[0].Insert.Substring($prefix.Length)
        }
    } elseif ($items.Count -gt 0 -and $items[0].Insert.StartsWith($prefix, [System.StringComparison]::OrdinalIgnoreCase)) {
        $ghostHint = $items[0].Insert.Substring($prefix.Length)
    }

    return [pscustomobject]@{
        Items       = @($items.ToArray())
        GhostHint   = $ghostHint
        TokenStart  = $tokenStart
        TokenLength = $tokenLen
    }
}

function script:Apply-McSuggestion {
    param([string]$Buffer, [int]$TokenStart, [int]$TokenLength, [string]$Insert)
    $before = if ($TokenStart -gt 0) { $Buffer.Substring(0, $TokenStart) } else { '' }
    $afterIdx = $TokenStart + $TokenLength
    $after = if ($afterIdx -lt $Buffer.Length) { $Buffer.Substring($afterIdx) } else { '' }
    $isFolder = ($Insert -match '[\\/]$')
    $suffix = if ([string]::IsNullOrEmpty($after) -and -not $isFolder -and -not ($Insert -match '\.(apk|zip|xapk|apkm|apks)$')) { ' ' } else { '' }
    return "$before$Insert$suffix$after"
}

function script:Invoke-McChatLine {
    param([string]$Line)
    $outLines = New-Object System.Collections.Generic.List[object]
    $trimmed = if ($Line) { $Line.Trim() } else { '' }
    if (-not $trimmed) {
        return [pscustomobject]@{ Action = 'None'; Lines = @() }
    }

    $ts = Get-Date -Format 'HH:mm:ss'
    $user = if ($env:USERNAME) { $env:USERNAME } else { 'Player' }

    if (-not $trimmed.StartsWith('/')) {
        $outLines.Add([pscustomobject]@{
            Segments = @(
                [pscustomobject]@{ Text = "[$ts] "; Color = 'DarkGray' }
                [pscustomobject]@{ Text = "<$user> "; Color = 'Green' }
                [pscustomobject]@{ Text = $trimmed; Color = 'White' }
            )
        })
        return [pscustomobject]@{ Action = 'Lines'; Lines = @($outLines.ToArray()) }
    }

    $tokens = @(Split-McCommandLine $trimmed)
    if ($tokens.Count -eq 0) {
        return [pscustomobject]@{ Action = 'None'; Lines = @() }
    }

    $cmdName = $tokens[0].ToLower()
    if ($cmdName -eq '/exit') {
        return [pscustomobject]@{ Action = 'Exit'; Lines = @() }
    }
    if ($cmdName -eq '/clear-chat') {
        return [pscustomobject]@{ Action = 'Clear'; Lines = @() }
    }

    $outLines.Add([pscustomobject]@{
        Segments = @(
            [pscustomobject]@{ Text = "[$ts] "; Color = 'DarkGray' }
            [pscustomobject]@{ Text = "<$user> "; Color = 'Cyan' }
            [pscustomobject]@{ Text = $trimmed; Color = 'DarkGray' }
        )
    })

    $cmdInfo = Get-Command -Name $cmdName -CommandType Function, Alias -ErrorAction SilentlyContinue
    if (-not $cmdInfo) {
        $outLines.Add([pscustomobject]@{ Segments = @([pscustomobject]@{ Text = "Unknown command '$cmdName'. Ketik '/help' untuk daftar perintah."; Color = 'Red' }) })
        $outLines.Add([pscustomobject]@{
            Segments = @(
                [pscustomobject]@{ Text = $trimmed; Color = 'DarkGray' }
                [pscustomobject]@{ Text = '<--[HERE]'; Color = 'Red' }
            )
        })
        return [pscustomobject]@{ Action = 'Lines'; Lines = @($outLines.ToArray()) }
    }

    [object[]]$cmdArgs = @()
    if ($tokens.Count -gt 1) {
        [object[]]$cmdArgs = @($tokens[1..($tokens.Count - 1)])
    }
    $currentSegs = New-Object System.Collections.Generic.List[object]
    $flushSegs = {
        if ($currentSegs.Count -gt 0) {
            $outLines.Add([pscustomobject]@{ Segments = @($currentSegs.ToArray()) })
            $currentSegs.Clear()
        }
    }

    $script:McInChatbox = $true
    try {
        $records = & $cmdName @cmdArgs *>&1
        foreach ($rec in $records) {
            if ($rec -is [System.Management.Automation.InformationRecord]) {
                $msg = $rec.MessageData
                if ($msg -is [System.Management.Automation.HostInformationMessage]) {
                    $col = if ($msg.ForegroundColor -is [System.ConsoleColor] -and [int]$msg.ForegroundColor -ge 0) {
                        $msg.ForegroundColor.ToString()
                    } else {
                        'Gray'
                    }
                    $textVal = if ($null -ne $msg.Message) { [string]$msg.Message } else { '' }
                    $currentSegs.Add([pscustomobject]@{ Text = $textVal; Color = $col })
                    if (-not $msg.NoNewLine) { & $flushSegs }
                } else {
                    & $flushSegs
                    $outLines.Add([pscustomobject]@{ Segments = @([pscustomobject]@{ Text = [string]$rec; Color = 'Gray' }) })
                }
            } elseif ($rec -is [System.Management.Automation.ErrorRecord]) {
                & $flushSegs
                $outLines.Add([pscustomobject]@{ Segments = @([pscustomobject]@{ Text = $rec.ToString(); Color = 'Red' }) })
            } elseif ($rec -is [System.Management.Automation.WarningRecord]) {
                & $flushSegs
                $outLines.Add([pscustomobject]@{ Segments = @([pscustomobject]@{ Text = $rec.Message; Color = 'Yellow' }) })
            } else {
                & $flushSegs
                $textLine = ($rec | Out-String).TrimEnd("`r", "`n")
                if ($textLine) {
                    foreach ($subLine in ($textLine -split "`r?`n")) {
                        $outLines.Add([pscustomobject]@{ Segments = @([pscustomobject]@{ Text = $subLine; Color = 'White' }) })
                    }
                }
            }
        }
        & $flushSegs
    } catch {
        & $flushSegs
        $outLines.Add([pscustomobject]@{ Segments = @([pscustomobject]@{ Text = "Error: $($_.Exception.Message)"; Color = 'Red' }) })
    } finally {
        $script:McInChatbox = $false
    }

    return [pscustomobject]@{ Action = 'Lines'; Lines = @($outLines.ToArray()) }
}

function script:Start-McChatTui {
    if ([Console]::IsInputRedirected -or [Console]::IsOutputRedirected) {
        Write-McLog "Mode TUI '/chat' memerlukan console interaktif. Jalankan langsung di terminal PowerShell atau gunakan '/chat gui'." 'Yellow'
        return
    }

    $chatLines = New-Object System.Collections.Generic.List[object]
    $chatLines.Add([pscustomobject]@{
        Segments = @(
            [pscustomobject]@{ Text = '[ADB] '; Color = 'Green' }
            [pscustomobject]@{ Text = "Selamat datang di Minecraft ADB Chatbox! Ketik '/' untuk saran perintah, "; Color = 'Gray' }
            [pscustomobject]@{ Text = 'Tab'; Color = 'Cyan' }
            [pscustomobject]@{ Text = ' autocomplete, '; Color = 'Gray' }
            [pscustomobject]@{ Text = 'Esc / /exit'; Color = 'Yellow' }
            [pscustomobject]@{ Text = ' untuk keluar.'; Color = 'Gray' }
        )
    })

    $history = New-Object System.Collections.Generic.List[string]
    $historyIdx = 0
    $scrollOffset = 0
    $buffer = ''
    $cursorPos = 0
    $selIdx = 0
    $isCycling = $false
    $cycleItems = @()
    $cycleStart = 0
    $cycleEnd = 0

    $writeClipped = {
        param([string]$Text, [int]$MaxLen, [System.ConsoleColor]$Color)
        if ($MaxLen -le 0 -or [string]::IsNullOrEmpty($Text)) { return 0 }
        $slice = if ($Text.Length -gt $MaxLen) { $Text.Substring(0, $MaxLen) } else { $Text }
        [Console]::ForegroundColor = $Color
        [Console]::Write($slice)
        return $slice.Length
    }

    Clear-Host
    try {
        while ($true) {
            $w = [math]::Max(45, [Console]::WindowWidth)
            $h = [math]::Max(14, [Console]::WindowHeight)
            $maxLineW = $w - 1

            $sug = Get-McSuggestions $buffer
            $sugItems = if ($isCycling -and $cycleItems.Count -gt 0) { @($cycleItems) } else { @($sug.Items) }
            if ($sugItems.Count -eq 0) { $selIdx = 0 }
            elseif ($selIdx -ge $sugItems.Count) { $selIdx = $sugItems.Count - 1 }
            elseif ($selIdx -lt 0) { $selIdx = 0 }

            $maxSugRows = [math]::Min(6, $sugItems.Count)
            if ($h -lt 16 -and $maxSugRows -gt 3) { $maxSugRows = 3 }
            $inputRows = 3
            $headerRows = 1
            $feedRows = [math]::Max(3, $h - $headerRows - $inputRows - $maxSugRows)

            [Console]::CursorVisible = $false

            # 1. Header
            [Console]::SetCursorPosition(0, 0)
            [Console]::BackgroundColor = [System.ConsoleColor]::DarkGreen
            [Console]::ForegroundColor = [System.ConsoleColor]::White
            $hdrText = ' MINECRAFT ADB CHATBOX | Tab/Shift+Tab: Cycle | Up/Dn: Saran/History | PgUp/PgDn: Scroll | Esc: Keluar '
            if ($hdrText.Length -gt $maxLineW) { $hdrText = $hdrText.Substring(0, $maxLineW) }
            [Console]::Write($hdrText.PadRight($maxLineW))
            [Console]::ResetColor()

            # 2. Chat Feed
            $totalLines = $chatLines.Count
            $maxScroll = [math]::Max(0, $totalLines - $feedRows)
            if ($scrollOffset -gt $maxScroll) { $scrollOffset = $maxScroll }
            $endIdx = $totalLines - 1 - $scrollOffset
            $startIdx = $endIdx - $feedRows + 1

            for ($r = 0; $r -lt $feedRows; $r++) {
                [Console]::SetCursorPosition(0, $headerRows + $r)
                $lineIdx = $startIdx + $r
                $used = 0
                if ($lineIdx -ge 0 -and $lineIdx -lt $totalLines) {
                    foreach ($seg in $chatLines[$lineIdx].Segments) {
                        if ($used -ge $maxLineW) { break }
                        $fg = [System.ConsoleColor]::Gray
                        try { $fg = [System.ConsoleColor]::$($seg.Color) } catch {}
                        $used += (& $writeClipped $seg.Text ($maxLineW - $used) $fg)
                    }
                }
                if ($used -lt $maxLineW) {
                    [Console]::ResetColor()
                    [Console]::Write((' ' * ($maxLineW - $used)))
                }
            }

            # 3. Suggestion Popup (di atas kotak input)
            $sugStartRow = $headerRows + $feedRows
            if ($maxSugRows -gt 0) {
                $winStart = 0
                if ($selIdx -ge $maxSugRows) { $winStart = $selIdx - $maxSugRows + 1 }
                for ($sr = 0; $sr -lt $maxSugRows; $sr++) {
                    [Console]::SetCursorPosition(0, $sugStartRow + $sr)
                    $item = $sugItems[$winStart + $sr]
                    $isSel = (($winStart + $sr) -eq $selIdx)
                    [Console]::BackgroundColor = if ($isSel) { [System.ConsoleColor]::DarkCyan } else { [System.ConsoleColor]::DarkGray }
                    [Console]::ForegroundColor = if ($isSel) { [System.ConsoleColor]::Yellow } else { [System.ConsoleColor]::White }
                    $leftText = " $($item.Label)"
                    $tipSpace = $maxLineW - $leftText.Length - 2
                    $rightText = if ($tipSpace -gt 6 -and $item.Tip) {
                        $t = $item.Tip
                        if ($t.Length -gt $tipSpace) { $t = $t.Substring(0, $tipSpace - 3) + '...' }
                        "  $t"
                    } else { '' }
                    $rowStr = "$leftText$rightText"
                    if ($rowStr.Length -gt $maxLineW) { $rowStr = $rowStr.Substring(0, $maxLineW) }
                    [Console]::Write($rowStr.PadRight($maxLineW))
                    [Console]::ResetColor()
                }
            }

            # 4. Input Box (3 baris bawah)
            $boxTop = $sugStartRow + $maxSugRows
            $innerW = [math]::Max(10, $maxLineW - 4)
            $topTitle = '+-- Chat / Command (ketik /clear-chat atau /exit) '
            $topBorder = ($topTitle + ('-' * [math]::Max(0, $maxLineW - $topTitle.Length - 1)) + '+')
            if ($topBorder.Length -gt $maxLineW) { $topBorder = $topBorder.Substring(0, $maxLineW) }

            [Console]::SetCursorPosition(0, $boxTop)
            [Console]::ForegroundColor = [System.ConsoleColor]::DarkGray
            [Console]::Write($topBorder)

            [Console]::SetCursorPosition(0, $boxTop + 1)
            [Console]::ForegroundColor = [System.ConsoleColor]::DarkGray
            [Console]::Write('| ')
            [Console]::ForegroundColor = [System.ConsoleColor]::Green
            [Console]::Write('> ')

            # Hitung slice horizontal agar kursor selalu terlihat
            $inputSpace = [math]::Max(6, $maxLineW - 6)
            $viewStart = 0
            if ($cursorPos -gt $inputSpace - 1) {
                $viewStart = $cursorPos - $inputSpace + 1
            }
            $visBuf = if ($buffer.Length -gt $viewStart) { $buffer.Substring($viewStart) } else { '' }
            if ($visBuf.Length -gt $inputSpace) { $visBuf = $visBuf.Substring(0, $inputSpace) }
            [Console]::ForegroundColor = [System.ConsoleColor]::White
            [Console]::Write($visBuf)

            $remSpace = $inputSpace - $visBuf.Length
            $hintRendered = 0
            if ($remSpace -gt 0 -and $sug.GhostHint -and $cursorPos -eq $buffer.Length) {
                $gh = if ($sug.GhostHint.Length -gt $remSpace) { $sug.GhostHint.Substring(0, $remSpace) } else { $sug.GhostHint }
                [Console]::ForegroundColor = [System.ConsoleColor]::DarkGray
                [Console]::Write($gh)
                $hintRendered = $gh.Length
            }
            $padAfter = [math]::Max(0, $inputSpace - $visBuf.Length - $hintRendered)
            if ($padAfter -gt 0) { [Console]::Write((' ' * $padAfter)) }
            [Console]::ForegroundColor = [System.ConsoleColor]::DarkGray
            [Console]::Write(' |')

            [Console]::SetCursorPosition(0, $boxTop + 2)
            $botBorder = '+' + ('-' * [math]::Max(0, $maxLineW - 2)) + '+'
            if ($botBorder.Length -gt $maxLineW) { $botBorder = $botBorder.Substring(0, $maxLineW) }
            [Console]::Write($botBorder)
            [Console]::ResetColor()

            $cursorX = [math]::Min($maxLineW - 3, 4 + ($cursorPos - $viewStart))
            [Console]::SetCursorPosition($cursorX, $boxTop + 1)
            [Console]::CursorVisible = $true

            # 5. Baca tombol keyboard
            $key = [Console]::ReadKey($true)
            $isShift = (($key.Modifiers -band [System.ConsoleModifiers]::Shift) -ne 0)
            switch ($key.Key) {
                'Escape' {
                    $isCycling = $false
                    if ($buffer.Length -gt 0) {
                        $buffer = ''
                        $cursorPos = 0
                        $selIdx = 0
                    } else {
                        return
                    }
                }
                'Enter' {
                    $isCycling = $false
                    $lineToRun = $buffer
                    $buffer = ''
                    $cursorPos = 0
                    $selIdx = 0
                    $scrollOffset = 0
                    if (-not [string]::IsNullOrWhiteSpace($lineToRun)) {
                        if ($history.Count -eq 0 -or $history[$history.Count - 1] -ne $lineToRun) {
                            $history.Add($lineToRun)
                        }
                        $historyIdx = $history.Count
                        $res = Invoke-McChatLine $lineToRun
                        if ($res.Action -eq 'Exit') { return }
                        if ($res.Action -eq 'Clear') { $chatLines.Clear() }
                        else {
                            foreach ($ln in $res.Lines) { $chatLines.Add($ln) }
                        }
                    }
                }
                'Tab' {
                    if ($isCycling -and $cycleItems.Count -gt 0) {
                        $selIdx = if ($isShift) {
                            if ($selIdx -le 0) { $cycleItems.Count - 1 } else { $selIdx - 1 }
                        } else {
                            ($selIdx + 1) % $cycleItems.Count
                        }
                        $chosen = $cycleItems[$selIdx].Insert
                        $before = if ($cycleStart -gt 0) { $buffer.Substring(0, $cycleStart) } else { '' }
                        $after = if ($cycleEnd -lt $buffer.Length) { $buffer.Substring($cycleEnd) } else { '' }
                        $buffer = "$before$chosen$after"
                        $cycleEnd = $cycleStart + $chosen.Length
                        $cursorPos = $cycleEnd
                    } elseif ($sugItems.Count -eq 1) {
                        $chosen = $sugItems[0].Insert
                        $buffer = Apply-McSuggestion $buffer $sug.TokenStart $sug.TokenLength $chosen
                        $cursorPos = $buffer.Length
                        $selIdx = 0
                        $isCycling = $false
                    } elseif ($sugItems.Count -gt 1) {
                        $isCycling = $true
                        $cycleItems = @($sugItems)
                        if ($isShift -and $selIdx -eq 0) { $selIdx = $cycleItems.Count - 1 }
                        $chosen = $cycleItems[$selIdx].Insert
                        $tokStart = $sug.TokenStart
                        $tokEnd = $tokStart + $sug.TokenLength
                        $before = if ($tokStart -gt 0) { $buffer.Substring(0, $tokStart) } else { '' }
                        $after = if ($tokEnd -lt $buffer.Length) { $buffer.Substring($tokEnd) } else { '' }
                        $buffer = "$before$chosen$after"
                        $cycleStart = $tokStart
                        $cycleEnd = $tokStart + $chosen.Length
                        $cursorPos = $cycleEnd
                    }
                }
                'UpArrow' {
                    if ($sugItems.Count -gt 0) {
                        $selIdx = if ($selIdx -le 0) { $sugItems.Count - 1 } else { $selIdx - 1 }
                        if ($isCycling) {
                            $chosen = $cycleItems[$selIdx].Insert
                            $before = if ($cycleStart -gt 0) { $buffer.Substring(0, $cycleStart) } else { '' }
                            $after = if ($cycleEnd -lt $buffer.Length) { $buffer.Substring($cycleEnd) } else { '' }
                            $buffer = "$before$chosen$after"
                            $cycleEnd = $cycleStart + $chosen.Length
                            $cursorPos = $cycleEnd
                        }
                    } elseif ($history.Count -gt 0) {
                        $isCycling = $false
                        if ($historyIdx -gt 0) { $historyIdx-- }
                        $buffer = $history[$historyIdx]
                        $cursorPos = $buffer.Length
                    }
                }
                'DownArrow' {
                    if ($sugItems.Count -gt 0) {
                        $selIdx = ($selIdx + 1) % $sugItems.Count
                        if ($isCycling) {
                            $chosen = $cycleItems[$selIdx].Insert
                            $before = if ($cycleStart -gt 0) { $buffer.Substring(0, $cycleStart) } else { '' }
                            $after = if ($cycleEnd -lt $buffer.Length) { $buffer.Substring($cycleEnd) } else { '' }
                            $buffer = "$before$chosen$after"
                            $cycleEnd = $cycleStart + $chosen.Length
                            $cursorPos = $cycleEnd
                        }
                    } elseif ($history.Count -gt 0) {
                        $isCycling = $false
                        if ($historyIdx -lt $history.Count - 1) {
                            $historyIdx++
                            $buffer = $history[$historyIdx]
                        } else {
                            $historyIdx = $history.Count
                            $buffer = ''
                        }
                        $cursorPos = $buffer.Length
                    }
                }
                'PageUp'   { $scrollOffset = [math]::Min($maxScroll, $scrollOffset + 5) }
                'PageDown' { $scrollOffset = [math]::Max(0, $scrollOffset - 5) }
                'LeftArrow'  { $isCycling = $false; if ($cursorPos -gt 0) { $cursorPos-- } }
                'RightArrow' { $isCycling = $false; if ($cursorPos -lt $buffer.Length) { $cursorPos++ } }
                'Home' { $isCycling = $false; $cursorPos = 0 }
                'End'  { $isCycling = $false; $cursorPos = $buffer.Length }
                'Backspace' {
                    $isCycling = $false
                    if ($cursorPos -gt 0) {
                        $buffer = $buffer.Remove($cursorPos - 1, 1)
                        $cursorPos--
                        $selIdx = 0
                    }
                }
                'Delete' {
                    $isCycling = $false
                    if ($cursorPos -lt $buffer.Length) {
                        $buffer = $buffer.Remove($cursorPos, 1)
                        $selIdx = 0
                    }
                }
                default {
                    if ($key.KeyChar -ge [char]32) {
                        $isCycling = $false
                        $buffer = $buffer.Insert($cursorPos, $key.KeyChar)
                        $cursorPos++
                        $selIdx = 0
                    }
                }
            }
        }
    } finally {
        [Console]::CursorVisible = $true
        [Console]::ResetColor()
        Clear-Host
    }
}

function script:New-McChatGuiWindow {
    Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase

    [xml]$xaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Minecraft ADB Chatbox"
        Width="780" Height="460" MinWidth="520" MinHeight="320"
        WindowStyle="None" AllowsTransparency="True" Background="Transparent"
        Topmost="True" WindowStartupLocation="CenterScreen" ResizeMode="CanResizeWithGrip">
    <Border Background="#D9101010" BorderBrush="#555555" BorderThickness="2" CornerRadius="0">
        <Grid>
            <Grid.RowDefinitions>
                <RowDefinition Height="34"/>
                <RowDefinition Height="*"/>
                <RowDefinition Height="Auto"/>
                <RowDefinition Height="40"/>
            </Grid.RowDefinitions>

            <!-- Header -->
            <Border x:Name="HeaderBar" Grid.Row="0" Background="#E61B1B1B" BorderBrush="#333333" BorderThickness="0,0,0,1">
                <Grid Margin="10,0,8,0">
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="Auto"/>
                        <ColumnDefinition Width="*"/>
                        <ColumnDefinition Width="Auto"/>
                    </Grid.ColumnDefinitions>
                    <StackPanel Grid.Column="0" Orientation="Horizontal" VerticalAlignment="Center">
                        <Border Width="12" Height="12" Background="#55FF55" Margin="0,0,8,0"/>
                        <TextBlock Text="MINECRAFT ADB CHATBOX" Foreground="#FFFFFF" FontFamily="Consolas" FontWeight="Bold" FontSize="13" VerticalAlignment="Center"/>
                    </StackPanel>
                    <StackPanel Grid.Column="2" Orientation="Horizontal" VerticalAlignment="Center">
                        <Button x:Name="PinBtn" Content="PIN: ON" Background="#2A2A2A" Foreground="#55FFFF" BorderBrush="#555555" BorderThickness="1" FontFamily="Consolas" FontSize="11" Padding="8,3" Margin="0,0,6,0" Cursor="Hand"/>
                        <Button x:Name="ClearBtn" Content="CLEAR" Background="#2A2A2A" Foreground="#FFFF55" BorderBrush="#555555" BorderThickness="1" FontFamily="Consolas" FontSize="11" Padding="8,3" Margin="0,0,6,0" Cursor="Hand"/>
                        <Button x:Name="CloseBtn" Content="X" Background="#3A1818" Foreground="#FF5555" BorderBrush="#773333" BorderThickness="1" FontFamily="Consolas" FontWeight="Bold" FontSize="11" Padding="9,3" Cursor="Hand"/>
                    </StackPanel>
                </Grid>
            </Border>

            <!-- Chat Log (bottom-up seperti Minecraft) -->
            <ScrollViewer x:Name="ChatScroll" Grid.Row="1"
                          VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled">
                <RichTextBox x:Name="ChatLog" IsReadOnly="True" IsDocumentEnabled="True"
                             VerticalAlignment="Bottom"
                             Background="Transparent" BorderThickness="0" Foreground="#FFFFFF"
                             FontFamily="Consolas" FontSize="13" Padding="10,8"
                             VerticalScrollBarVisibility="Disabled" HorizontalScrollBarVisibility="Disabled"/>
            </ScrollViewer>

            <!-- Floating Brigadier Suggestion Box -->
            <Border x:Name="SuggestBox" Grid.Row="2" Visibility="Collapsed" Background="#F2080808"
                    BorderBrush="#3C3C3C" BorderThickness="1" Margin="8,0,8,4">
                <ListBox x:Name="SuggestList" MaxHeight="145" Background="Transparent" BorderThickness="0"
                         ScrollViewer.HorizontalScrollBarVisibility="Disabled">
                    <ListBox.ItemContainerStyle>
                        <Style TargetType="ListBoxItem">
                            <Setter Property="Padding" Value="6,3"/>
                            <Setter Property="Background" Value="Transparent"/>
                            <Setter Property="BorderThickness" Value="0"/>
                            <Style.Triggers>
                                <Trigger Property="IsSelected" Value="True">
                                    <Setter Property="Background" Value="#1E4D5C"/>
                                </Trigger>
                            </Style.Triggers>
                        </Style>
                    </ListBox.ItemContainerStyle>
                    <ListBox.ItemTemplate>
                        <DataTemplate>
                            <Grid>
                                <Grid.ColumnDefinitions>
                                    <ColumnDefinition Width="Auto"/>
                                    <ColumnDefinition Width="*"/>
                                </Grid.ColumnDefinitions>
                                <TextBlock Grid.Column="0" Text="{Binding Label}" Foreground="#FFFF55" FontFamily="Consolas" FontSize="12" FontWeight="Bold" Margin="0,0,14,0"/>
                                <TextBlock Grid.Column="1" Text="{Binding Tip}" Foreground="#AAAAAA" FontFamily="Consolas" FontSize="11" TextTrimming="CharacterEllipsis"/>
                            </Grid>
                        </DataTemplate>
                    </ListBox.ItemTemplate>
                </ListBox>
            </Border>

            <!-- Chat Input Bar -->
            <Border Grid.Row="3" Background="#E6000000" BorderBrush="#777777" BorderThickness="1" Margin="8,0,8,8">
                <Grid VerticalAlignment="Center" Margin="8,0,8,0">
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="Auto"/>
                        <ColumnDefinition Width="*"/>
                    </Grid.ColumnDefinitions>
                    <TextBlock Grid.Column="0" Text="&gt; " Foreground="#55FF55" FontFamily="Consolas" FontSize="14" FontWeight="Bold" VerticalAlignment="Center"/>
                    <Grid Grid.Column="1" VerticalAlignment="Center">
                        <TextBlock x:Name="GhostText" Foreground="#666666" FontFamily="Consolas" FontSize="14" VerticalAlignment="Center" IsHitTestVisible="False"/>
                        <TextBox x:Name="ChatInput" Background="Transparent" BorderThickness="0" Foreground="#FFFFFF"
                                 CaretBrush="#55FF55" FontFamily="Consolas" FontSize="14" VerticalAlignment="Center"/>
                    </Grid>
                </Grid>
            </Border>
        </Grid>
    </Border>
</Window>
"@

    $reader = New-Object System.Xml.XmlNodeReader $xaml
    $window = [Windows.Markup.XamlReader]::Load($reader)

    $headerBar   = $window.FindName('HeaderBar')
    $pinBtn      = $window.FindName('PinBtn')
    $clearBtn    = $window.FindName('ClearBtn')
    $closeBtn    = $window.FindName('CloseBtn')
    $chatScroll  = $window.FindName('ChatScroll')
    $chatLog     = $window.FindName('ChatLog')
    $suggestBox  = $window.FindName('SuggestBox')
    $suggestList = $window.FindName('SuggestList')
    $ghostText   = $window.FindName('GhostText')
    $chatInput   = $window.FindName('ChatInput')

    $chatLog.Add_PreviewMouseWheel({
        param($s, $e)
        $chatScroll.ScrollToVerticalOffset($chatScroll.VerticalOffset - $e.Delta)
        $e.Handled = $true
    })

    $colorMap = @{
        Green = '#55FF55'; DarkGreen = '#00AA00'; Yellow = '#FFFF55'
        Cyan = '#55FFFF'; DarkCyan = '#00AAAA'; Red = '#FF5555'
        DarkRed = '#AA0000'; Magenta = '#FF55FF'; Gray = '#AAAAAA'
        DarkGray = '#666666'; White = '#FFFFFF'
    }
    $brushConverter = New-Object System.Windows.Media.BrushConverter

    $appendChatLines = {
        param([object[]]$Lines)
        foreach ($ln in $Lines) {
            $para = New-Object System.Windows.Documents.Paragraph
            $para.Margin = New-Object System.Windows.Thickness(0, 1, 0, 1)
            foreach ($seg in $ln.Segments) {
                $run = New-Object System.Windows.Documents.Run($seg.Text)
                $hex = if ($colorMap.ContainsKey($seg.Color)) { $colorMap[$seg.Color] } else { '#FFFFFF' }
                $run.Foreground = $brushConverter.ConvertFromString($hex)
                $para.Inlines.Add($run)
            }
            $chatLog.Document.Blocks.Add($para)
        }
        $chatScroll.ScrollToEnd()
    }

    $chatLog.Document.Blocks.Clear()
    & $appendChatLines @([pscustomobject]@{
        Segments = @(
            [pscustomobject]@{ Text = '[ADB] '; Color = 'Green' }
            [pscustomobject]@{ Text = "Minecraft ADB Chatbox (HUD Mode) siap! Ketik '/' untuk perintah, "; Color = 'Gray' }
            [pscustomobject]@{ Text = 'Tab'; Color = 'Cyan' }
            [pscustomobject]@{ Text = ' autocomplete, '; Color = 'Gray' }
            [pscustomobject]@{ Text = 'Esc'; Color = 'Yellow' }
            [pscustomobject]@{ Text = ' untuk bersihkan/tutup.'; Color = 'Gray' }
        )
    })

    $state = [pscustomobject]@{
        History            = (New-Object System.Collections.Generic.List[string])
        HistoryIdx         = 0
        LastSug            = (Get-McSuggestions '')
        IsProgrammaticEdit = $false
        IsCycling          = $false
        CycleItems         = @()
        CycleIndex         = 0
        CycleStart         = 0
        CycleEnd           = 0
    }

    $updateGhost = {
        $buf = $chatInput.Text
        if ($chatInput.CaretIndex -ne $buf.Length) { $ghostText.Text = ''; return }
        if ($state.IsCycling -and $state.CycleItems.Count -gt 0) {
            $act = $state.CycleItems[$state.CycleIndex]
            $key = $act.Insert.ToLower()
            if ($script:McHelpAliasMap.ContainsKey($key)) { $key = $script:McHelpAliasMap[$key] }
            if ($state.CycleStart -eq 0 -and $script:McHelpData.Contains($key)) {
                $u = $script:McHelpData[$key].Usage
                if ($u.StartsWith($act.Insert, [System.StringComparison]::OrdinalIgnoreCase) -and $u.Length -gt $act.Insert.Length) {
                    $ghostText.Text = "$buf$($u.Substring($act.Insert.Length))"
                    return
                }
            }
            $ghostText.Text = ''
            return
        }
        $sel = $suggestList.SelectedItem
        if ($suggestBox.Visibility -eq 'Visible' -and $sel -and $state.LastSug) {
            $st = $state.LastSug.TokenStart
            $ln = $state.LastSug.TokenLength
            $pref = if ($st -ge 0 -and ($st + $ln) -le $buf.Length) { $buf.Substring($st, $ln) } else { '' }
            if ($sel.Insert.StartsWith($pref, [System.StringComparison]::OrdinalIgnoreCase) -and $sel.Insert.Length -gt $pref.Length) {
                $ghostText.Text = "$buf$($sel.Insert.Substring($pref.Length))"
                return
            }
        }
        $ghostText.Text = if ($state.LastSug.GhostHint) { "$buf$($state.LastSug.GhostHint)" } else { '' }
    }

    $refreshSuggestions = {
        $buf = $chatInput.Text
        $sug = Get-McSuggestions $buf
        $state.LastSug = $sug
        if ($sug.Items.Count -gt 0) {
            $suggestList.ItemsSource = $sug.Items
            $suggestList.SelectedIndex = 0
            $suggestBox.Visibility = 'Visible'
        } else {
            $suggestList.ItemsSource = $null
            $suggestBox.Visibility = 'Collapsed'
        }
        & $updateGhost
    }

    $setGuiInput = {
        param([string]$Txt, [int]$Caret)
        $state.IsProgrammaticEdit = $true
        try {
            $chatInput.Text = $Txt
            $chatInput.CaretIndex = [math]::Max(0, [math]::Min($Caret, $Txt.Length))
        } finally {
            $state.IsProgrammaticEdit = $false
        }
    }

    $completeSelected = {
        $item = $suggestList.SelectedItem
        if ($item -and $state.LastSug) {
            $state.IsCycling = $false
            $newText = Apply-McSuggestion $chatInput.Text $state.LastSug.TokenStart $state.LastSug.TokenLength $item.Insert
            $chatInput.Text = $newText
            $chatInput.CaretIndex = $newText.Length
            $chatInput.Focus()
        }
    }

    $headerBar.Add_MouseLeftButtonDown({ $window.DragMove() })
    $closeBtn.Add_Click({ $window.Close() })
    $clearBtn.Add_Click({ $chatLog.Document.Blocks.Clear(); $chatInput.Focus() })
    $pinBtn.Add_Click({
        $window.Topmost = -not $window.Topmost
        $pinBtn.Content = if ($window.Topmost) { 'PIN: ON' } else { 'PIN: OFF' }
        $chatInput.Focus()
    })

    $chatInput.Add_TextChanged({
        if ($state.IsProgrammaticEdit) { return }
        $state.IsCycling = $false
        & $refreshSuggestions
    })
    $suggestList.Add_MouseLeftButtonUp({ & $completeSelected })

    $chatInput.Add_PreviewKeyDown({
        param($s, $e)
        $isShift = (([System.Windows.Input.Keyboard]::Modifiers -band [System.Windows.Input.ModifierKeys]::Shift) -ne 0)
        switch ($e.Key) {
            'Tab' {
                if ($state.IsCycling -and $state.CycleItems.Count -gt 0) {
                    $state.CycleIndex = if ($isShift) {
                        if ($state.CycleIndex -le 0) { $state.CycleItems.Count - 1 } else { $state.CycleIndex - 1 }
                    } else {
                        ($state.CycleIndex + 1) % $state.CycleItems.Count
                    }
                    $chosen = $state.CycleItems[$state.CycleIndex]
                    $buf = $chatInput.Text
                    $before = if ($state.CycleStart -gt 0) { $buf.Substring(0, $state.CycleStart) } else { '' }
                    $after = if ($state.CycleEnd -lt $buf.Length) { $buf.Substring($state.CycleEnd) } else { '' }
                    $newTxt = "$before$($chosen.Insert)$after"
                    $state.CycleEnd = $state.CycleStart + $chosen.Insert.Length
                    & $setGuiInput $newTxt $state.CycleEnd
                    $suggestList.SelectedIndex = $state.CycleIndex
                    $suggestList.ScrollIntoView($chosen)
                    & $updateGhost
                    $e.Handled = $true
                } elseif ($suggestBox.Visibility -eq 'Visible' -and $suggestList.Items.Count -gt 0) {
                    if ($state.LastSug.Items.Count -eq 1) {
                        & $completeSelected
                    } else {
                        $state.IsCycling = $true
                        $state.CycleItems = @($state.LastSug.Items)
                        $curSel = if ($suggestList.SelectedIndex -ge 0) { $suggestList.SelectedIndex } else { 0 }
                        $state.CycleIndex = if ($isShift -and $curSel -eq 0) { $state.CycleItems.Count - 1 } else { $curSel }
                        $chosen = $state.CycleItems[$state.CycleIndex]
                        $buf = $chatInput.Text
                        $st = $state.LastSug.TokenStart
                        $en = $st + $state.LastSug.TokenLength
                        $before = if ($st -gt 0) { $buf.Substring(0, $st) } else { '' }
                        $after = if ($en -lt $buf.Length) { $buf.Substring($en) } else { '' }
                        $newTxt = "$before$($chosen.Insert)$after"
                        $state.CycleStart = $st
                        $state.CycleEnd = $st + $chosen.Insert.Length
                        & $setGuiInput $newTxt $state.CycleEnd
                        $suggestList.SelectedIndex = $state.CycleIndex
                        $suggestList.ScrollIntoView($chosen)
                        & $updateGhost
                    }
                    $e.Handled = $true
                }
            }
            'Up' {
                if ($suggestBox.Visibility -eq 'Visible' -and $suggestList.Items.Count -gt 0) {
                    $idx = $suggestList.SelectedIndex
                    $nextIdx = if ($idx -le 0) { $suggestList.Items.Count - 1 } else { $idx - 1 }
                    $suggestList.SelectedIndex = $nextIdx
                    $suggestList.ScrollIntoView($suggestList.SelectedItem)
                    if ($state.IsCycling -and $nextIdx -lt $state.CycleItems.Count) {
                        $state.CycleIndex = $nextIdx
                        $chosen = $state.CycleItems[$nextIdx]
                        $buf = $chatInput.Text
                        $before = if ($state.CycleStart -gt 0) { $buf.Substring(0, $state.CycleStart) } else { '' }
                        $after = if ($state.CycleEnd -lt $buf.Length) { $buf.Substring($state.CycleEnd) } else { '' }
                        $newTxt = "$before$($chosen.Insert)$after"
                        $state.CycleEnd = $state.CycleStart + $chosen.Insert.Length
                        & $setGuiInput $newTxt $state.CycleEnd
                    }
                    & $updateGhost
                    $e.Handled = $true
                } elseif ($state.History.Count -gt 0) {
                    $state.IsCycling = $false
                    if ($state.HistoryIdx -gt 0) { $state.HistoryIdx-- }
                    $chatInput.Text = $state.History[$state.HistoryIdx]
                    $chatInput.CaretIndex = $chatInput.Text.Length
                    $e.Handled = $true
                }
            }
            'Down' {
                if ($suggestBox.Visibility -eq 'Visible' -and $suggestList.Items.Count -gt 0) {
                    $nextIdx = ($suggestList.SelectedIndex + 1) % $suggestList.Items.Count
                    $suggestList.SelectedIndex = $nextIdx
                    $suggestList.ScrollIntoView($suggestList.SelectedItem)
                    if ($state.IsCycling -and $nextIdx -lt $state.CycleItems.Count) {
                        $state.CycleIndex = $nextIdx
                        $chosen = $state.CycleItems[$nextIdx]
                        $buf = $chatInput.Text
                        $before = if ($state.CycleStart -gt 0) { $buf.Substring(0, $state.CycleStart) } else { '' }
                        $after = if ($state.CycleEnd -lt $buf.Length) { $buf.Substring($state.CycleEnd) } else { '' }
                        $newTxt = "$before$($chosen.Insert)$after"
                        $state.CycleEnd = $state.CycleStart + $chosen.Insert.Length
                        & $setGuiInput $newTxt $state.CycleEnd
                    }
                    & $updateGhost
                    $e.Handled = $true
                } elseif ($state.History.Count -gt 0) {
                    $state.IsCycling = $false
                    if ($state.HistoryIdx -lt $state.History.Count - 1) {
                        $state.HistoryIdx++
                        $chatInput.Text = $state.History[$state.HistoryIdx]
                    } else {
                        $state.HistoryIdx = $state.History.Count
                        $chatInput.Text = ''
                    }
                    $chatInput.CaretIndex = $chatInput.Text.Length
                    $e.Handled = $true
                }
            }
            'Return' {
                $state.IsCycling = $false
                $lineToRun = $chatInput.Text
                $chatInput.Text = ''
                if (-not [string]::IsNullOrWhiteSpace($lineToRun)) {
                    if ($state.History.Count -eq 0 -or $state.History[$state.History.Count - 1] -ne $lineToRun) {
                        $state.History.Add($lineToRun)
                    }
                    $state.HistoryIdx = $state.History.Count
                    $res = Invoke-McChatLine $lineToRun
                    if ($res.Action -eq 'Exit') { $window.Close(); $e.Handled = $true; return }
                    if ($res.Action -eq 'Clear') { $chatLog.Document.Blocks.Clear() }
                    elseif ($res.Lines.Count -gt 0) { & $appendChatLines $res.Lines }
                }
                $e.Handled = $true
            }
            'Escape' {
                $state.IsCycling = $false
                if ($chatInput.Text.Length -gt 0) {
                    $chatInput.Text = ''
                } else {
                    $window.Close()
                }
                $e.Handled = $true
            }
        }
    })

    $window.Add_Loaded({ $chatInput.Focus() })
    return $window
}

function script:Start-McChatGui {
    if ([System.Threading.Thread]::CurrentThread.ApartmentState -ne 'STA') {
        Write-McError "Mode '/chat gui' memerlukan thread STA. Jalankan PowerShell dengan flag '-STA' atau gunakan '/chat tui'." '/chat gui'
        return
    }
    $win = New-McChatGuiWindow
    $win.ShowDialog() | Out-Null
}

function /chat {
    param(
        [Parameter(Position = 0)] [string]$Mode = 'tui'
    )
    switch ($Mode.ToLower()) {
        'tui' { Start-McChatTui }
        'gui' { Start-McChatGui }
        default { Write-McError "Unknown chat mode '$Mode'. Pilih: tui, gui" "/chat $Mode" }
    }
}

# Alias tambahan
Set-Alias -Name '/adb' -Value '/help'
Set-Alias -Name '/set' -Value '/gamerule'
Set-Alias -Name '/sign' -Value '/apksigner'
Set-Alias -Name '/fb' -Value '/fastboot'

# ============================================================================
# TAB AUTOCOMPLETE ALA MINECRAFT (BRIGADIER COMPLETERS)
# ============================================================================
function script:Register-McCompleter {
    param([string[]]$Commands, [string]$Param, [hashtable]$Options)
    Register-ArgumentCompleter -CommandName $Commands -ParameterName $Param -ScriptBlock {
        param($cmd, $p, $word, $ast, $bound)
        $Options.GetEnumerator() |
            Where-Object { $_.Key -like "$word*" } |
            Sort-Object Key |
            ForEach-Object {
                [System.Management.Automation.CompletionResult]::new($_.Key, $_.Key, 'ParameterValue', $_.Value)
            }
    }.GetNewClosure()
}

Register-McCompleter @('/dev') 'Action' @{
    list = 'Tampilkan semua perangkat tersambung'; wifi = 'Aktifkan ADB Wi-Fi ke IP'
    pair = 'Pairing Wireless Debugging'; connect = 'Hubungkan ke host:port'
    disconnect = 'Putuskan koneksi Wi-Fi'; reload = 'Restart server ADB'
}
Register-McCompleter @('/app') 'Action' @{
    install = 'Install APK (-r)'; downgrade = 'Install versi lebih lama (-r -d)'
    multi = 'Install banyak APK (split)'; uninstall = 'Hapus aplikasi (tambah keep utk simpan data)'
    list = 'Daftar paket aplikasi'; clear = 'Hapus data & cache aplikasi'
    debloat = 'Nonaktifkan app sistem (user 0)'; enable = 'Aktifkan kembali aplikasi'
    path = 'Lihat lokasi file APK'; grant = 'Beri izin (permission)'
    revoke = 'Cabut izin (permission)'; open = 'Buka activity aplikasi'
    kill = 'Paksa berhenti aplikasi atau @a'
}
Register-McCompleter @('/battery') 'Action' @{
    info = 'Lihat detail baterai'; set = 'Simulasi persentase baterai'; reset = 'Kembalikan status baterai asli'
}
Register-McCompleter @('/stats') 'Metric' @{
    ram = 'Penggunaan memori aplikasi'; fps = 'Info frame/grafis aplikasi'
    cpu = 'Snapshot beban CPU'; prop = 'Baca properti sistem (getprop)'
}
Register-McCompleter @('/screen') 'Action' @{
    res = 'Cek/ubah resolusi layar'; dpi = 'Cek/ubah kerapatan DPI'
    ss = 'Ambil screenshot ke ADB\Screenshot'; rec = 'Rekam layar ke /sdcard/'
}
Register-McCompleter @('/input') 'Action' @{
    tap = 'Ketuk koordinat <x> <y>'; swipe = 'Geser <x1> <y1> <x2> <y2> [ms]'
    text = 'Ketik teks ke layar'; key = 'Kirim keyevent (home/back/power/kode)'
    home = 'Tekan tombol Home'; back = 'Tekan tombol Back'; power = 'Tekan tombol Power'
}
Register-McCompleter @('/file') 'Action' @{
    push = 'Kirim file PC -> HP'; pull = 'Ambil file HP -> PC'
    ls = 'Lihat isi folder HP'; rm = 'Hapus file/folder di HP'
}
Register-McCompleter @('/gamerule', '/set') 'Rule' @{
    anim = 'Skala kecepatan animasi (0 / 0.5 / 1)'; brightness = 'Kecerahan layar (0-255)'
    airplane = 'Mode pesawat (on/off)'; wifi = 'Sakelar Wi-Fi (enable/disable)'
    data = 'Sakelar Data Seluler (enable/disable)'
}
Register-McCompleter @('/reboot') 'Mode' @{
    system = 'Reboot normal'; recovery = 'Masuk ke Recovery / TWRP'
    bootloader = 'Masuk ke Fastboot / Bootloader'; edl = 'Masuk ke mode EDL'
}
Register-McCompleter @('/log') 'Action' @{
    show = 'Tampilkan logcat'; error = 'Tampilkan hanya error (*:E)'; clear = 'Bersihkan buffer logcat'
}
Register-McCompleter @('/twrp') 'Action' @{
    sideload = 'Aktifkan mode ADB Sideload'; install = 'Flash ZIP dari storage HP'
    wipe = 'Wipe cache/dalvik'; backup = 'Backup partisi SDB'
    restore = 'Restore backup TWRP'; decrypt = 'Dekripsi data dengan PIN'; raw = 'Jalankan argumen twrp mentah'
}
Register-McCompleter @('/execute') 'Selector' @{
    '@a' = 'Semua perangkat tersambung'; '@s' = 'Perangkat default aktif'
    '@usb' = 'Semua perangkat via USB'; '@wifi' = 'Semua perangkat via Wi-Fi'
}
Register-McCompleter @('/execute') 'Keyword' @{ run = 'Jalankan perintah berikut pada target' }
Register-McCompleter @('/list') 'Scope' @{
    all = 'Semua aplikasi'; '3rd' = 'Aplikasi pihak ketiga saja'; system = 'Aplikasi sistem saja'
}
Register-McCompleter @('/kill') 'Target' @{ '@a' = 'Hentikan semua proses latar belakang (kill-all)' }

# Autocomplete kontekstual untuk argumen ke-2 (/gamerule, /app, /input, /twrp, /sideload, /install, /help)
Register-ArgumentCompleter -CommandName '/gamerule', '/set' -ParameterName 'Value' -ScriptBlock {
    param($cmd, $p, $word, $ast, $bound)
    $opts = switch ($bound['Rule']) {
        'anim'     { @('0', '0.5', '1', '1.5', '2') }
        'airplane' { @('on', 'off', 'true', 'false') }
        'wifi'     { @('enable', 'disable', 'on', 'off') }
        'data'     { @('enable', 'disable', 'on', 'off') }
        default    { @() }
    }
    $opts | Where-Object { $_ -like "$word*" } | ForEach-Object {
        [System.Management.Automation.CompletionResult]::new($_, $_, 'ParameterValue', "Set $($bound['Rule']) = $_")
    }
}

Register-ArgumentCompleter -CommandName '/app' -ParameterName 'Arg1' -ScriptBlock {
    param($cmd, $p, $word, $ast, $bound)
    switch ($bound['Action']) {
        { $_ -in 'install', 'downgrade', 'multi' } {
            Get-ChildItem -Filter "*.apk" -ErrorAction SilentlyContinue |
                Where-Object { $_.Name -like "$word*" } |
                ForEach-Object { [System.Management.Automation.CompletionResult]::new($_.Name, $_.Name, 'ProviderItem', 'File APK') }
        }
        'list' {
            @('all', '3rd', 'system') | Where-Object { $_ -like "$word*" } |
                ForEach-Object { [System.Management.Automation.CompletionResult]::new($_, $_, 'ParameterValue', "Filter paket: $_") }
        }
        'kill' {
            if ('@a' -like "$word*") {
                [System.Management.Automation.CompletionResult]::new('@a', '@a', 'ParameterValue', 'Hentikan semua proses latar belakang')
            }
        }
    }
}

Register-ArgumentCompleter -CommandName '/input' -ParameterName 'Rest' -ScriptBlock {
    param($cmd, $p, $word, $ast, $bound)
    if ($bound['Action'] -eq 'key') {
        $keys = @{
            home = 'Keyevent 3 (Home)'; back = 'Keyevent 4 (Back)'; power = 'Keyevent 26 (Power)'
            volup = 'Keyevent 24 (Volume Up)'; voldown = 'Keyevent 25 (Volume Down)'
            enter = 'Keyevent 66 (Enter)'; menu = 'Keyevent 82 (Menu)'
        }
        $keys.GetEnumerator() |
            Where-Object { $_.Key -like "$word*" } |
            Sort-Object Key |
            ForEach-Object {
                [System.Management.Automation.CompletionResult]::new($_.Key, $_.Key, 'ParameterValue', $_.Value)
            }
    }
}

Register-ArgumentCompleter -CommandName '/twrp' -ParameterName 'Arg1' -ScriptBlock {
    param($cmd, $p, $word, $ast, $bound)
    if ($bound['Action'] -eq 'wipe') {
        $wipeOpts = @{
            both   = 'Wipe cache dan dalvik'
            cache  = 'Wipe cache saja'
            dalvik = 'Wipe dalvik saja'
        }
        $wipeOpts.GetEnumerator() |
            Where-Object { $_.Key -like "$word*" } |
            Sort-Object Key |
            ForEach-Object {
                [System.Management.Automation.CompletionResult]::new($_.Key, $_.Key, 'ParameterValue', $_.Value)
            }
    }
}

Register-ArgumentCompleter -CommandName '/install' -ParameterName 'Apk' -ScriptBlock {
    param($cmd, $p, $word)
    $s = Get-McSuggestions "/install $word"
    $s.Items | ForEach-Object {
        $type = if ($_.Insert -match '[\\/]$') { 'ProviderContainer' } else { 'ProviderItem' }
        [System.Management.Automation.CompletionResult]::new($_.Insert, $_.Label, $type, $_.Tip)
    }
}

Register-ArgumentCompleter -CommandName '/sideload' -ParameterName 'ZipOrFolder' -ScriptBlock {
    param($cmd, $p, $word)
    $s = Get-McSuggestions "/sideload $word"
    $s.Items | ForEach-Object {
        $type = if ($_.Insert -match '[\\/]$') { 'ProviderContainer' } else { 'ProviderItem' }
        [System.Management.Automation.CompletionResult]::new($_.Insert, $_.Label, $type, $_.Tip)
    }
}

Register-ArgumentCompleter -CommandName '/cd' -ParameterName 'Folder' -ScriptBlock {
    param($cmd, $p, $word)
    $s = Get-McSuggestions "/cd $word"
    $s.Items | ForEach-Object {
        [System.Management.Automation.CompletionResult]::new($_.Insert, $_.Label, 'ProviderContainer', $_.Tip)
    }
}

Register-McCompleter @('/apkeditor') 'Action' @{
    d = 'Decompile APK ke source/XML'; b = 'Build folder ke APK'
    m = 'Merge split APK / XAPK / APKM'; p = 'Protect / obfuscate APK'
    x = 'Refactor resource & nama APK'; info = 'Informasi detail APK'
    raw = 'Argumen mentah APKEditor.jar'; path = 'Cek lokasi APKEditor.jar & java'
}

Register-McCompleter @('/apktool') 'Action' @{
    d = 'Decode / decompile APK'; b = 'Build / recompile folder ke APK'
    if = 'Install framework-res.apk'; 'empty-framework-dir' = 'Hapus cache framework'
    version = 'Cek versi Apktool'; raw = 'Argumen mentah Apktool'; path = 'Cek lokasi apktool & java'
}

Register-McCompleter @('/apksigner', '/sign') 'Action' @{
    sign = 'Sign & zipalign APK'; verify = 'Verifikasi signature & zipalign APK'
    raw = 'Argumen mentah uber-apk-signer'; path = 'Cek lokasi uber-apk-signer & java'
}

Register-McCompleter @('/fastboot', '/fb') 'Action' @{
    devices = 'Daftar perangkat fastboot'; reboot = 'Reboot dari fastboot mode'
    getvar = 'Tampilkan variabel bootloader'; flash = 'Flash image (.img) ke partisi'
    boot = 'Boot sementara image (.img)'; erase = 'Hapus/erase partisi'
    format = 'Format partisi'; oem = 'Perintah OEM bootloader'
    flashing = 'Lock/unlock bootloader'; set_active = 'Pindah slot aktif (A/B)'
    raw = 'Argumen mentah fastboot'; path = 'Cek lokasi fastboot.exe'
}

Register-McCompleter @('/chat') 'Mode' @{
    tui = 'Buka chatbox interaktif di terminal PowerShell'
    gui = 'Buka overlay chatbox HUD semi-transparan (WPF)'
}

Register-ArgumentCompleter -CommandName '/help', '/adb' -ParameterName 'Topic' -ScriptBlock {
    param($cmd, $p, $word)
    $totalPages = [math]::Ceiling($script:McHelpData.Count / 6)
    $items = @('all') + @(1..$totalPages | ForEach-Object { "$_" }) + @($script:McHelpData.Keys) + @($script:McHelpAliasMap.Keys)
    $items | Where-Object { $_ -like "$word*" } | ForEach-Object {
        $tip = if ($_ -eq 'all') {
            'Tampilkan semua perintah per kategori'
        } elseif ($script:McHelpAliasMap.ContainsKey($_)) {
            $target = $script:McHelpAliasMap[$_]
            "Alias untuk $target - $($script:McHelpData[$target].Desc)"
        } elseif ($script:McHelpData.Contains($_)) {
            $script:McHelpData[$_].Desc
        } else {
            "Halaman bantuan $_"
        }
        [System.Management.Automation.CompletionResult]::new($_, $_, 'ParameterValue', $tip)
    }
}

Write-Host "[ADB] " -ForegroundColor Green -NoNewline
Write-Host "Minecraft-style /ADB, /TWRP & /Sideload siap! Ketik " -ForegroundColor Gray -NoNewline
Write-Host "/help" -ForegroundColor Yellow -NoNewline
Write-Host ", " -ForegroundColor Gray -NoNewline
Write-Host "/chat" -ForegroundColor Magenta -NoNewline
Write-Host ", atau tekan " -ForegroundColor Gray -NoNewline
Write-Host "Tab" -ForegroundColor Cyan -NoNewline
Write-Host " untuk autocomplete." -ForegroundColor Gray
