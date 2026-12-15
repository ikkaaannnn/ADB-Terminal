using AdbTerminal.Models;

namespace AdbTerminal.Services;

public static class HelpCatalog
{
    public const int PageSize = 6;

    public static readonly IReadOnlyDictionary<string, string> AliasMap =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["/adb"] = "/help",
            ["/set"] = "/gamerule",
            ["/sign"] = "/apksigner",
            ["/fb"] = "/fastboot",
            ["/merge"] = "/apkeditor",
            ["/decompile"] = "/apkeditor",
            ["/recompile"] = "/apkeditor",
            ["/build"] = "/apkeditor",
            ["/xapk"] = "/apkeditor"
        };

    public static readonly IReadOnlyList<CommandHelpEntry> Entries = new List<CommandHelpEntry>
    {
        new()
        {
            Command = "/help",
            Category = "Help & Chatbox",
            Usage = "/help [all|halaman|command|kata_kunci]",
            Desc = "Menampilkan daftar lengkap perintah, detail subcommand, atau pencarian.",
            Aliases = new[] { "/adb" },
            Subs = new()
            {
                new("all", "Tampilkan semua perintah dikelompokkan per kategori (default)"),
                new("<1-5>", "Tampilkan daftar perintah per halaman ala Minecraft"),
                new("<command>", "Tampilkan detail sintaks, semua subcommand, dan contoh pemakaian"),
                new("<kata_kunci>", "Cari perintah atau subcommand berdasarkan kata kunci")
            },
            Examples = new[] { "/help", "/help /app", "/help set", "/help 2", "/help wifi" }
        },
        new()
        {
            Command = "/execute",
            Category = "Eksekusi Multi-Device",
            Usage = "/execute <@a|@s|@usb|@wifi|@d:serial> run <cmd> [args...]",
            Desc = "Menjalankan perintah pada satu atau banyak target perangkat.",
            Subs = new()
            {
                new("@a", "Semua perangkat yang sedang tersambung (device/recovery/sideload)"),
                new("@s", "Perangkat default aktif (tanpa -s)"),
                new("@usb", "Semua perangkat yang tersambung melalui kabel USB"),
                new("@wifi", "Semua perangkat yang tersambung melalui ADB Wi-Fi (host:port)"),
                new("@d:<serial>", "Perangkat spesifik berdasarkan serial/alamat")
            },
            Examples = new[]
            {
                "/execute @a run /screen ss",
                "/execute @usb run /install app.apk",
                "/execute @d:emulator-5554 run /reboot recovery"
            }
        },
        new()
        {
            Command = "/say",
            Category = "Help & Chatbox",
            Usage = "/say <pesan...>",
            Desc = "Kirim pesan broadcast [Server] ala chat Minecraft.",
            Subs = new() { new("<pesan...>", "Teks pesan yang akan ditampilkan sebagai [Server]") },
            Examples = new[] { "/say Halo semua!", "/say Memulai backup TWRP..." }
        },
        new()
        {
            Command = "/stop",
            Category = "Help & Chatbox",
            Usage = "/stop",
            Desc = "Hentikan proses yang sedang berjalan (ADB, APKEditor, atau Apktool).",
            Examples = new[] { "/stop" }
        },
        new()
        {
            Command = "/clear-chat",
            Category = "Help & Chatbox",
            Usage = "/clear-chat",
            Desc = "Bersihkan seluruh riwayat log di layar chatbox.",
            Examples = new[] { "/clear-chat" }
        },
        new()
        {
            Command = "/exit",
            Category = "Help & Chatbox",
            Usage = "/exit",
            Desc = "Tutup jendela aplikasi ADB-Terminal.",
            Examples = new[] { "/exit" }
        },
        new()
        {
            Command = "/dev",
            Category = "Koneksi & Perangkat",
            Usage = "/dev [list|wifi|pair|connect|disconnect|reload|path] [arg]",
            Desc = "Kelola koneksi perangkat ADB (USB/Wi-Fi), server, dan lokasi adb.exe.",
            Subs = new()
            {
                new("list", "Tampilkan daftar perangkat tersambung lengkap (adb devices -l)"),
                new("wifi <ip>", "Aktifkan tcpip 5555 lalu connect ke <ip>:5555"),
                new("pair <host:port>", "Pairing Wireless Debugging Android 11+"),
                new("connect <host:port>", "Hubungkan ADB ke perangkat melalui jaringan"),
                new("disconnect [host:port]", "Putuskan koneksi ADB Wi-Fi tertentu atau semua"),
                new("reload", "Restart server ADB (kill-server & start-server)"),
                new("path", "Tampilkan lokasi adb.exe, folder ADB\\..., & versi Platform Tools yang aktif")
            },
            Examples = new[] { "/dev list", "/dev path", "/dev wifi 192.168.1.10", "/dev reload" }
        },
        new()
        {
            Command = "/tools",
            Category = "Koneksi & Perangkat",
            Usage = "/tools",
            Desc = "Tampilkan status & lokasi semua tool pendukung (ADB, APKEditor, Apktool, APKSigner).",
            Examples = new[] { "/tools" }
        },
        new()
        {
            Command = "/app",
            Category = "Manajemen Aplikasi",
            Usage = "/app <install|downgrade|multi|uninstall|list|clear|debloat|enable|path|grant|revoke|open|kill> ...",
            Desc = "Manajemen aplikasi Android lengkap (PM & AM).",
            Subs = new()
            {
                new("install <apk>", "Install atau update APK (adb install -r)"),
                new("downgrade <apk>", "Install versi APK lebih lama (adb install -r -d)"),
                new("multi <apk1> <apk2>...", "Install banyak APK / split APK (install-multiple)"),
                new("uninstall <pkg> [keep]", "Hapus aplikasi (tambah \"keep\" untuk simpan data -k)"),
                new("list [all|3rd|system] [flt]", "Daftar paket (semua, pihak ke-3, sistem) + filter opsional"),
                new("clear <pkg>", "Hapus data & cache aplikasi (pm clear)"),
                new("debloat <pkg>", "Nonaktifkan app sistem untuk user 0 (disable-user)"),
                new("enable <pkg>", "Aktifkan kembali aplikasi yang dinonaktifkan"),
                new("path <pkg>", "Lihat lokasi file APK terpasang di perangkat"),
                new("grant <pkg> <perm>", "Berikan runtime permission ke aplikasi"),
                new("revoke <pkg> <perm>", "Cabut runtime permission dari aplikasi"),
                new("open <pkg/activity>", "Buka activity tertentu (am start -n)"),
                new("kill <pkg|@a>", "Force-stop aplikasi atau @a untuk kill-all background")
            },
            Examples = new[]
            {
                "/app install app-release.apk",
                "/app list 3rd whatsapp",
                "/app grant com.example.app android.permission.CAMERA",
                "/app kill @a"
            }
        },
        new()
        {
            Command = "/install",
            Category = "Manajemen Aplikasi",
            Usage = "/install <file.apk>",
            Desc = "Shortcut cepat untuk /app install <file.apk>.",
            Subs = new() { new("<file.apk>", "Path/nama APK (otomatis cari di ADB\\Install, Output APK, & Input APK)") },
            Examples = new[] { "/install app.apk", "/execute @usb run /install app.apk" }
        },
        new()
        {
            Command = "/list",
            Category = "Manajemen Aplikasi",
            Usage = "/list [all|3rd|system] [filter]",
            Desc = "Shortcut cepat untuk melihat daftar paket aplikasi.",
            Subs = new()
            {
                new("all", "Semua paket terpasang (default)"),
                new("3rd", "Hanya aplikasi pihak ketiga (-3)"),
                new("system", "Hanya aplikasi sistem (-s)")
            },
            Examples = new[] { "/list", "/list 3rd", "/list system google" }
        },
        new()
        {
            Command = "/clear",
            Category = "Manajemen Aplikasi",
            Usage = "/clear <pkg>",
            Desc = "Shortcut cepat untuk menghapus data & cache aplikasi (/app clear).",
            Subs = new() { new("<pkg>", "Nama package aplikasi (mis. com.android.chrome)") },
            Examples = new[] { "/clear com.whatsapp" }
        },
        new()
        {
            Command = "/kill",
            Category = "Manajemen Aplikasi",
            Usage = "/kill <pkg|@a>",
            Desc = "Paksa berhenti satu aplikasi atau semua proses latar belakang (@a).",
            Subs = new()
            {
                new("<pkg>", "Force-stop package aplikasi tertentu"),
                new("@a", "Hentikan semua proses latar belakang (am kill-all)")
            },
            Examples = new[] { "/kill com.instagram.android", "/kill @a" }
        },
        new()
        {
            Command = "/battery",
            Category = "Baterai & Monitoring",
            Usage = "/battery [info|set <0-100>|reset]",
            Desc = "Cek status baterai atau simulasi level baterai.",
            Subs = new()
            {
                new("info", "Tampilkan detail status baterai (default)"),
                new("set <0-100>", "Simulasikan persentase baterai (dumpsys battery set level)"),
                new("reset", "Kembalikan status baterai ke pembacaan sensor asli")
            },
            Examples = new[] { "/battery", "/battery set 15", "/battery reset" }
        },
        new()
        {
            Command = "/stats",
            Category = "Baterai & Monitoring",
            Usage = "/stats <ram|fps|cpu|prop> [arg]",
            Desc = "Monitoring penggunaan RAM, performa FPS, beban CPU, dan properti sistem.",
            Subs = new()
            {
                new("ram <pkg>", "Detail penggunaan memori aplikasi (dumpsys meminfo)"),
                new("fps <pkg>", "Statistik render frame/grafis aplikasi (dumpsys gfxinfo)"),
                new("cpu", "Snapshot proses & penggunaan CPU (top -n 1)"),
                new("prop [key]", "Baca semua properti sistem atau key getprop spesifik")
            },
            Examples = new[] { "/stats cpu", "/stats ram com.android.systemui", "/stats prop ro.product.model" }
        },
        new()
        {
            Command = "/screen",
            Category = "Layar & Input",
            Usage = "/screen <res|dpi|ss|rec> [val]",
            Desc = "Atur resolusi/DPI, ambil screenshot ke ADB\\Screenshot, atau rekam layar.",
            Subs = new()
            {
                new("res [WxH|reset]", "Cek atau ubah resolusi layar (wm size)"),
                new("dpi [nilai|reset]", "Cek atau ubah kerapatan DPI layar (wm density)"),
                new("ss", "Ambil screenshot PNG langsung ke folder ADB\\Screenshot"),
                new("rec [nama.mp4]", "Rekam layar ke /sdcard/<nama.mp4> (klik STOP atau /stop)")
            },
            Examples = new[] { "/screen ss", "/screen res 1080x2400", "/screen dpi 420", "/screen rec demo.mp4" }
        },
        new()
        {
            Command = "/input",
            Category = "Layar & Input",
            Usage = "/input <tap|swipe|text|key|home|back|power> [args...]",
            Desc = "Simulasi sentuhan layar, geser, ketikan teks, dan tombol fisik.",
            Subs = new()
            {
                new("tap <x> <y>", "Ketuk koordinat layar (x, y)"),
                new("swipe <x1> <y1> <x2> <y2> [ms]", "Geser dari (x1,y1) ke (x2,y2) dengan durasi opsional"),
                new("text <teks...>", "Ketik teks ke kolom input aktif (spasi otomatis di-encode)"),
                new("key <kode|nama>", "Kirim keyevent: home, back, power, volup, voldown, enter, menu, atau angka"),
                new("home", "Shortcut tekan tombol Home (keyevent 3)"),
                new("back", "Shortcut tekan tombol Back (keyevent 4)"),
                new("power", "Shortcut tekan tombol Power (keyevent 26)")
            },
            Examples = new[] { "/input tap 540 1200", "/input swipe 500 1500 500 400 250", "/input key home", "/input text halo dunia" }
        },
        new()
        {
            Command = "/file",
            Category = "File & Storage",
            Usage = "/file <push|pull|ls|rm> [args...]",
            Desc = "Transfer file PC <-> perangkat dan kelola isi penyimpanan.",
            Subs = new()
            {
                new("push <src> <dst>", "Kirim file/folder PC ke perangkat (otomatis cari di ADB\\Push)"),
                new("pull <src> [dst]", "Ambil file/folder dari perangkat ke PC (default folder ADB\\Pull)"),
                new("ls [path]", "Lihat isi direktori perangkat (default /sdcard/)"),
                new("rm <path>", "Hapus file atau folder secara rekursif di perangkat (rm -rf)")
            },
            Examples = new[] { "/file ls /sdcard/Download", "/file push rom.zip /sdcard/", "/file pull /sdcard/adb_rec.mp4" }
        },
        new()
        {
            Command = "/cd",
            Category = "File & Storage",
            Usage = "/cd [folder]",
            Desc = "Lihat atau pindah folder kerja lokal PC (mempermudah /sideload & /install).",
            Subs = new()
            {
                new("[folder]", "Path folder tujuan (mendukung relative path, D:\\..., atau ~)")
            },
            Examples = new[] { "/cd", "/cd D:\\ROMs", "/cd ~/Downloads" }
        },
        new()
        {
            Command = "/gamerule",
            Category = "Pengaturan Sistem",
            Usage = "/gamerule <anim|brightness|airplane|wifi|data> <val>",
            Desc = "Ubah pengaturan sistem perangkat secara cepat.",
            Aliases = new[] { "/set" },
            Subs = new()
            {
                new("anim <scale>", "Atur skala animasi window, transisi, & animator (0 / 0.5 / 1 / 1.5 / 2)"),
                new("brightness <0-255>", "Atur tingkat kecerahan layar"),
                new("airplane <on|off|true|false|1|0>", "Ubah status mode pesawat (settings airplane_mode_on)"),
                new("wifi <enable|disable|on|off>", "Nyalakan atau matikan Wi-Fi perangkat"),
                new("data <enable|disable|on|off>", "Nyalakan atau matikan Data Seluler perangkat")
            },
            Examples = new[] { "/gamerule anim 0.5", "/set wifi disable", "/gamerule brightness 180", "/set airplane off" }
        },
        new()
        {
            Command = "/reboot",
            Category = "Booting & Log",
            Usage = "/reboot [system|recovery|bootloader|edl]",
            Desc = "Reboot perangkat ke sistem normal atau mode servis.",
            Subs = new()
            {
                new("system", "Reboot normal ke OS Android (default)"),
                new("recovery", "Reboot masuk ke Recovery / TWRP"),
                new("bootloader", "Reboot masuk ke mode Fastboot / Bootloader"),
                new("edl", "Reboot masuk ke mode Emergency Download (EDL)")
            },
            Examples = new[] { "/reboot", "/reboot recovery", "/reboot bootloader" }
        },
        new()
        {
            Command = "/log",
            Category = "Booting & Log",
            Usage = "/log [show [filter]|error|clear]",
            Desc = "Lihat log sistem real-time (logcat) atau bersihkan buffer log.",
            Subs = new()
            {
                new("show [filter]", "Tampilkan logcat real-time (klik STOP atau /stop untuk berhenti)"),
                new("error", "Tampilkan hanya log level Error (*:E)"),
                new("clear", "Bersihkan buffer logcat saat ini (logcat -c)")
            },
            Examples = new[] { "/log", "/log error", "/log clear", "/log show ActivityManager:I" }
        },
        new()
        {
            Command = "/sideload",
            Category = "TWRP & Sideload",
            Usage = "/sideload <file.zip|folder>",
            Desc = "Flash paket ZIP (ROM/Magisk/GApps) lewat ADB Sideload (otomatis cari di ADB\\Sideload).",
            Subs = new()
            {
                new("<file.zip>", "Path/nama file ZIP (otomatis cari di ADB\\Sideload + Tab autocomplete)"),
                new("<folder>", "Isi path folder: otomatis flash jika ada 1 ZIP, atau tampilkan daftar ZIP")
            },
            Examples = new[] { "/sideload rom.zip", "/sideload D:\\ROMs", "/sideload \"ADB\\Sideload\\Magisk.zip\"" }
        },
        new()
        {
            Command = "/twrp",
            Category = "TWRP & Sideload",
            Usage = "/twrp <sideload|install|wipe|backup|restore|decrypt|raw> [args...]",
            Desc = "Kontrol TWRP recovery melalui CLI saat perangkat berada di TWRP.",
            Subs = new()
            {
                new("sideload", "Aktifkan mode ADB Sideload di TWRP"),
                new("install <zipPath>", "Flash file ZIP yang ada di penyimpanan perangkat"),
                new("wipe [both|cache|dalvik]", "Wipe cache & dalvik (both = default), atau salah satu/partisi lain"),
                new("backup [nama]", "Backup partisi SDB (default nama: backup_adb)"),
                new("restore <nama>", "Restore folder backup TWRP berdasarkan nama"),
                new("decrypt <pin>", "Dekripsi partisi /data dengan PIN atau password"),
                new("raw <args...>", "Kirim argumen mentah langsung ke perintah twrp")
            },
            Examples = new[] { "/twrp sideload", "/twrp wipe both", "/twrp install /sdcard/rom.zip", "/twrp backup pre_flash" }
        },
        new()
        {
            Command = "/fastboot",
            Category = "Fastboot & Bootloader",
            Usage = "/fastboot <devices|reboot|getvar|flash|boot|erase|format|oem|flashing|set_active|raw|path> [args...]",
            Desc = "Kelola perangkat dalam mode Fastboot/Bootloader (flash, boot, erase, oem, set_active).",
            Aliases = new[] { "/fb" },
            Subs = new()
            {
                new("devices", "Tampilkan daftar perangkat tersambung dalam mode Fastboot (fastboot devices -l)"),
                new("reboot [bootloader|recovery|fastboot]", "Reboot perangkat dari mode Fastboot ke sistem/bootloader/recovery"),
                new("getvar <all|nama_var>", "Tampilkan variabel bootloader (all, product, unlocked, dll)"),
                new("flash <partisi> <file_img>", "Flash file image (.img) ke partisi tertentu (boot, recovery, system, dll)"),
                new("boot <file_img>", "Boot sementara file image (.img) tanpa mem-flash"),
                new("erase <partisi>", "Hapus/erase partisi tertentu (cache, userdata, dll)"),
                new("format <partisi>", "Format partisi tertentu (userdata, cache)"),
                new("oem <unlock|lock|device-info|cmd...>", "Kirim perintah OEM bootloader (unlock, lock, device-info)"),
                new("flashing <unlock|lock|unlock_critical>", "Lock/unlock bootloader standar Android modern"),
                new("set_active <a|b>", "Pindah slot aktif pada perangkat berarsitektur A/B"),
                new("raw <args...>", "Kirim argumen mentah langsung ke fastboot.exe"),
                new("path", "Tampilkan lokasi fastboot.exe yang aktif")
            },
            Examples = new[]
            {
                "/fastboot devices",
                "/fastboot flash boot boot.img",
                "/fastboot boot twrp.img",
                "/fastboot getvar all",
                "/fb reboot"
            }
        },
        new()
        {
            Command = "/apkeditor",
            Category = "APKEditor (APKEditor.jar)",
            Usage = "/apkeditor <d|b|m|p|x|info|raw|path> <input> [-o <out>] [args...]",
            Desc = "Decompile, build, merge split APK/XAPK/APKM, protect, & refactor (otomatis pakai Input/Decompiled/Output APK).",
            Subs = new()
            {
                new("d <apk> [-o <dir>]", "Decompile APK (baca Input APK, default output ke Decompiled APK)"),
                new("b <dir> [-o <apk>]", "Build folder project (baca Decompiled APK, default output ke Output APK)"),
                new("m <dir|xapk|apkm> [-o <apk>]", "Merge split APK / XAPK / APKM / APKS ke Output APK"),
                new("p <apk> [-o <apk>]", "Protect / obfuscate file APK ke Output APK"),
                new("x <apk> [-o <apk>]", "Refactor resource & nama APK ke Output APK"),
                new("info <apk>", "Tampilkan informasi detail APK"),
                new("raw <args...>", "Kirim argumen mentah langsung ke APKEditor.jar"),
                new("path", "Cek lokasi APKEditor.jar, java.exe, dan folder Input/Decompiled/Output APK")
            },
            Examples = new[]
            {
                "/apkeditor d app.apk",
                "/apkeditor b app",
                "/apkeditor m \"APK Modding\\Input APK\\app.xapk\"",
                "/apkeditor path"
            }
        },
        new()
        {
            Command = "/apktool",
            Category = "Apktool (apktool.jar)",
            Usage = "/apktool <d|b|if|empty-framework-dir|version|raw|path> [args...]",
            Desc = "Decode & rebuild APK lewat Apktool (otomatis pakai Input/Decompiled/Output APK).",
            Subs = new()
            {
                new("d <apk> [-o <dir>] [-f]", "Decode APK (baca Input APK, default output ke Decompiled APK)"),
                new("b <dir> [-o <apk>]", "Build folder project (baca Decompiled APK, default output ke Output APK)"),
                new("if <framework.apk>", "Install framework-res.apk ke cache Apktool"),
                new("empty-framework-dir", "Hapus cache framework Apktool"),
                new("version", "Tampilkan versi Apktool"),
                new("raw <args...>", "Kirim argumen mentah langsung ke Apktool"),
                new("path", "Cek lokasi apktool.jar / apktool, java.exe, dan folder Input/Decompiled/Output APK")
            },
            Examples = new[]
            {
                "/apktool d app.apk -f",
                "/apktool b app",
                "/apktool if framework-res.apk",
                "/apktool path"
            }
        },
        new()
        {
            Command = "/apksigner",
            Category = "APK Signing (uber-apk-signer.jar)",
            Usage = "/apksigner <sign|verify|raw|path> <apk|folder> [opsi...]",
            Desc = "Sign & zipalign APK (debug default atau custom --ks) serta verifikasi signature.",
            Aliases = new[] { "/sign" },
            Subs = new()
            {
                new("sign <apk|folder>", "Sign & zipalign APK (otomatis cari di Output/Input APK, hasil ke Output APK)"),
                new("verify <apk|folder>", "Verifikasi signature & zipalign APK (--onlyVerify)"),
                new("raw <args...>", "Kirim argumen mentah langsung ke uber-apk-signer.jar"),
                new("path", "Cek lokasi uber-apk-signer.jar, java.exe, dan folder Input/Output APK")
            },
            Examples = new[]
            {
                "/apksigner sign app.apk",
                "/sign sign app.apk --ks release.jks --ksAlias mykey",
                "/apksigner verify app-aligned-debugSigned.apk",
                "/apksigner path"
            }
        }
    };

    private static readonly Dictionary<string, CommandHelpEntry> ByCommand =
        Entries.ToDictionary(e => e.Command, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<CommandHelpEntry, string> SubSummaries =
        Entries.Where(e => e.Subs.Count > 0)
               .ToDictionary(e => e, e => string.Join(", ", e.Subs.Select(s => s.Key)));

    private static readonly Lazy<ChatLine[]> CachedAllHelpLines = new(BuildAllHelpLines);

    public static int TotalPages => (int)Math.Ceiling(Entries.Count / (double)PageSize);

    public static bool TryResolve(string rawCommand, out CommandHelpEntry? entry)
    {
        if (string.IsNullOrEmpty(rawCommand))
        {
            entry = null;
            return false;
        }

        var key = rawCommand[0] == '/' ? rawCommand : $"/{rawCommand}";
        if (AliasMap.TryGetValue(key, out var resolved))
        {
            key = resolved;
        }
        return ByCommand.TryGetValue(key, out entry);
    }

    public static List<ChatLine> RenderError(string message, string? preview = null)
    {
        var lines = new List<ChatLine>(string.IsNullOrEmpty(preview) ? 1 : 2)
        {
            ChatLine.Single(message, ChatColor.Red)
        };
        if (!string.IsNullOrEmpty(preview))
        {
            lines.Add(ChatLine.Of(
                new ChatSegment(preview, ChatColor.DarkGray),
                new ChatSegment("<--[HERE]", ChatColor.Red)));
        }
        return lines;
    }

    public static List<ChatLine> RenderHelp(string? topic)
    {
        var trimmed = (topic ?? "all").Trim();

        // 1. All categorized overview (di-cache karena data katalog statis)
        if (string.IsNullOrEmpty(trimmed) || trimmed.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            return new List<ChatLine>(CachedAllHelpLines.Value);
        }

        // 2. Numeric page
        if (int.TryParse(trimmed, out var page))
        {
            if (page < 1 || page > TotalPages)
            {
                return RenderError($"Halaman tidak valid (1-{TotalPages})", $"/help {trimmed}");
            }

            var lines = new List<ChatLine>(PageSize * 2 + 1)
            {
                ChatLine.Single($"--- Menampilkan bantuan halaman {page} dari {TotalPages} (/help <halaman> | /help all) ---", ChatColor.Green)
            };
            var start = (page - 1) * PageSize;
            var end = Math.Min(start + PageSize, Entries.Count);
            for (var i = start; i < end; i++)
            {
                var item = Entries[i];
                lines.Add(ChatLine.Of(
                    new ChatSegment(item.Usage, ChatColor.Yellow),
                    new ChatSegment($" - {item.Desc}", ChatColor.Gray)));
                if (SubSummaries.TryGetValue(item, out var subSummary))
                {
                    lines.Add(ChatLine.Single($"  Sub: {subSummary}", ChatColor.DarkCyan));
                }
            }
            return lines;
        }

        // 3. Exact command or alias lookup
        if (TryResolve(trimmed, out var resolved) && resolved is not null)
        {
            var lines = new List<ChatLine>(8 + resolved.Subs.Count + resolved.Examples.Length)
            {
                ChatLine.Single($"=== Bantuan Detail: {resolved.Command} ===", ChatColor.Green),
                ChatLine.Of(
                    new ChatSegment("Kategori : ", ChatColor.Gray),
                    new ChatSegment(resolved.Category, ChatColor.Cyan))
            };
            if (resolved.Aliases.Length > 0)
            {
                lines.Add(ChatLine.Of(
                    new ChatSegment("Alias    : ", ChatColor.Gray),
                    new ChatSegment(string.Join(", ", resolved.Aliases), ChatColor.Yellow)));
            }
            lines.Add(ChatLine.Of(
                new ChatSegment("Sintaks  : ", ChatColor.Gray),
                new ChatSegment(resolved.Usage, ChatColor.Yellow)));
            lines.Add(ChatLine.Single($"Fungsi   : {resolved.Desc}", ChatColor.Gray));

            if (resolved.Subs.Count > 0)
            {
                lines.Add(ChatLine.Single(string.Empty));
                lines.Add(ChatLine.Single("Subcommand & Opsi:", ChatColor.Green));
                var maxLen = resolved.Subs.Max(s => s.Key.Length);
                foreach (var sub in resolved.Subs)
                {
                    lines.Add(ChatLine.Of(
                        new ChatSegment($"  {sub.Key.PadRight(maxLen + 2)}", ChatColor.Yellow),
                        new ChatSegment($"- {sub.Value}", ChatColor.Gray)));
                }
            }

            if (resolved.Examples.Length > 0)
            {
                lines.Add(ChatLine.Single(string.Empty));
                lines.Add(ChatLine.Single("Contoh Pemakaian:", ChatColor.Green));
                foreach (var ex in resolved.Examples)
                {
                    lines.Add(ChatLine.Single($"  {ex}", ChatColor.DarkCyan));
                }
            }
            return lines;
        }

        // 4. Keyword search fallback
        var matched = new List<(CommandHelpEntry Entry, List<KeyValuePair<string, string>> Subs)>();
        foreach (var entry in Entries)
        {
            List<KeyValuePair<string, string>>? matchedSubs = null;
            foreach (var s in entry.Subs)
            {
                if (s.Key.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                    || s.Value.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    matchedSubs ??= new List<KeyValuePair<string, string>>();
                    matchedSubs.Add(s);
                }
            }

            var cmdMatch = entry.Command.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                        || entry.Desc.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                        || entry.Category.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                        || entry.Aliases.Any(a => a.Contains(trimmed, StringComparison.OrdinalIgnoreCase));

            if (cmdMatch || matchedSubs is not null)
            {
                matched.Add((entry, matchedSubs ?? new List<KeyValuePair<string, string>>()));
            }
        }

        if (matched.Count > 0)
        {
            var lines = new List<ChatLine>(matched.Count * 2 + 2)
            {
                ChatLine.Single($"--- Hasil pencarian '/help {trimmed}' ({matched.Count} perintah cocok) ---", ChatColor.Green)
            };
            foreach (var (entry, subs) in matched)
            {
                lines.Add(ChatLine.Of(
                    new ChatSegment($"  {entry.Usage}", ChatColor.Yellow),
                    new ChatSegment($" - {entry.Desc}", ChatColor.Gray)));
                foreach (var sub in subs)
                {
                    lines.Add(ChatLine.Of(
                        new ChatSegment($"    > {sub.Key}", ChatColor.DarkCyan),
                        new ChatSegment($" : {sub.Value}", ChatColor.Gray)));
                }
            }
            lines.Add(ChatLine.Single("Ketik '/help <command>' untuk melihat detail lengkap.", ChatColor.DarkGray));
            return lines;
        }

        return RenderError($"Unknown command atau kata kunci '{trimmed}'. Ketik '/help' untuk daftar lengkap.", $"/help {trimmed}");
    }

    private static ChatLine[] BuildAllHelpLines()
    {
        var lines = new List<ChatLine>(Entries.Count * 2 + 24)
        {
            ChatLine.Of(
                new ChatSegment("[Help] ", ChatColor.Cyan),
                new ChatSegment("=== BANTUAN LENGKAP PLATFORM TOOLS (ADB), APKEDITOR, APKTOOL, APKSIGNER & HELP ===", ChatColor.Green))
        };

        var grouped = new Dictionary<string, List<CommandHelpEntry>>(StringComparer.Ordinal);
        var categoryOrder = new List<string>();
        foreach (var entry in Entries)
        {
            if (!grouped.TryGetValue(entry.Category, out var bucket))
            {
                bucket = new List<CommandHelpEntry>();
                grouped[entry.Category] = bucket;
                categoryOrder.Add(entry.Category);
            }
            bucket.Add(entry);
        }

        foreach (var category in categoryOrder)
        {
            lines.Add(ChatLine.Single(string.Empty));
            lines.Add(ChatLine.Single($"[ {category} ]", ChatColor.Cyan));
            foreach (var item in grouped[category])
            {
                var aliasTag = item.Aliases.Length > 0
                    ? $" (alias: {string.Join(", ", item.Aliases)})"
                    : string.Empty;
                lines.Add(ChatLine.Of(
                    new ChatSegment($"  {item.Usage}", ChatColor.Yellow),
                    new ChatSegment($"{aliasTag} - {item.Desc}", ChatColor.Gray)));

                if (SubSummaries.TryGetValue(item, out var subSummary))
                {
                    lines.Add(ChatLine.Single($"    Sub: {subSummary}", ChatColor.DarkCyan));
                }
            }
        }

        lines.Add(ChatLine.Single(string.Empty));
        lines.Add(ChatLine.Single("[ Target Selector (/execute) ]", ChatColor.Cyan));
        lines.Add(ChatLine.Of(
            new ChatSegment("  @a ", ChatColor.Yellow), new ChatSegment("Semua device  ", ChatColor.Gray),
            new ChatSegment("@s ", ChatColor.Yellow), new ChatSegment("Default  ", ChatColor.Gray),
            new ChatSegment("@usb ", ChatColor.Yellow), new ChatSegment("Via USB  ", ChatColor.Gray),
            new ChatSegment("@wifi ", ChatColor.Yellow), new ChatSegment("Via Wi-Fi  ", ChatColor.Gray),
            new ChatSegment("@d:<serial> ", ChatColor.Yellow), new ChatSegment("Serial spesifik", ChatColor.Gray)));
        lines.Add(ChatLine.Single(string.Empty));
        lines.Add(ChatLine.Of(
            new ChatSegment("Tips: ", ChatColor.Green),
            new ChatSegment("/help <command>", ChatColor.Yellow),
            new ChatSegment(" (detail & contoh) | ", ChatColor.Gray),
            new ChatSegment($"/help <1-{TotalPages}>", ChatColor.Yellow),
            new ChatSegment(" (halaman) | ", ChatColor.Gray),
            new ChatSegment("/help <kata>", ChatColor.Yellow),
            new ChatSegment(" (cari) | ", ChatColor.Gray),
            new ChatSegment("Tab", ChatColor.Cyan),
            new ChatSegment(" (autocomplete)", ChatColor.Gray)));

        return lines.ToArray();
    }
}
