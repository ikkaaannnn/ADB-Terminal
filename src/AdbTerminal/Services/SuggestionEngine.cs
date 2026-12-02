using System.IO;
using System.Text.RegularExpressions;
using AdbTerminal.Models;

namespace AdbTerminal.Services;

public static class SuggestionEngine
{
    private static readonly Regex TokenRegex = new(@"""[^""]*""?|'[^']*'?|\S+", RegexOptions.Compiled);

    public static SuggestionResult GetSuggestions(string buffer)
    {
        if (string.IsNullOrEmpty(buffer) || !buffer.StartsWith('/'))
        {
            return new SuggestionResult
            {
                TokenStart = buffer?.Length ?? 0,
                TokenLength = 0
            };
        }

        var matches = TokenRegex.Matches(buffer);
        var tokens = matches.Select(m => m.Value).ToList();
        var hasTrailingSpace = char.IsWhiteSpace(buffer[^1]);

        int activeIdx;
        int tokenStart;
        int tokenLen;
        string prefix;

        if (hasTrailingSpace)
        {
            activeIdx = tokens.Count;
            tokenStart = buffer.Length;
            tokenLen = 0;
            prefix = string.Empty;
        }
        else
        {
            activeIdx = Math.Max(0, tokens.Count - 1);
            var last = matches[^1];
            tokenStart = last.Index;
            tokenLen = last.Length;
            prefix = last.Value;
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

        void AddCommandList(string word)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var combined = new List<(string Cmd, string Desc)>();
            foreach (var entry in HelpCatalog.Entries)
            {
                if (entry.Command.StartsWith(word, StringComparison.OrdinalIgnoreCase) && seen.Add(entry.Command))
                {
                    combined.Add((entry.Command, entry.Desc));
                }
            }
            foreach (var alias in HelpCatalog.AliasMap)
            {
                if (alias.Key.StartsWith(word, StringComparison.OrdinalIgnoreCase) && seen.Add(alias.Key))
                {
                    combined.Add((alias.Key, $"Alias untuk {alias.Value}"));
                }
            }
            foreach (var item in combined.OrderBy(c => c.Cmd, StringComparer.OrdinalIgnoreCase))
            {
                AddItem(item.Cmd, item.Desc);
            }
        }

        if (activeIdx == 0)
        {
            AddCommandList(prefix);
        }
        else
        {
            var cmd = ResolveCommandName(tokens[0]);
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
                        var helpPool = new List<string> { "all" };
                        helpPool.AddRange(Enumerable.Range(1, HelpCatalog.TotalPages).Select(i => i.ToString()));
                        helpPool.AddRange(HelpCatalog.Entries.Select(e => e.Command));
                        helpPool.AddRange(HelpCatalog.AliasMap.Keys);

                        foreach (var hp in helpPool)
                        {
                            if (!hp.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                            string tip;
                            if (hp == "all")
                                tip = "Tampilkan semua perintah per kategori";
                            else if (HelpCatalog.AliasMap.TryGetValue(hp, out var aliasTarget))
                                tip = $"Alias untuk {aliasTarget}";
                            else if (HelpCatalog.TryResolve(hp, out var hEntry) && hEntry is not null && hp.StartsWith('/'))
                                tip = hEntry.Desc;
                            else
                                tip = $"Halaman bantuan {hp}";
                            AddItem(hp, tip);
                        }
                        break;
                    default:
                        if (HelpCatalog.TryResolve(cmd, out var entry) && entry is not null)
                        {
                            foreach (var sub in entry.Subs)
                            {
                                var wordKey = sub.Key.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
                                if (wordKey.StartsWith('<') || wordKey.StartsWith('[')) continue;
                                if (wordKey.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                                {
                                    AddItem(wordKey, sub.Value);
                                }
                            }
                        }
                        break;
                }
            }
            else if (activeIdx == 2)
            {
                var arg1 = tokens[1].ToLowerInvariant();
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
                            "anim" => new[] { "0", "0.5", "1", "1.5", "2" },
                            "airplane" => new[] { "on", "off", "true", "false" },
                            "wifi" => new[] { "enable", "disable", "on", "off" },
                            "data" => new[] { "enable", "disable", "on", "off" },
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
                            foreach (var sc in new[] { "all", "3rd", "system" })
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
                            var keys = new (string Key, string Tip)[]
                            {
                                ("home", "Keyevent 3 (Home)"),
                                ("back", "Keyevent 4 (Back)"),
                                ("power", "Keyevent 26 (Power)"),
                                ("volup", "Keyevent 24 (Volume Up)"),
                                ("voldown", "Keyevent 25 (Volume Down)"),
                                ("enter", "Keyevent 66 (Enter)"),
                                ("menu", "Keyevent 82 (Menu)")
                            };
                            foreach (var (k, tip) in keys)
                            {
                                if (k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                                {
                                    AddItem(k, tip);
                                }
                            }
                        }
                        break;
                    case "/twrp":
                        if (arg1 == "wipe")
                        {
                            var wipeOpts = new (string Key, string Tip)[]
                            {
                                ("both", "Wipe cache dan dalvik"),
                                ("cache", "Wipe cache saja"),
                                ("dalvik", "Wipe dalvik saja")
                            };
                            foreach (var (k, tip) in wipeOpts)
                            {
                                if (k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                                {
                                    AddItem(k, tip);
                                }
                            }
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
                if (cmd == "/execute" && tokens[2].Equals("run", StringComparison.OrdinalIgnoreCase))
                {
                    AddCommandList(prefix);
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
        var isPackageFile = Regex.IsMatch(insert, @"\.(apk|zip|xapk|apkm|apks)$", RegexOptions.IgnoreCase);
        var needsSpace = string.IsNullOrEmpty(after)
                      && !isFolder
                      && !isPackageFile;
        return needsSpace ? $"{before}{insert} {after}" : $"{before}{insert}{after}";
    }

    private static string ResolveCommandName(string raw)
    {
        var lc = raw.ToLowerInvariant();
        return HelpCatalog.AliasMap.TryGetValue(lc, out var resolved) ? resolved : lc;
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
                        var patterns = filePattern.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                        var files = patterns
                            .SelectMany(pat => Directory.EnumerateFiles(wsPath, pat))
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase);

                        foreach (var f in files)
                        {
                            var name = Path.GetFileName(f);
                            if (!name.StartsWith(cleanPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                            AddUnique(FormatCandidate(wsLabel, name, trailingSlash: false), wsLabel);
                        }
                    }

                    foreach (var d in Directory.EnumerateDirectories(wsPath).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                    {
                        var dirName = Path.GetFileName(d);
                        if (string.IsNullOrEmpty(dirName) || dirName.StartsWith('.')) continue;
                        if (!dirName.StartsWith(cleanPrefix, StringComparison.OrdinalIgnoreCase)) continue;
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

            // 1. Subfolder terlebih dahulu (memudahkan navigasi folder)
            foreach (var dir in Directory.EnumerateDirectories(searchDir).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
            {
                var dirName = Path.GetFileName(dir);
                if (string.IsNullOrEmpty(dirName) || dirName.StartsWith('.')) continue;
                if (!dirName.StartsWith(namePrefix, StringComparison.OrdinalIgnoreCase)) continue;

                var candidate = $"{dirPart}{dirName}{Path.DirectorySeparatorChar}";
                addItem(FormatInsert(candidate, isDir: true), "Folder (Tab untuk buka isi)");
            }

            // 2. File yang cocok di dalam folder tersebut (mendukung multi-pattern dipisah ';')
            if (includeFiles && !string.IsNullOrEmpty(filePattern))
            {
                var patterns = filePattern.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var matchedFiles = patterns
                    .SelectMany(pat => Directory.EnumerateFiles(searchDir, pat))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase);

                foreach (var file in matchedFiles)
                {
                    var fileName = Path.GetFileName(file);
                    if (!fileName.StartsWith(namePrefix, StringComparison.OrdinalIgnoreCase)) continue;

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
