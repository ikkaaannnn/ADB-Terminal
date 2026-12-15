using System.IO;
using System.Text.RegularExpressions;
using AdbTerminal.Models;

namespace AdbTerminal.Services;

public static class SuggestionEngine
{
    private static readonly Regex TokenRegex = new(@"""[^""]*""?|'[^']*'?|\S+", RegexOptions.Compiled);

    private static readonly char[] QuoteChars = { '"', '\'' };
    private static readonly string[] PackageExtensions = { ".apk", ".zip", ".xapk", ".apkm", ".apks", ".img" };
    private static readonly string[] GameruleAnimValues = { "0", "0.5", "1", "1.5", "2" };
    private static readonly string[] GameruleAirplaneValues = { "on", "off", "true", "false" };
    private static readonly string[] GameruleToggleValues = { "enable", "disable", "on", "off" };
    private static readonly string[] AppListScopes = { "all", "3rd", "system" };
    private static readonly string[] FastbootErasePartitions = { "boot", "recovery", "system", "vendor", "userdata", "cache", "metadata" };

    private static readonly (string Key, string Tip)[] InputKeyOptions =
    {
        ("home", "Keyevent 3 (Home)"),
        ("back", "Keyevent 4 (Back)"),
        ("power", "Keyevent 26 (Power)"),
        ("volup", "Keyevent 24 (Volume Up)"),
        ("voldown", "Keyevent 25 (Volume Down)"),
        ("enter", "Keyevent 66 (Enter)"),
        ("menu", "Keyevent 82 (Menu)")
    };

    private static readonly (string Key, string Tip)[] TwrpWipeOptions =
    {
        ("both", "Wipe cache dan dalvik"),
        ("cache", "Wipe cache saja"),
        ("dalvik", "Wipe dalvik saja")
    };

    private static readonly (string Key, string Tip)[] FastbootFlashPartitions =
    {
        ("boot", "Partisi boot (kernel / ramdisk)"),
        ("recovery", "Partisi recovery (TWRP / OrangeFox)"),
        ("system", "Partisi system"),
        ("vendor", "Partisi vendor"),
        ("userdata", "Partisi userdata (data pengguna)"),
        ("cache", "Partisi cache"),
        ("vbmeta", "Partisi Verified Boot metadata"),
        ("dtbo", "Partisi Device Tree Blob Overlay"),
        ("init_boot", "Partisi init_boot (Android 13+)"),
        ("vendor_boot", "Partisi vendor_boot")
    };

    private static readonly (string Key, string Tip)[] FastbootRebootTargets =
    {
        ("bootloader", "Reboot ke Fastboot / Bootloader"),
        ("recovery", "Reboot ke Recovery mode"),
        ("fastboot", "Reboot ke Userspace Fastboot (fastbootd)"),
        ("system", "Reboot normal ke Sistem OS")
    };

    private static readonly (string Key, string Tip)[] FastbootFlashingCommands =
    {
        ("unlock", "Unlock bootloader"),
        ("lock", "Lock bootloader"),
        ("unlock_critical", "Unlock partisi bootloader kritis"),
        ("lock_critical", "Lock partisi bootloader kritis"),
        ("get_unlock_ability", "Cek kemampuan unlock bootloader")
    };

    private static readonly (string Key, string Tip)[] FastbootOemCommands =
    {
        ("unlock", "Perintah OEM Unlock"),
        ("lock", "Perintah OEM Lock"),
        ("device-info", "Tampilkan informasi OEM perangkat"),
        ("off-mode-charge", "Konfigurasi pengisian saat mati")
    };

    private static readonly (string Key, string Tip)[] FastbootSlots =
    {
        ("a", "Aktifkan slot A"),
        ("b", "Aktifkan slot B"),
        ("other", "Aktifkan slot alternatif")
    };

    private static readonly (string Key, string Tip)[] FastbootVars =
    {
        ("all", "Tampilkan semua variabel bootloader"),
        ("product", "Nama produk/board"),
        ("unlocked", "Status unlock bootloader (yes/no)"),
        ("battery-voltage", "Tegangan baterai saat ini"),
        ("version-bootloader", "Versi firmware bootloader"),
        ("slot-suffixes", "Akhiran slot A/B yang didukung"),
        ("current-slot", "Slot yang sedang aktif (a/b)")
    };

    private static readonly (string Key, string Tip)[] AllCommandsSorted;
    private static readonly (string Key, string Tip)[] HelpPoolOptions;
    private static readonly Dictionary<string, (string Key, string Tip)[]> CommandSubOptions;

    static SuggestionEngine()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var commands = new List<(string Key, string Tip)>(HelpCatalog.Entries.Count + HelpCatalog.AliasMap.Count);
        foreach (var entry in HelpCatalog.Entries)
        {
            if (seen.Add(entry.Command))
            {
                commands.Add((entry.Command, entry.Desc));
            }
        }
        foreach (var alias in HelpCatalog.AliasMap)
        {
            if (seen.Add(alias.Key))
            {
                commands.Add((alias.Key, $"Alias untuk {alias.Value}"));
            }
        }
        commands.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Key, b.Key));
        AllCommandsSorted = commands.ToArray();

        var helpPool = new List<(string Key, string Tip)>(1 + HelpCatalog.TotalPages + HelpCatalog.Entries.Count + HelpCatalog.AliasMap.Count)
        {
            ("all", "Tampilkan semua perintah per kategori")
        };
        for (var i = 1; i <= HelpCatalog.TotalPages; i++)
        {
            var pageText = i.ToString();
            helpPool.Add((pageText, $"Halaman bantuan {pageText}"));
        }
        foreach (var entry in HelpCatalog.Entries)
        {
            helpPool.Add((entry.Command, entry.Desc));
        }
        foreach (var alias in HelpCatalog.AliasMap)
        {
            helpPool.Add((alias.Key, $"Alias untuk {alias.Value}"));
        }
        HelpPoolOptions = helpPool.ToArray();

        CommandSubOptions = new Dictionary<string, (string Key, string Tip)[]>(HelpCatalog.Entries.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var entry in HelpCatalog.Entries)
        {
            if (entry.Subs.Count == 0) continue;
            var subs = new List<(string Key, string Tip)>(entry.Subs.Count);
            foreach (var sub in entry.Subs)
            {
                var spaceIdx = sub.Key.IndexOf(' ');
                var wordKey = spaceIdx >= 0 ? sub.Key[..spaceIdx] : sub.Key;
                if (wordKey.Length == 0 || wordKey[0] == '<' || wordKey[0] == '[') continue;
                subs.Add((wordKey, sub.Value));
            }
            if (subs.Count > 0)
            {
                CommandSubOptions[entry.Command] = subs.ToArray();
            }
        }
    }

    public static SuggestionResult GetSuggestions(string buffer)
    {
        if (string.IsNullOrEmpty(buffer))
        {
            return new SuggestionResult
            {
                TokenStart = 0,
                TokenLength = 0
            };
        }

        var prependedSlash = !buffer.StartsWith('/');
        var effBuffer = prependedSlash ? "/" + buffer : buffer;

        var matches = TokenRegex.Matches(effBuffer);
        var tokenCount = matches.Count;
        var hasTrailingSpace = char.IsWhiteSpace(effBuffer[^1]);

        int activeIdx;
        int tokenStart;
        int tokenLen;
        string prefix;

        if (hasTrailingSpace)
        {
            activeIdx = tokenCount;
            tokenStart = effBuffer.Length;
            tokenLen = 0;
            prefix = string.Empty;
        }
        else
        {
            activeIdx = Math.Max(0, tokenCount - 1);
            var last = matches[^1];
            tokenStart = last.Index;
            tokenLen = last.Length;
            prefix = last.Value;
        }

        if (prependedSlash)
        {
            tokenStart = Math.Max(0, tokenStart - 1);
        }

        // Delegasi autocomplete argumen subcommand pada '/execute <selector> run <cmd> <args...>'
        if (activeIdx >= 4
            && tokenCount >= 4
            && ResolveCommandName(matches[0].Value) == "/execute"
            && matches[2].Value.Equals("run", StringComparison.OrdinalIgnoreCase))
        {
            var subMatch = matches[3];
            var subRaw = buffer[subMatch.Index..];
            var subPrependedSlash = subRaw.Length == 0 || subRaw[0] != '/';
            var subBuffer = subPrependedSlash ? "/" + subRaw : subRaw;
            var delegated = GetSuggestions(subBuffer);
            delegated.TokenStart += subMatch.Index - (subPrependedSlash ? 1 : 0);
            return delegated;
        }

        var items = new List<SuggestionItem>();

        void AddItem(string insert, string tip)
        {
            items.Add(new SuggestionItem
            {
                Insert = insert,
                Label = insert,
                Tip = tip
            });
        }

        if (activeIdx == 0)
        {
            AddMatchingOptions(AllCommandsSorted, prefix, AddItem);
        }
        else
        {
            var cmd = ResolveCommandName(matches[0].Value);
            if (activeIdx == 1)
            {
                switch (cmd)
                {
                    case "/install":
                    {
                        var adbInstallDir = AdbRunner.GetAdbWorkspaceDirs().InstallDir;
                        var (inDir, outDir, _) = AdbRunner.GetApkWorkspaceDirs();
                        AddWorkspaceAndLocalPathSuggestions(
                            "*.apk", "File APK", prefix, includeFiles: true, AddItem,
                            (adbInstallDir, "ADB\\Install"),
                            (outDir, "APK Modding\\Output APK"),
                            (inDir, "APK Modding\\Input APK"));
                        break;
                    }
                    case "/sideload":
                    {
                        var slDir = AdbRunner.GetAdbWorkspaceDirs().SideloadDir;
                        AddWorkspaceAndLocalPathSuggestions(
                            "*.zip", "Paket Flashable ZIP", prefix, includeFiles: true, AddItem,
                            (slDir, "ADB\\Sideload"));
                        break;
                    }
                    case "/cd":
                        AddLocalPathSuggestions(null, "Folder", prefix, includeFiles: false, AddItem);
                        break;
                    case "/help":
                        AddMatchingOptions(HelpPoolOptions, prefix, AddItem);
                        break;
                    default:
                        if (CommandSubOptions.TryGetValue(cmd, out var subs))
                        {
                            AddMatchingOptions(subs, prefix, AddItem);
                        }
                        break;
                }
            }
            else if (activeIdx == 2)
            {
                var arg1 = matches[1].Value.ToLowerInvariant();
                switch (cmd)
                {
                    case "/execute":
                        if ("run".StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        {
                            AddItem("run", "Jalankan perintah pada target");
                        }
                        break;
                    case "/gamerule":
                        var vals = arg1 switch
                        {
                            "anim" => GameruleAnimValues,
                            "airplane" => GameruleAirplaneValues,
                            "wifi" or "data" => GameruleToggleValues,
                            _ => Array.Empty<string>()
                        };
                        foreach (var v in vals)
                        {
                            if (v.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                            {
                                AddItem(v, $"Set {arg1} = {v}");
                            }
                        }
                        break;
                    case "/app":
                        if (arg1 is "install" or "downgrade" or "multi")
                        {
                            var adbInstallDir = AdbRunner.GetAdbWorkspaceDirs().InstallDir;
                            var (inDir, outDir, _) = AdbRunner.GetApkWorkspaceDirs();
                            AddWorkspaceAndLocalPathSuggestions(
                                "*.apk", "File APK", prefix, includeFiles: true, AddItem,
                                (adbInstallDir, "ADB\\Install"),
                                (outDir, "APK Modding\\Output APK"),
                                (inDir, "APK Modding\\Input APK"));
                        }
                        else if (arg1 == "list")
                        {
                            foreach (var sc in AppListScopes)
                            {
                                if (sc.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                                {
                                    AddItem(sc, $"Filter paket: {sc}");
                                }
                            }
                        }
                        else if (arg1 == "kill" && "@a".StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        {
                            AddItem("@a", "Hentikan semua proses latar belakang");
                        }
                        break;
                    case "/file":
                        if (arg1 == "push")
                        {
                            var pushDir = AdbRunner.GetAdbWorkspaceDirs().PushDir;
                            AddWorkspaceAndLocalPathSuggestions(
                                "*", "File lokal", prefix, includeFiles: true, AddItem,
                                (pushDir, "ADB\\Push"));
                        }
                        break;
                    case "/input":
                        if (arg1 == "key")
                        {
                            AddMatchingOptions(InputKeyOptions, prefix, AddItem);
                        }
                        break;
                    case "/twrp":
                        if (arg1 == "wipe")
                        {
                            AddMatchingOptions(TwrpWipeOptions, prefix, AddItem);
                        }
                        break;
                    case "/fastboot":
                        switch (arg1)
                        {
                            case "flash":
                                AddMatchingOptions(FastbootFlashPartitions, prefix, AddItem);
                                break;
                            case "boot":
                            {
                                var adbInstallDir = AdbRunner.GetAdbWorkspaceDirs().InstallDir;
                                AddWorkspaceAndLocalPathSuggestions(
                                    "*.img", "File Image (.img)", prefix, includeFiles: true, AddItem,
                                    (adbInstallDir, "ADB\\Install"));
                                break;
                            }
                            case "erase":
                            case "format":
                                foreach (var p in FastbootErasePartitions)
                                {
                                    if (p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                                    {
                                        AddItem(p, $"Partisi {p}");
                                    }
                                }
                                break;
                            case "reboot":
                                AddMatchingOptions(FastbootRebootTargets, prefix, AddItem);
                                break;
                            case "flashing":
                                AddMatchingOptions(FastbootFlashingCommands, prefix, AddItem);
                                break;
                            case "oem":
                                AddMatchingOptions(FastbootOemCommands, prefix, AddItem);
                                break;
                            case "set_active":
                                AddMatchingOptions(FastbootSlots, prefix, AddItem);
                                break;
                            case "getvar":
                                AddMatchingOptions(FastbootVars, prefix, AddItem);
                                break;
                        }
                        break;
                    case "/apkeditor":
                    {
                        var (inDir, _, decDir) = AdbRunner.GetApkWorkspaceDirs();
                        if (arg1 is "d" or "p" or "x" or "info")
                        {
                            AddWorkspaceAndLocalPathSuggestions("*.apk", "File APK", prefix, includeFiles: true, AddItem, (inDir, "APK Modding\\Input APK"));
                        }
                        else if (arg1 == "m")
                        {
                            AddWorkspaceAndLocalPathSuggestions("*.xapk;*.apkm;*.apks;*.zip;*.apk", "Split APK / Archive", prefix, includeFiles: true, AddItem, (inDir, "APK Modding\\Input APK"));
                        }
                        else if (arg1 == "b")
                        {
                            AddWorkspaceAndLocalPathSuggestions(null, "Folder Project", prefix, includeFiles: false, AddItem, (decDir, "APK Modding\\Decompiled APK"));
                        }
                        break;
                    }
                    case "/apktool":
                    {
                        var (inDir, _, decDir) = AdbRunner.GetApkWorkspaceDirs();
                        if (arg1 is "d" or "if")
                        {
                            AddWorkspaceAndLocalPathSuggestions("*.apk", "File APK", prefix, includeFiles: true, AddItem, (inDir, "APK Modding\\Input APK"));
                        }
                        else if (arg1 == "b")
                        {
                            AddWorkspaceAndLocalPathSuggestions(null, "Folder Project", prefix, includeFiles: false, AddItem, (decDir, "APK Modding\\Decompiled APK"));
                        }
                        break;
                    }
                    case "/apksigner":
                    {
                        var (inDir, outDir, _) = AdbRunner.GetApkWorkspaceDirs();
                        if (arg1 is "sign" or "verify")
                        {
                            AddWorkspaceAndLocalPathSuggestions(
                                "*.apk", "File APK / Folder", prefix, includeFiles: true, AddItem,
                                (outDir, "APK Modding\\Output APK"),
                                (inDir, "APK Modding\\Input APK"));
                        }
                        break;
                    }
                }
            }
            else if (activeIdx == 3)
            {
                if (cmd == "/execute" && matches[2].Value.Equals("run", StringComparison.OrdinalIgnoreCase))
                {
                    AddMatchingOptions(AllCommandsSorted, prefix, AddItem);
                }
                else if (cmd == "/fastboot" && matches[1].Value.Equals("flash", StringComparison.OrdinalIgnoreCase))
                {
                    var adbInstallDir = AdbRunner.GetAdbWorkspaceDirs().InstallDir;
                    AddWorkspaceAndLocalPathSuggestions(
                        "*.img", "File Image (.img)", prefix, includeFiles: true, AddItem,
                        (adbInstallDir, "ADB\\Install"));
                }
            }
        }

        var ghostHint = string.Empty;
        if (activeIdx == 0)
        {
            var resolved0 = ResolveCommandName(prefix);
            if (prefix.Equals(resolved0, StringComparison.OrdinalIgnoreCase) && HelpCatalog.TryResolve(resolved0, out var exact) && exact is not null)
            {
                if (exact.Usage.Length > prefix.Length && exact.Usage.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    ghostHint = exact.Usage[prefix.Length..];
                }
            }
            else if (items.Count > 0 && items[0].Insert.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                ghostHint = items[0].Insert[prefix.Length..];
            }
        }
        else if (items.Count > 0 && items[0].Insert.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            ghostHint = items[0].Insert[prefix.Length..];
        }

        return new SuggestionResult
        {
            Items = items,
            GhostHint = ghostHint,
            TokenStart = tokenStart,
            TokenLength = tokenLen
        };
    }

    public static string ApplySuggestion(string buffer, int tokenStart, int tokenLength, string insert)
    {
        var before = tokenStart > 0 ? buffer[..tokenStart] : string.Empty;
        var afterIdx = tokenStart + tokenLength;
        var after = afterIdx < buffer.Length ? buffer[afterIdx..] : string.Empty;
        var isFolder = insert.EndsWith('\\') || insert.EndsWith('/');
        var isPackageFile = HasPackageExtension(insert);
        var needsSpace = string.IsNullOrEmpty(after)
                      && !isFolder
                      && !isPackageFile;
        return needsSpace ? $"{before}{insert} {after}" : $"{before}{insert}{after}";
    }

    private static bool HasPackageExtension(string text)
    {
        var span = text.AsSpan().TrimEnd(QuoteChars);
        foreach (var ext in PackageExtensions)
        {
            if (span.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static void AddMatchingOptions(
        (string Key, string Tip)[] options,
        string prefix,
        Action<string, string> addItem)
    {
        foreach (var (key, tip) in options)
        {
            if (key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                addItem(key, tip);
            }
            else if (prefix.Length > 0 && !prefix.StartsWith('/') && key.StartsWith('/'))
            {
                var strippedKey = key[1..];
                if (strippedKey.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    addItem(key, tip);
                }
            }
        }
    }

    private static string ResolveCommandName(string raw)
    {
        if (HelpCatalog.AliasMap.TryGetValue(raw, out var resolved))
        {
            return resolved;
        }
        return raw.ToLowerInvariant();
    }

    private static void AddWorkspaceAndLocalPathSuggestions(
        string? filePattern,
        string fileTip,
        string rawToken,
        bool includeFiles,
        Action<string, string> addItem,
        params (string FolderPath, string FolderLabel)[] workspaceDirs)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void AddUnique(string insert, string tip)
        {
            if (seen.Add(insert)) addItem(insert, tip);
        }

        static string FormatCandidate(string label, string itemName, bool trailingSlash)
        {
            var combined = trailingSlash ? $"{label}\\{itemName}\\" : $"{label}\\{itemName}";
            return combined.Contains(' ') ? $"\"{combined}\"" : combined;
        }

        if (!rawToken.Contains('\\') && !rawToken.Contains('/') && !rawToken.Contains(':'))
        {
            var cleanPrefix = rawToken.TrimStart('"', '\'');
            foreach (var (wsPath, wsLabel) in workspaceDirs)
            {
                if (!Directory.Exists(wsPath)) continue;
                try
                {
                    if (includeFiles && !string.IsNullOrEmpty(filePattern))
                    {
                        foreach (var name in EnumerateMatchingFileNames(wsPath, filePattern, cleanPrefix))
                        {
                            AddUnique(FormatCandidate(wsLabel, name, trailingSlash: false), wsLabel);
                        }
                    }

                    foreach (var dirName in EnumerateMatchingDirectoryNames(wsPath, cleanPrefix))
                    {
                        AddUnique(FormatCandidate(wsLabel, dirName, trailingSlash: includeFiles), wsLabel);
                    }
                }
                catch { }
            }
        }

        AddLocalPathSuggestions(filePattern, fileTip, rawToken, includeFiles, AddUnique);
    }

    private static void AddLocalPathSuggestions(
        string? filePattern,
        string fileTip,
        string rawToken,
        bool includeFiles,
        Action<string, string> addItem)
    {
        try
        {
            var quoteChar = (rawToken.Length > 0 && (rawToken[0] == '"' || rawToken[0] == '\''))
                ? rawToken[0]
                : (char?)null;

            var unquoted = quoteChar.HasValue ? rawToken[1..] : rawToken;
            if (unquoted.Length > 0 && quoteChar.HasValue && unquoted[^1] == quoteChar.Value)
            {
                unquoted = unquoted[..^1];
            }

            // Jika user mengetik "D:" saja tanpa slash, normalisasi agar diarahkan ke "D:\"
            if (unquoted.Length == 2 && char.IsLetter(unquoted[0]) && unquoted[1] == ':')
            {
                unquoted += Path.DirectorySeparatorChar;
            }

            var lastSep = Math.Max(unquoted.LastIndexOf('\\'), unquoted.LastIndexOf('/'));
            var dirPart = lastSep >= 0 ? unquoted[..(lastSep + 1)] : string.Empty;
            var namePrefix = lastSep >= 0 ? unquoted[(lastSep + 1)..] : unquoted;

            string searchDir;
            if (string.IsNullOrEmpty(dirPart))
            {
                searchDir = Environment.CurrentDirectory;
            }
            else
            {
                var expandedDir = ExpandHomePrefix(dirPart);
                if (Path.IsPathRooted(expandedDir))
                {
                    searchDir = expandedDir;
                }
                else
                {
                    searchDir = Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, expandedDir));
                    if (!Directory.Exists(searchDir))
                    {
                        var appCandidate = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, expandedDir));
                        if (Directory.Exists(appCandidate)) searchDir = appCandidate;
                    }
                }
            }

            if (!Directory.Exists(searchDir)) return;

            string FormatInsert(string rawCandidate, bool isDir)
            {
                var hasSpace = rawCandidate.Contains(' ');
                if (quoteChar.HasValue || hasSpace)
                {
                    var q = quoteChar ?? '"';
                    // Biarkan quote terbuka pada folder agar user bisa langsung lanjut mengetik isi folder
                    return isDir ? $"{q}{rawCandidate}" : $"{q}{rawCandidate}{q}";
                }
                return rawCandidate;
            }

            // 1. Subfolder terlebih dahulu (filter sebelum sort agar cepat di folder besar)
            foreach (var dirName in EnumerateMatchingDirectoryNames(searchDir, namePrefix))
            {
                var candidate = $"{dirPart}{dirName}{Path.DirectorySeparatorChar}";
                addItem(FormatInsert(candidate, isDir: true), "Folder (Tab untuk buka isi)");
            }

            // 2. File yang cocok (satu kali scan direktori walau multi-pattern dipisah ';')
            if (includeFiles && !string.IsNullOrEmpty(filePattern))
            {
                foreach (var fileName in EnumerateMatchingFileNames(searchDir, filePattern, namePrefix))
                {
                    var candidate = $"{dirPart}{fileName}";
                    addItem(FormatInsert(candidate, isDir: false), fileTip);
                }
            }
        }
        catch
        {
            // Ignore unauthorized / invalid path enumeration errors
        }
    }

    private static List<string> EnumerateMatchingDirectoryNames(string searchDir, string namePrefix)
    {
        var results = new List<string>();
        foreach (var dir in Directory.EnumerateDirectories(searchDir))
        {
            var dirName = Path.GetFileName(dir);
            if (string.IsNullOrEmpty(dirName) || dirName[0] == '.') continue;
            if (!dirName.StartsWith(namePrefix, StringComparison.OrdinalIgnoreCase)) continue;
            results.Add(dirName);
        }
        results.Sort(StringComparer.OrdinalIgnoreCase);
        return results;
    }

    private static List<string> EnumerateMatchingFileNames(string searchDir, string filePattern, string namePrefix)
    {
        var results = new List<string>();

        if (!filePattern.Contains(';'))
        {
            foreach (var file in Directory.EnumerateFiles(searchDir, filePattern))
            {
                var name = Path.GetFileName(file);
                if (!name.StartsWith(namePrefix, StringComparison.OrdinalIgnoreCase)) continue;
                results.Add(name);
            }
        }
        else
        {
            var extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var fallbackPatterns = new List<string>();
            foreach (var pat in filePattern.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (pat.StartsWith("*.", StringComparison.Ordinal) && pat.IndexOf('*', 2) < 0 && pat.IndexOf('?') < 0)
                {
                    extensions.Add(pat[1..]);
                }
                else
                {
                    fallbackPatterns.Add(pat);
                }
            }

            if (fallbackPatterns.Count == 0)
            {
                // Satu kali scan direktori untuk semua ekstensi
                foreach (var file in Directory.EnumerateFiles(searchDir))
                {
                    var name = Path.GetFileName(file);
                    if (!name.StartsWith(namePrefix, StringComparison.OrdinalIgnoreCase)) continue;
                    if (extensions.Contains(Path.GetExtension(name)))
                    {
                        results.Add(name);
                    }
                }
            }
            else
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var pat in filePattern.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    foreach (var file in Directory.EnumerateFiles(searchDir, pat))
                    {
                        var name = Path.GetFileName(file);
                        if (!name.StartsWith(namePrefix, StringComparison.OrdinalIgnoreCase)) continue;
                        if (seen.Add(name)) results.Add(name);
                    }
                }
            }
        }

        results.Sort(StringComparer.OrdinalIgnoreCase);
        return results;
    }

    private static string ExpandHomePrefix(string path)
    {
        if (path == "~" || path.StartsWith("~/") || path.StartsWith("~\\"))
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return path.Length == 1 ? home : Path.Combine(home, path[2..]);
        }
        return path;
    }
}
