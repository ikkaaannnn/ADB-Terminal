using System.IO;
using System.Text.RegularExpressions;
using AdbTerminal.Models;

namespace AdbTerminal.Services;

public sealed class CommandDispatcher
{
    private static readonly Regex TokenRegex = new(@"""([^""]*)""?|'([^']*)'?|(\S+)", RegexOptions.Compiled);
    private static readonly Regex InvalidSerialCharRegex = new(@"[:\\/*?<>|]", RegexOptions.Compiled);

    private static readonly string CurrentUser =
        string.IsNullOrWhiteSpace(Environment.UserName) ? "Player" : Environment.UserName;

    private static readonly Dictionary<string, string> KeyMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["home"] = "3",
        ["back"] = "4",
        ["power"] = "26",
        ["volup"] = "24",
        ["voldown"] = "25",
        ["enter"] = "66",
        ["menu"] = "82"
    };

    private readonly AdbRunner _adb;

    public CommandDispatcher(AdbRunner adb)
    {
        _adb = adb;
    }

    public static List<string> SplitCommandLine(string text)
    {
        var list = new List<string>();
        if (string.IsNullOrWhiteSpace(text)) return list;

        foreach (Match m in TokenRegex.Matches(text))
        {
            if (m.Groups[1].Success) list.Add(m.Groups[1].Value);
            else if (m.Groups[2].Success) list.Add(m.Groups[2].Value);
            else list.Add(m.Groups[3].Value);
        }
        return list;
    }

    public async Task ExecuteLineAsync(
        string line,
        Action<ChatLine> emit,
        Action onClearChat,
        Action onExit,
        string? targetSerial = null,
        CancellationToken ct = default)
    {
        var trimmed = (line ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(trimmed)) return;

        var ts = DateTime.Now.ToString("HH:mm:ss");

        // Normal Terminal Behavior: Allow running commands directly with or without leading '/'
        if (!trimmed.StartsWith('/'))
        {
            var rawTokens = SplitCommandLine(trimmed);
            if (rawTokens.Count > 0)
            {
                var first = rawTokens[0].ToLowerInvariant();

                if (first == "adb")
                {
                    if (rawTokens.Count == 1 || (rawTokens.Count == 2 && rawTokens[1].Equals("devices", StringComparison.OrdinalIgnoreCase)))
                    {
                        trimmed = "/dev list";
                    }
                    else if (rawTokens.Count >= 2 && rawTokens[1].Equals("shell", StringComparison.OrdinalIgnoreCase))
                    {
                        var shellSub = string.Join(" ", rawTokens.Skip(2));
                        trimmed = string.IsNullOrEmpty(shellSub) ? "/execute @s run /" : $"/execute @s run /{shellSub}";
                    }
                    else if (rawTokens.Count >= 2 && rawTokens[1].Equals("install", StringComparison.OrdinalIgnoreCase))
                    {
                        var instArgs = string.Join(" ", rawTokens.Skip(2));
                        trimmed = $"/install {instArgs}";
                    }
                    else if (rawTokens.Count >= 2 && rawTokens[1].Equals("push", StringComparison.OrdinalIgnoreCase))
                    {
                        var pushArgs = string.Join(" ", rawTokens.Skip(2));
                        trimmed = $"/file push {pushArgs}";
                    }
                    else if (rawTokens.Count >= 2 && rawTokens[1].Equals("pull", StringComparison.OrdinalIgnoreCase))
                    {
                        var pullArgs = string.Join(" ", rawTokens.Skip(2));
                        trimmed = $"/file pull {pullArgs}";
                    }
                    else if (rawTokens.Count >= 2 && rawTokens[1].Equals("reboot", StringComparison.OrdinalIgnoreCase))
                    {
                        var rebArgs = string.Join(" ", rawTokens.Skip(2));
                        trimmed = $"/reboot {rebArgs}";
                    }
                    else if (rawTokens.Count >= 2 && rawTokens[1].Equals("logcat", StringComparison.OrdinalIgnoreCase))
                    {
                        var logArgs = string.Join(" ", rawTokens.Skip(2));
                        trimmed = $"/log {logArgs}";
                    }
                    else
                    {
                        // Direct raw ADB command execution
                        var adbArgs = string.Join(" ", rawTokens.Skip(1));
                        var tag = string.IsNullOrEmpty(targetSerial) ? "[ADB]" : $"[{targetSerial}]";
                        emit(ChatLine.Single($"{tag} adb {adbArgs}", ChatColor.Cyan));
                        if (!string.IsNullOrEmpty(targetSerial))
                        {
                            adbArgs = $"-s {targetSerial} {adbArgs}";
                        }
                        await _adb.RunAdbAsync(adbArgs, emit, ct).ConfigureAwait(false);
                        return;
                    }
                }
                else if (first == "fastboot")
                {
                    var fbArgs = string.Join(" ", rawTokens.Skip(1));
                    trimmed = $"/fastboot {fbArgs}";
                }
                else if (first is "merge" or "xapk")
                {
                    var mArgs = string.Join(" ", rawTokens.Skip(1));
                    trimmed = $"/apkeditor m {mArgs}";
                }
                else if (first == "decompile")
                {
                    var dArgs = string.Join(" ", rawTokens.Skip(1));
                    trimmed = $"/apkeditor d {dArgs}";
                }
                else if (first is "recompile" or "build")
                {
                    var bArgs = string.Join(" ", rawTokens.Skip(1));
                    trimmed = $"/apkeditor b {bArgs}";
                }
                else if (first == "sign")
                {
                    var sArgs = string.Join(" ", rawTokens.Skip(1));
                    trimmed = $"/apksigner sign {sArgs}";
                }
                else if (first == "apkeditor")
                {
                    var edArgs = string.Join(" ", rawTokens.Skip(1));
                    trimmed = $"/apkeditor {edArgs}";
                }
                else if (first == "apktool")
                {
                    var toolArgs = string.Join(" ", rawTokens.Skip(1));
                    trimmed = $"/apktool {toolArgs}";
                }
                else if (first == "apksigner")
                {
                    var sigArgs = string.Join(" ", rawTokens.Skip(1));
                    trimmed = $"/apksigner {sigArgs}";
                }
                else if (first == "tools")
                {
                    trimmed = "/tools";
                }
                else
                {
                    var testSlash = "/" + trimmed;
                    var testTokens = SplitCommandLine(testSlash);
                    if (testTokens.Count > 0)
                    {
                        var testCmd = testTokens[0].ToLowerInvariant();
                        if (HelpCatalog.Entries.Any(e => e.Command.Equals(testCmd, StringComparison.OrdinalIgnoreCase)) ||
                            HelpCatalog.AliasMap.ContainsKey(testCmd))
                        {
                            trimmed = testSlash;
                        }
                        else
                        {
                            // Pass to raw ADB / shell execution
                            var tag = string.IsNullOrEmpty(targetSerial) ? "[ADB]" : $"[{targetSerial}]";
                            emit(ChatLine.Single($"{tag} adb {trimmed}", ChatColor.Cyan));
                            var rawAdbArgs = string.IsNullOrEmpty(targetSerial) ? trimmed : $"-s {targetSerial} {trimmed}";
                            await _adb.RunAdbAsync(rawAdbArgs, emit, ct).ConfigureAwait(false);
                            return;
                        }
                    }
                }
            }
        }

        var tokens = SplitCommandLine(trimmed);
        if (tokens.Count == 0) return;

        var firstToken = tokens[0];
        if (firstToken.Equals("/clear-chat", StringComparison.OrdinalIgnoreCase))
        {
            onClearChat();
            return;
        }
        if (firstToken.Equals("/exit", StringComparison.OrdinalIgnoreCase))
        {
            onExit();
            return;
        }

        if (targetSerial is null)
        {
            emit(ChatLine.Of(
                new ChatSegment($"[{ts}] ", ChatColor.DarkGray),
                new ChatSegment($"<{CurrentUser}> ", ChatColor.Cyan),
                new ChatSegment(trimmed, ChatColor.DarkGray)));
        }

        await ExecuteTokensAsync(tokens, trimmed, emit, onClearChat, onExit, targetSerial, ct).ConfigureAwait(false);
    }

    private async Task ExecuteTokensAsync(
        List<string> tokens,
        string rawLine,
        Action<ChatLine> emit,
        Action onClearChat,
        Action onExit,
        string? targetSerial,
        CancellationToken ct)
    {
        var cmd = tokens[0].ToLowerInvariant();
        if (HelpCatalog.AliasMap.TryGetValue(cmd, out var aliased))
        {
            cmd = aliased;
        }

        string? Arg(int index) => index < tokens.Count ? tokens[index] : null;
        var tag = string.IsNullOrEmpty(targetSerial) ? "[ADB]" : $"[ADB:{targetSerial}]";
        void Log(string msg, ChatColor color = ChatColor.Gray) => emit(ChatLine.Single($"{tag} {msg}", color));
        void Err(string msg, string? preview = null) => EmitError(emit, msg, preview);

        switch (cmd)
        {
            case "/help":
                foreach (var l in HelpCatalog.RenderHelp(Arg(1))) emit(l);
                break;

            case "/say":
                if (tokens.Count < 2)
                {
                    Err("Expected pesan untuk '/say <pesan>'", "/say ");
                    return;
                }
                emit(ChatLine.Of(
                    new ChatSegment("[Server] ", ChatColor.Magenta),
                    new ChatSegment(JoinArgs(tokens, 1), ChatColor.White)));
                break;

            case "/stop":
                _adb.StopActiveProcess();
                Log("Sinyal stop dikirim.", ChatColor.Yellow);
                break;

            case "/clear-chat":
                onClearChat();
                break;

            case "/exit":
                onExit();
                break;

            case "/execute":
                await HandleExecuteAsync(tokens, emit, onClearChat, onExit, Err, ct).ConfigureAwait(false);
                break;

            case "/dev":
                await HandleDevAsync(Arg(1) ?? "list", Arg(2), targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
                break;

            case "/app":
                await HandleAppAsync(SliceArgs(tokens, 1), targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
                break;

            case "/install":
                await HandleAppAsync(new List<string>(2) { "install", Arg(1) ?? string.Empty }, targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
                break;

            case "/list":
            {
                var subTokens = new List<string>(3) { "list", Arg(1) ?? "all" };
                if (Arg(2) is { } flt) subTokens.Add(flt);
                await HandleAppAsync(subTokens, targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
                break;
            }

            case "/clear":
                await HandleAppAsync(new List<string>(2) { "clear", Arg(1) ?? string.Empty }, targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
                break;

            case "/kill":
                await HandleAppAsync(new List<string>(2) { "kill", Arg(1) ?? string.Empty }, targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
                break;

            case "/battery":
                await HandleBatteryAsync(Arg(1) ?? "info", Arg(2), targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
                break;

            case "/stats":
                await HandleStatsAsync(Arg(1), Arg(2), targetSerial, emit, Err, ct).ConfigureAwait(false);
                break;

            case "/screen":
                await HandleScreenAsync(Arg(1), Arg(2), targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
                break;

            case "/input":
                await HandleInputAsync(SliceArgs(tokens, 1), targetSerial, emit, Err, ct).ConfigureAwait(false);
                break;

            case "/file":
                await HandleFileAsync(SliceArgs(tokens, 1), targetSerial, emit, Err, ct).ConfigureAwait(false);
                break;

            case "/cd":
                HandleCd(tokens.Count > 1 ? JoinArgs(tokens, 1) : null, Log, Err);
                break;

            case "/gamerule":
                await HandleGameruleAsync(Arg(1), Arg(2), targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
                break;

            case "/reboot":
                await HandleRebootAsync(Arg(1) ?? "system", targetSerial, emit, Err, ct).ConfigureAwait(false);
                break;

            case "/log":
                await HandleLogAsync(Arg(1) ?? "show", Arg(2), targetSerial, emit, Log, ct).ConfigureAwait(false);
                break;

            case "/sideload":
                await HandleSideloadAsync(SliceArgs(tokens, 1), targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
                break;

            case "/twrp":
                await HandleTwrpAsync(SliceArgs(tokens, 1), targetSerial, emit, Err, ct).ConfigureAwait(false);
                break;

            case "/apkeditor":
                await HandleApkEditorAsync(SliceArgs(tokens, 1), emit, Err, ct).ConfigureAwait(false);
                break;

            case "/apktool":
                await HandleApktoolAsync(SliceArgs(tokens, 1), emit, Err, ct).ConfigureAwait(false);
                break;

            case "/apksigner":
                await HandleApkSignerAsync(SliceArgs(tokens, 1), emit, Err, ct).ConfigureAwait(false);
                break;

            case "/fastboot":
                await HandleFastbootAsync(SliceArgs(tokens, 1), targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
                break;

            case "/tools":
                HandleTools(emit);
                break;

            default:
                Err($"Unknown command '{tokens[0]}'. Ketik '/help' untuk daftar perintah.", rawLine);
                break;
        }
    }

    private async Task HandleExecuteAsync(
        List<string> tokens,
        Action<ChatLine> emit,
        Action onClearChat,
        Action onExit,
        Action<string, string?> err,
        CancellationToken ct)
    {
        if (tokens.Count < 4 || !tokens[2].Equals("run", StringComparison.OrdinalIgnoreCase))
        {
            err(
                "Expected '/execute <@a|@s|@usb|@wifi|@d:serial> run <command> [args...]'",
                string.Join(" ", tokens.Take(3)));
            return;
        }

        var selector = tokens[1];
        var subCmd = tokens[3].StartsWith('/') ? tokens[3] : $"/{tokens[3]}";
        var subTokens = new List<string>(tokens.Count - 3) { subCmd };
        for (var i = 4; i < tokens.Count; i++) subTokens.Add(tokens[i]);

        if (!HelpCatalog.TryResolve(subCmd, out _))
        {
            err($"Unknown command '{tokens[3]}'", $"/execute {selector} run {tokens[3]}");
            return;
        }

        var subRawLine = string.Join(" ", subTokens);

        if (selector.Equals("@s", StringComparison.OrdinalIgnoreCase))
        {
            await ExecuteTokensAsync(subTokens, subRawLine, emit, onClearChat, onExit, null, ct).ConfigureAwait(false);
            return;
        }

        List<string> targets;
        if (selector.StartsWith("@d:", StringComparison.OrdinalIgnoreCase))
        {
            var serial = selector[3..];
            if (string.IsNullOrWhiteSpace(serial))
            {
                err("Expected serial setelah '@d:'", $"/execute {selector}");
                return;
            }
            targets = new List<string>(1) { serial };
        }
        else
        {
            var selectorKey = selector.ToLowerInvariant();
            if (selectorKey is not ("@a" or "@usb" or "@wifi"))
            {
                err(
                    $"Unknown selector '{selector}'. Gunakan @a, @s, @usb, @wifi, atau @d:<serial>",
                    $"/execute {selector}");
                return;
            }

            var devices = await _adb.GetConnectedDevicesAsync(ct).ConfigureAwait(false);
            targets = selectorKey switch
            {
                "@a" => devices,
                "@usb" => devices.Where(d => !d.Contains(':')).ToList(),
                "@wifi" => devices.Where(d => d.Contains(':')).ToList(),
                _ => new List<string>()
            };
        }

        if (targets.Count == 0)
        {
            err($"No entity/device was found matching '{selector}'", $"/execute {selector}");
            return;
        }

        foreach (var serial in targets)
        {
            if (ct.IsCancellationRequested) break;
            emit(ChatLine.Single($"[ADB:{serial}] Menjalankan {subCmd} pada target '{serial}'...", ChatColor.Cyan));
            await ExecuteTokensAsync(subTokens, subRawLine, emit, onClearChat, onExit, serial, ct).ConfigureAwait(false);
        }
    }

    private async Task HandleDevAsync(
        string action,
        string? arg1,
        string? targetSerial,
        Action<ChatLine> emit,
        Action<string, ChatColor> log,
        Action<string, string?> err,
        CancellationToken ct)
    {
        switch (action.ToLowerInvariant())
        {
            case "list":
                await _adb.RunAdbAsync(new[] { "devices", "-l" }, null, emit, ct).ConfigureAwait(false);
                break;
            case "wifi":
                if (string.IsNullOrWhiteSpace(arg1)) { err("Expected IP address", "/dev wifi "); return; }
                var tcpCode = await _adb.RunAdbAsync(new[] { "tcpip", "5555" }, targetSerial, emit, ct).ConfigureAwait(false);
                if (tcpCode == 0 && !ct.IsCancellationRequested)
                {
                    await _adb.RunAdbAsync(new[] { "connect", $"{arg1}:5555" }, null, emit, ct).ConfigureAwait(false);
                }
                break;
            case "pair":
                if (string.IsNullOrWhiteSpace(arg1)) { err("Expected host:port", "/dev pair "); return; }
                await _adb.RunAdbAsync(new[] { "pair", arg1 }, null, emit, ct).ConfigureAwait(false);
                break;
            case "connect":
                if (string.IsNullOrWhiteSpace(arg1)) { err("Expected host:port", "/dev connect "); return; }
                await _adb.RunAdbAsync(new[] { "connect", arg1 }, null, emit, ct).ConfigureAwait(false);
                break;
            case "disconnect":
                var discArgs = string.IsNullOrWhiteSpace(arg1) ? new[] { "disconnect" } : new[] { "disconnect", arg1 };
                await _adb.RunAdbAsync(discArgs, null, emit, ct).ConfigureAwait(false);
                break;
            case "reload":
                log("Reloading ADB server...", ChatColor.Yellow);
                await _adb.RunAdbAsync(new[] { "kill-server" }, null, emit, ct).ConfigureAwait(false);
                if (ct.IsCancellationRequested) return;
                var startCode = await _adb.RunAdbAsync(new[] { "start-server" }, null, emit, ct).ConfigureAwait(false);
                if (startCode == 0) log("ADB server siap!", ChatColor.Green);
                break;
            case "path":
            {
                var (slDir, inDir, pushDir, pullDir, ssDir) = AdbRunner.GetAdbWorkspaceDirs();
                log($"Platform Tools aktif : {_adb.AdbSourceLabel}", ChatColor.Cyan);
                log($"ADB Sideload folder  : {slDir}", ChatColor.Gray);
                log($"ADB Install folder   : {inDir}", ChatColor.Gray);
                log($"ADB Push folder      : {pushDir}", ChatColor.Gray);
                log($"ADB Pull folder      : {pullDir}", ChatColor.Gray);
                log($"ADB Screenshot folder: {ssDir}", ChatColor.Gray);
                await _adb.RunAdbAsync(new[] { "version" }, null, emit, ct).ConfigureAwait(false);
                break;
            }
            default:
                err($"Unknown subcommand '{action}'", $"/dev {action}");
                break;
        }
    }

    private async Task HandleAppAsync(
        List<string> args,
        string? targetSerial,
        Action<ChatLine> emit,
        Action<string, ChatColor> log,
        Action<string, string?> err,
        CancellationToken ct)
    {
        if (args.Count == 0)
        {
            err("Incomplete command. Gunakan '/help /app' untuk daftar subcommand.", "/app");
            return;
        }

        var action = args[0].ToLowerInvariant();
        string? A(int idx) => idx < args.Count && !string.IsNullOrEmpty(args[idx]) ? args[idx] : null;

        switch (action)
        {
            case "install":
                if (A(1) is not { } apk) { err("Expected file APK", "/app install "); return; }
                await _adb.RunAdbAsync(new[] { "install", "-r", ResolveApkInstallPath(apk) }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "downgrade":
                if (A(1) is not { } dApk) { err("Expected file APK", "/app downgrade "); return; }
                await _adb.RunAdbAsync(new[] { "install", "-r", "-d", ResolveApkInstallPath(dApk) }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "multi":
            {
                if (args.Count < 2) { err("Expected daftar file APK", "/app multi "); return; }
                var multiArgs = new List<string>(args.Count) { "install-multiple" };
                for (var i = 1; i < args.Count; i++) multiArgs.Add(ResolveApkInstallPath(args[i]));
                await _adb.RunAdbAsync(multiArgs, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            }
            case "uninstall":
                if (A(1) is not { } uPkg) { err("Expected package name", "/app uninstall "); return; }
                var uArgs = string.Equals(A(2), "keep", StringComparison.OrdinalIgnoreCase)
                    ? new[] { "uninstall", "-k", uPkg }
                    : new[] { "uninstall", uPkg };
                await _adb.RunAdbAsync(uArgs, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "list":
            {
                var scope = (A(1) ?? "all").ToLowerInvariant();
                var filter = A(2);
                string[] pmArgs;
                if (scope == "all") pmArgs = new[] { "shell", "pm", "list", "packages" };
                else if (scope == "3rd") pmArgs = new[] { "shell", "pm", "list", "packages", "-3" };
                else if (scope == "system") pmArgs = new[] { "shell", "pm", "list", "packages", "-s" };
                else
                {
                    filter = A(1);
                    pmArgs = new[] { "shell", "pm", "list", "packages" };
                }

                var (_, stdout, stderr) = await _adb.RunAdbCaptureAsync(pmArgs, targetSerial, ct).ConfigureAwait(false);
                foreach (var e in stderr) emit(ChatLine.Single(e, ChatColor.Red));
                foreach (var line in stdout)
                {
                    if (string.IsNullOrEmpty(filter) || line.Contains(filter, StringComparison.OrdinalIgnoreCase))
                    {
                        emit(ChatLine.Single(line, ChatColor.White));
                    }
                }
                break;
            }
            case "clear":
                if (A(1) is not { } cPkg) { err("Expected package name", "/app clear "); return; }
                await _adb.RunAdbAsync(new[] { "shell", "pm", "clear", cPkg }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "debloat":
                if (A(1) is not { } dbPkg) { err("Expected package name", "/app debloat "); return; }
                await _adb.RunAdbAsync(new[] { "shell", "pm", "disable-user", "--user", "0", dbPkg }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "enable":
                if (A(1) is not { } enPkg) { err("Expected package name", "/app enable "); return; }
                await _adb.RunAdbAsync(new[] { "shell", "pm", "enable", enPkg }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "path":
                if (A(1) is not { } pPkg) { err("Expected package name", "/app path "); return; }
                await _adb.RunAdbAsync(new[] { "shell", "pm", "path", pPkg }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "grant":
                if (A(1) is not { } gPkg || A(2) is not { } gPerm) { err("Expected <pkg> <permission>", $"/app grant {A(1)} {A(2)}"); return; }
                var gCode = await _adb.RunAdbAsync(new[] { "shell", "pm", "grant", gPkg, gPerm }, targetSerial, emit, ct).ConfigureAwait(false);
                if (gCode == 0) log($"Granted '{gPerm}' to {gPkg}", ChatColor.Green);
                break;
            case "revoke":
                if (A(1) is not { } rPkg || A(2) is not { } rPerm) { err("Expected <pkg> <permission>", $"/app revoke {A(1)} {A(2)}"); return; }
                var rCode = await _adb.RunAdbAsync(new[] { "shell", "pm", "revoke", rPkg, rPerm }, targetSerial, emit, ct).ConfigureAwait(false);
                if (rCode == 0) log($"Revoked '{rPerm}' from {rPkg}", ChatColor.Yellow);
                break;
            case "open":
                if (A(1) is not { } comp) { err("Expected component (pkg/activity)", "/app open "); return; }
                await _adb.RunAdbAsync(new[] { "shell", "am", "start", "-n", comp }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "kill":
                if (A(1) is not { } kTarget) { err("Expected <pkg> atau @a", "/app kill "); return; }
                if (kTarget.Equals("@a", StringComparison.OrdinalIgnoreCase))
                {
                    var kc = await _adb.RunAdbAsync(new[] { "shell", "am", "kill-all" }, targetSerial, emit, ct).ConfigureAwait(false);
                    if (kc == 0) log("Killed all background processes", ChatColor.Green);
                }
                else
                {
                    var kc = await _adb.RunAdbAsync(new[] { "shell", "am", "force-stop", kTarget }, targetSerial, emit, ct).ConfigureAwait(false);
                    if (kc == 0) log($"Killed {kTarget}", ChatColor.Green);
                }
                break;
            default:
                err($"Unknown subcommand '{action}'", $"/app {action}");
                break;
        }
    }

    private async Task HandleBatteryAsync(
        string action,
        string? level,
        string? targetSerial,
        Action<ChatLine> emit,
        Action<string, ChatColor> log,
        Action<string, string?> err,
        CancellationToken ct)
    {
        switch (action.ToLowerInvariant())
        {
            case "info":
                await _adb.RunAdbAsync(new[] { "shell", "dumpsys", "battery" }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "set":
                if (string.IsNullOrWhiteSpace(level) || !int.TryParse(level, out var num) || num < 0 || num > 100)
                {
                    err("Expected angka level (0-100)", $"/battery set {level}");
                    return;
                }
                var sc = await _adb.RunAdbAsync(new[] { "shell", "dumpsys", "battery", "set", "level", level }, targetSerial, emit, ct).ConfigureAwait(false);
                if (sc == 0) log($"Set battery level to {level}%", ChatColor.Green);
                break;
            case "reset":
                var rc = await _adb.RunAdbAsync(new[] { "shell", "dumpsys", "battery", "reset" }, targetSerial, emit, ct).ConfigureAwait(false);
                if (rc == 0) log("Battery status di-reset ke kondisi asli", ChatColor.Green);
                break;
            default:
                err($"Unknown subcommand '{action}'", $"/battery {action}");
                break;
        }
    }

    private async Task HandleStatsAsync(
        string? metric,
        string? arg1,
        string? targetSerial,
        Action<ChatLine> emit,
        Action<string, string?> err,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(metric))
        {
            err("Expected metric (ram, fps, cpu, prop)", "/stats ");
            return;
        }

        switch (metric.ToLowerInvariant())
        {
            case "ram":
                if (string.IsNullOrWhiteSpace(arg1)) { err("Expected package name", "/stats ram "); return; }
                await _adb.RunAdbAsync(new[] { "shell", "dumpsys", "meminfo", arg1 }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "fps":
                if (string.IsNullOrWhiteSpace(arg1)) { err("Expected package name", "/stats fps "); return; }
                await _adb.RunAdbAsync(new[] { "shell", "dumpsys", "gfxinfo", arg1 }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "cpu":
                await _adb.RunAdbAsync(new[] { "shell", "top", "-n", "1" }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "prop":
                var propArgs = string.IsNullOrWhiteSpace(arg1)
                    ? new[] { "shell", "getprop" }
                    : new[] { "shell", "getprop", arg1 };
                await _adb.RunAdbAsync(propArgs, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            default:
                err($"Unknown metric '{metric}'. Pilih: ram, fps, cpu, prop", $"/stats {metric}");
                break;
        }
    }

    private async Task HandleScreenAsync(
        string? action,
        string? arg1,
        string? targetSerial,
        Action<ChatLine> emit,
        Action<string, ChatColor> log,
        Action<string, string?> err,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(action))
        {
            err("Expected subcommand (res, dpi, ss, rec)", "/screen ");
            return;
        }

        switch (action.ToLowerInvariant())
        {
            case "res":
                var resArgs = string.IsNullOrWhiteSpace(arg1)
                    ? new[] { "shell", "wm", "size" }
                    : new[] { "shell", "wm", "size", arg1 };
                await _adb.RunAdbAsync(resArgs, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "dpi":
                var dpiArgs = string.IsNullOrWhiteSpace(arg1)
                    ? new[] { "shell", "wm", "density" }
                    : new[] { "shell", "wm", "density", arg1 };
                await _adb.RunAdbAsync(dpiArgs, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "ss":
            {
                var ssDir = AdbRunner.GetAdbWorkspaceDirs().ScreenshotDir;
                var suffix = string.IsNullOrEmpty(targetSerial)
                    ? string.Empty
                    : "_" + InvalidSerialCharRegex.Replace(targetSerial, "_");
                var filePath = Path.Combine(ssDir, $"ss_{DateTime.Now:yyyyMMdd_HHmmss}{suffix}.png");
                var (ok, error) = await _adb.CaptureScreenshotAsync(targetSerial, filePath, ct).ConfigureAwait(false);
                if (ok) log($"Screenshot tersimpan: {filePath}", ChatColor.Green);
                else log($"Screenshot gagal: {error}", ChatColor.Red);
                break;
            }
            case "rec":
            {
                var name = string.IsNullOrWhiteSpace(arg1) ? "adb_rec.mp4" : arg1;
                log($"Merekam layar ke /sdcard/{name} (Klik STOP atau ketik /stop untuk berhenti)...", ChatColor.Yellow);
                await _adb.RunAdbAsync(new[] { "shell", "screenrecord", $"/sdcard/{name}" }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            }
            default:
                err($"Unknown subcommand '{action}'. Pilih: res, dpi, ss, rec", $"/screen {action}");
                break;
        }
    }

    private async Task HandleInputAsync(
        List<string> args,
        string? targetSerial,
        Action<ChatLine> emit,
        Action<string, string?> err,
        CancellationToken ct)
    {
        if (args.Count == 0)
        {
            err("Expected subcommand /input", "/input ");
            return;
        }

        var action = args[0].ToLowerInvariant();
        switch (action)
        {
            case "tap":
                if (args.Count < 3) { err("Expected <x> <y>", $"/input tap {JoinArgs(args, 1)}"); return; }
                await _adb.RunAdbAsync(new[] { "shell", "input", "tap", args[1], args[2] }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "swipe":
                if (args.Count < 5) { err("Expected <x1> <y1> <x2> <y2> [ms]", $"/input swipe {JoinArgs(args, 1)}"); return; }
                var ms = args.Count >= 6 ? args[5] : "300";
                await _adb.RunAdbAsync(new[] { "shell", "input", "swipe", args[1], args[2], args[3], args[4], ms }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "text":
                if (args.Count < 2) { err("Expected teks", "/input text "); return; }
                var encoded = JoinArgs(args, 1).Replace(" ", "%s");
                await _adb.RunAdbAsync(new[] { "shell", "input", "text", encoded }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "key":
                if (args.Count < 2) { err("Expected kode tombol atau nama (home/back/power/...)", "/input key "); return; }
                var code = KeyMap.TryGetValue(args[1], out var mapped) ? mapped : args[1];
                await _adb.RunAdbAsync(new[] { "shell", "input", "keyevent", code }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "home":
                await _adb.RunAdbAsync(new[] { "shell", "input", "keyevent", "3" }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "back":
                await _adb.RunAdbAsync(new[] { "shell", "input", "keyevent", "4" }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "power":
                await _adb.RunAdbAsync(new[] { "shell", "input", "keyevent", "26" }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            default:
                err($"Unknown subcommand '{action}'", $"/input {action}");
                break;
        }
    }

    private async Task HandleFileAsync(
        List<string> args,
        string? targetSerial,
        Action<ChatLine> emit,
        Action<string, string?> err,
        CancellationToken ct)
    {
        if (args.Count == 0)
        {
            err("Expected subcommand (push, pull, ls, rm)", "/file ");
            return;
        }

        var action = args[0].ToLowerInvariant();
        string? A(int idx) => idx < args.Count && !string.IsNullOrEmpty(args[idx]) ? args[idx] : null;

        switch (action)
        {
            case "push":
            {
                if (A(1) is not { } rawSrc || A(2) is not { } dst) { err("Expected <src> <dst>", $"/file push {A(1)} {A(2)}"); return; }
                var pushDir = AdbRunner.GetAdbWorkspaceDirs().PushDir;
                var src = ResolveWithWorkspace(rawSrc, pushDir);
                await _adb.RunAdbAsync(new[] { "push", src, dst }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            }
            case "pull":
            {
                if (A(1) is not { } pSrc) { err("Expected <src> [dst]", "/file pull "); return; }
                var pDst = A(2) ?? AdbRunner.GetAdbWorkspaceDirs().PullDir;
                await _adb.RunAdbAsync(new[] { "pull", pSrc, pDst }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            }
            case "ls":
                await _adb.RunAdbAsync(new[] { "shell", "ls", "-la", A(1) ?? "/sdcard/" }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "rm":
                if (A(1) is not { } rmPath) { err("Expected <path>", "/file rm "); return; }
                await _adb.RunAdbAsync(new[] { "shell", "rm", "-rf", rmPath }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            default:
                err($"Unknown subcommand '{action}'. Pilih: push, pull, ls, rm", $"/file {action}");
                break;
        }
    }

    private async Task HandleGameruleAsync(
        string? rule,
        string? value,
        string? targetSerial,
        Action<ChatLine> emit,
        Action<string, ChatColor> log,
        Action<string, string?> err,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rule) || string.IsNullOrWhiteSpace(value))
        {
            err("Expected '/gamerule <anim|brightness|airplane|wifi|data> <value>'", $"/gamerule {rule} {value}");
            return;
        }

        var ruleLower = rule.ToLowerInvariant();
        switch (ruleLower)
        {
            case "anim":
            {
                var c1 = await _adb.RunAdbAsync(new[] { "shell", "settings", "put", "global", "window_animation_scale", value }, targetSerial, emit, ct).ConfigureAwait(false);
                if (c1 != 0 || ct.IsCancellationRequested) return;
                var c2 = await _adb.RunAdbAsync(new[] { "shell", "settings", "put", "global", "transition_animation_scale", value }, targetSerial, emit, ct).ConfigureAwait(false);
                if (c2 != 0 || ct.IsCancellationRequested) return;
                var c3 = await _adb.RunAdbAsync(new[] { "shell", "settings", "put", "global", "animator_duration_scale", value }, targetSerial, emit, ct).ConfigureAwait(false);
                if (c3 == 0) log($"Gamerule anim is now set to: {value}x", ChatColor.Green);
                break;
            }

            case "brightness":
            {
                var bc = await _adb.RunAdbAsync(new[] { "shell", "settings", "put", "system", "screen_brightness", value }, targetSerial, emit, ct).ConfigureAwait(false);
                if (bc == 0) log($"Gamerule brightness is now set to: {value}", ChatColor.Green);
                break;
            }

            case "airplane":
            {
                var v = value.ToLowerInvariant() switch
                {
                    "1" or "on" or "true" => "1",
                    "0" or "off" or "false" => "0",
                    _ => null
                };
                if (v is null) { err("Expected true/false/on/off/1/0", $"/gamerule airplane {value}"); return; }
                var ac = await _adb.RunAdbAsync(new[] { "shell", "settings", "put", "global", "airplane_mode_on", v }, targetSerial, emit, ct).ConfigureAwait(false);
                if (ac == 0) log($"Gamerule airplane is now set to: {value}", ChatColor.Green);
                break;
            }

            case "wifi":
            case "data":
            {
                var v = value.ToLowerInvariant() switch
                {
                    "enable" or "on" or "true" or "1" => "enable",
                    "disable" or "off" or "false" or "0" => "disable",
                    _ => null
                };
                if (v is null) { err("Expected enable/disable/on/off", $"/gamerule {rule} {value}"); return; }
                var sc = await _adb.RunAdbAsync(new[] { "shell", "svc", ruleLower, v }, targetSerial, emit, ct).ConfigureAwait(false);
                if (sc == 0) log($"Gamerule {ruleLower} is now set to: {v}", ChatColor.Green);
                break;
            }

            default:
                err($"Unknown gamerule '{rule}'", $"/gamerule {rule}");
                break;
        }
    }

    private async Task HandleRebootAsync(
        string mode,
        string? targetSerial,
        Action<ChatLine> emit,
        Action<string, string?> err,
        CancellationToken ct)
    {
        var lower = mode.ToLowerInvariant();
        switch (lower)
        {
            case "system":
                await _adb.RunAdbAsync(new[] { "reboot" }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "recovery":
            case "bootloader":
            case "edl":
                await _adb.RunAdbAsync(new[] { "reboot", lower }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            default:
                err($"Unknown reboot mode '{mode}'. Pilih: system, recovery, bootloader, edl", $"/reboot {mode}");
                break;
        }
    }

    private async Task HandleLogAsync(
        string action,
        string? filter,
        string? targetSerial,
        Action<ChatLine> emit,
        Action<string, ChatColor> log,
        CancellationToken ct)
    {
        switch (action.ToLowerInvariant())
        {
            case "show":
                log("Streaming logcat... (Klik STOP atau ketik /stop untuk berhenti)", ChatColor.Yellow);
                var showArgs = string.IsNullOrWhiteSpace(filter) ? new[] { "logcat" } : new[] { "logcat", filter };
                await _adb.RunAdbAsync(showArgs, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "error":
                log("Streaming logcat error (*:E)... (Klik STOP atau ketik /stop untuk berhenti)", ChatColor.Yellow);
                await _adb.RunAdbAsync(new[] { "logcat", "*:E" }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "clear":
                var cc = await _adb.RunAdbAsync(new[] { "logcat", "-c" }, targetSerial, emit, ct).ConfigureAwait(false);
                if (cc == 0) log("Logcat dibersihkan", ChatColor.Green);
                break;
            default:
                await _adb.RunAdbAsync(new[] { "logcat", action }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
        }
    }

    private async Task HandleTwrpAsync(
        List<string> args,
        string? targetSerial,
        Action<ChatLine> emit,
        Action<string, string?> err,
        CancellationToken ct)
    {
        if (args.Count == 0)
        {
            err("Expected subcommand TWRP", "/twrp");
            return;
        }

        var action = args[0].ToLowerInvariant();
        string? A(int idx) => idx < args.Count && !string.IsNullOrEmpty(args[idx]) ? args[idx] : null;

        switch (action)
        {
            case "sideload":
                await _adb.RunAdbAsync(new[] { "shell", "twrp", "sideload" }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "install":
                if (A(1) is not { } zipPath) { err("Expected path file ZIP di HP", "/twrp install "); return; }
                await _adb.RunAdbAsync(new[] { "shell", "twrp", "install", zipPath }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "wipe":
                var target = (A(1) ?? "both").ToLowerInvariant();
                if (target == "both")
                {
                    await _adb.RunAdbAsync(new[] { "shell", "twrp", "wipe", "cache" }, targetSerial, emit, ct).ConfigureAwait(false);
                    if (!ct.IsCancellationRequested)
                    {
                        await _adb.RunAdbAsync(new[] { "shell", "twrp", "wipe", "dalvik" }, targetSerial, emit, ct).ConfigureAwait(false);
                    }
                }
                else
                {
                    await _adb.RunAdbAsync(new[] { "shell", "twrp", "wipe", target }, targetSerial, emit, ct).ConfigureAwait(false);
                }
                break;
            case "backup":
                await _adb.RunAdbAsync(new[] { "shell", "twrp", "backup", "SDB", A(1) ?? "backup_adb" }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "restore":
                if (A(1) is not { } bakName) { err("Expected nama backup", "/twrp restore "); return; }
                await _adb.RunAdbAsync(new[] { "shell", "twrp", "restore", bakName }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "decrypt":
                if (A(1) is not { } pin) { err("Expected PIN/password", "/twrp decrypt "); return; }
                await _adb.RunAdbAsync(new[] { "shell", "twrp", "decrypt", pin }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "raw":
            {
                var rawArgs = new List<string>(args.Count + 1) { "shell", "twrp" };
                for (var i = 1; i < args.Count; i++) rawArgs.Add(args[i]);
                await _adb.RunAdbAsync(rawArgs, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            }
            default:
                err($"Unknown subcommand '{action}'", $"/twrp {action}");
                break;
        }
    }

    private static string ExpandLocalPath(string rawPath)
    {
        var trimmed = rawPath.Trim();
        if (trimmed == "~" || trimmed.StartsWith("~/") || trimmed.StartsWith("~\\"))
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            trimmed = trimmed.Length == 1 ? home : Path.Combine(home, trimmed[2..]);
        }
        return Path.IsPathRooted(trimmed)
            ? Path.GetFullPath(trimmed)
            : Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, trimmed));
    }

    private static void HandleCd(
        string? folder,
        Action<string, ChatColor> log,
        Action<string, string?> err)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            log($"Folder aktif: {Environment.CurrentDirectory}", ChatColor.Cyan);
            return;
        }

        try
        {
            var resolved = ExpandLocalPath(folder);
            if (!Directory.Exists(resolved))
            {
                err($"Folder tidak ditemukan: '{folder}'", $"/cd {folder}");
                return;
            }
            Environment.CurrentDirectory = resolved;
            log($"Folder aktif diubah ke: {resolved}", ChatColor.Green);
        }
        catch (Exception ex)
        {
            err($"Gagal membuka folder '{folder}': {ex.Message}", $"/cd {folder}");
        }
    }

    private async Task HandleSideloadAsync(
        List<string> args,
        string? targetSerial,
        Action<ChatLine> emit,
        Action<string, ChatColor> log,
        Action<string, string?> err,
        CancellationToken ct)
    {
        if (args.Count == 0 || string.IsNullOrWhiteSpace(args[0]))
        {
            err("Expected file ZIP atau folder berisi ZIP", "/sideload ");
            return;
        }

        var rawInput = args.Count > 1 ? string.Join(" ", args) : args[0];
        var sideloadDir = AdbRunner.GetAdbWorkspaceDirs().SideloadDir;
        var resolved = ResolveWithWorkspace(rawInput, sideloadDir);

        if (Directory.Exists(resolved))
        {
            var zips = Directory.EnumerateFiles(resolved, "*.zip", SearchOption.TopDirectoryOnly).ToList();
            if (zips.Count == 0)
            {
                zips = Directory.EnumerateFiles(resolved, "*.zip", SearchOption.AllDirectories).ToList();
            }

            if (zips.Count == 0)
            {
                err($"Tidak ada file .zip ditemukan di folder '{resolved}'.", $"/sideload {rawInput}");
                return;
            }

            if (zips.Count == 1)
            {
                var singleZip = zips[0];
                log($"Menemukan 1 ZIP di folder: {Path.GetFileName(singleZip)}", ChatColor.Cyan);
                await _adb.RunAdbAsync(new[] { "sideload", singleZip }, targetSerial, emit, ct).ConfigureAwait(false);
                return;
            }

            zips.Sort(StringComparer.OrdinalIgnoreCase);
            log($"Ditemukan {zips.Count} file .zip di '{resolved}'. Pilih salah satu:", ChatColor.Yellow);
            foreach (var z in zips)
            {
                var rel = Path.GetRelativePath(Environment.CurrentDirectory, z);
                var cmdHint = rel.Contains(' ') ? $"/sideload \"{rel}\"" : $"/sideload {rel}";
                emit(ChatLine.Of(
                    new ChatSegment("  • ", ChatColor.DarkGray),
                    new ChatSegment(cmdHint, ChatColor.Cyan)));
            }
            return;
        }

        var targetZip = File.Exists(resolved) ? resolved : rawInput;
        await _adb.RunAdbAsync(new[] { "sideload", targetZip }, targetSerial, emit, ct).ConfigureAwait(false);
    }

    private static string ResolveApkInstallPath(string rawPath)
    {
        var adbInstallDir = AdbRunner.GetAdbWorkspaceDirs().InstallDir;
        var (inDir, outDir, _) = AdbRunner.GetApkWorkspaceDirs();
        return ResolveWithWorkspace(rawPath, adbInstallDir, outDir, inDir);
    }

    private static string ResolveWithWorkspace(string rawPath, params string[] workspaceDirs)
    {
        try
        {
            var expanded = ExpandLocalPath(rawPath);
            if (File.Exists(expanded) || Directory.Exists(expanded)) return expanded;

            foreach (var dir in workspaceDirs)
            {
                var candidate = Path.GetFullPath(Path.Combine(dir, rawPath));
                if (File.Exists(candidate) || Directory.Exists(candidate)) return candidate;
            }

            var baseCandidate = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, rawPath));
            if (File.Exists(baseCandidate) || Directory.Exists(baseCandidate)) return baseCandidate;
        }
        catch { }
        return rawPath;
    }

    private async Task HandleApkEditorAsync(
        List<string> args,
        Action<ChatLine> emit,
        Action<string, string?> err,
        CancellationToken ct)
    {
        if (args.Count == 0)
        {
            err("Expected subcommand APKEditor (d, b, m, p, x, info, raw, path)", "/apkeditor ");
            return;
        }

        var action = args[0].ToLowerInvariant();
        var jarPath = AdbRunner.ResolveJarTool("APKEDITOR_JAR", "APKEditor.jar", "APKEditor*.jar", "apkeditor*.jar");
        var javaExe = AdbRunner.ResolveJavaExecutable();
        var (inDir, outDir, decDir) = AdbRunner.GetApkWorkspaceDirs();

        if (action == "path")
        {
            EmitApkToolPathInfo(emit, "[APKEditor] ", ChatColor.Yellow, "JAR", jarPath, javaExe, inDir, decDir, outDir);
            return;
        }

        if (jarPath is null)
        {
            err(
                $"APKEditor.jar tidak ditemukan. Letakkan di '{Path.Combine(AppContext.BaseDirectory, "Tools")}\\' atau set APKEDITOR_JAR.",
                $"/apkeditor {action}");
            return;
        }

        if (javaExe is null)
        {
            err("java.exe tidak ditemukan di PATH atau JAVA_HOME. Install Java (JRE/JDK) terlebih dahulu.", "/apkeditor");
            return;
        }

        var jarArgs = new List<string>(args.Count + 4) { "-jar", jarPath };
        string? autoOut = null;

        if (action == "raw")
        {
            if (args.Count < 2)
            {
                err("Expected argumen untuk '/apkeditor raw <args...>'", "/apkeditor raw ");
                return;
            }
            AppendArgs(jarArgs, args, 1);
        }
        else if (action is "d" or "b" or "m" or "p" or "x" or "info")
        {
            if (args.Count < 2)
            {
                err($"Expected input file/folder untuk '/apkeditor {action} <input> [-o <out>]'", $"/apkeditor {action} ");
                return;
            }

            jarArgs.Add(action);
            var hasInputFlag = HasAnyFlag(args, 1, "-i");
            var hasOutputFlag = HasAnyFlag(args, 1, "-o");
            var inputBaseDir = action == "b" ? decDir : inDir;

            if (!hasInputFlag && !args[1].StartsWith('-'))
            {
                var inputPath = ResolveWithWorkspace(args[1], inputBaseDir);
                jarArgs.Add("-i");
                jarArgs.Add(inputPath);
                AppendArgs(jarArgs, args, 2);

                if (!hasOutputFlag && action != "info")
                {
                    var name = GetAutoOutputBaseName(inputPath, isDirectoryInput: action == "b");
                    autoOut = action switch
                    {
                        "d" => Path.Combine(decDir, name),
                        "b" => Path.Combine(outDir, $"{name}.apk"),
                        "m" => Path.Combine(outDir, $"{name}_merged.apk"),
                        "p" => Path.Combine(outDir, $"{name}_protected.apk"),
                        "x" => Path.Combine(outDir, $"{name}_refactored.apk"),
                        _ => null
                    };
                    if (!string.IsNullOrEmpty(autoOut))
                    {
                        jarArgs.Add("-o");
                        jarArgs.Add(autoOut);
                    }
                }
            }
            else
            {
                AppendArgs(jarArgs, args, 1);
            }
        }
        else
        {
            err($"Unknown subcommand '{action}'. Pilih: d, b, m, p, x, info, raw, path", $"/apkeditor {action}");
            return;
        }

        EmitToolBanner(emit, "[APKEditor] ", ChatColor.Yellow, jarPath, autoOut);
        await _adb.RunExecutableAsync(
            javaExe,
            jarArgs,
            "[APKEditor] Gagal menjalankan java.exe untuk APKEditor.jar.",
            emit,
            ct).ConfigureAwait(false);
    }

    private async Task HandleApktoolAsync(
        List<string> args,
        Action<ChatLine> emit,
        Action<string, string?> err,
        CancellationToken ct)
    {
        if (args.Count == 0)
        {
            err("Expected subcommand Apktool (d, b, if, empty-framework-dir, version, raw, path)", "/apktool ");
            return;
        }

        var action = args[0].ToLowerInvariant();
        var (kind, toolPath) = AdbRunner.ResolveApktool();
        var javaExe = AdbRunner.ResolveJavaExecutable();
        var (inDir, outDir, decDir) = AdbRunner.GetApkWorkspaceDirs();

        if (action == "path")
        {
            var toolDisplay = toolPath is not null ? $"{toolPath} ({kind})" : null;
            EmitApkToolPathInfo(emit, "[Apktool] ", ChatColor.Magenta, "Tool", toolDisplay, javaExe, inDir, decDir, outDir);
            return;
        }

        if (kind is null || toolPath is null)
        {
            err(
                $"Apktool tidak ditemukan. Letakkan apktool.jar/apktool.bat di '{Path.Combine(AppContext.BaseDirectory, "Tools")}\\' atau tambahkan ke PATH.",
                $"/apktool {action}");
            return;
        }

        var toolArgs = new List<string>(args.Count + 3);
        string? autoOut = null;
        switch (action)
        {
            case "d":
            case "b":
            case "if":
            {
                if (args.Count < 2)
                {
                    err($"Expected target file/folder untuk '/apktool {action} <target>'", $"/apktool {action} ");
                    return;
                }
                toolArgs.Add(action);
                var target = args[1];
                var hasOutputFlag = HasAnyFlag(args, 1, "-o", "--output");
                if (!target.StartsWith('-'))
                {
                    var wsBase = action == "b" ? decDir : inDir;
                    target = ResolveWithWorkspace(target, wsBase);
                }
                toolArgs.Add(target);
                AppendArgs(toolArgs, args, 2);

                if (!hasOutputFlag && !target.StartsWith('-') && action is "d" or "b")
                {
                    var name = GetAutoOutputBaseName(target, isDirectoryInput: action == "b");
                    autoOut = action == "d"
                        ? Path.Combine(decDir, name)
                        : Path.Combine(outDir, $"{name}.apk");
                    toolArgs.Add("-o");
                    toolArgs.Add(autoOut);
                }
                break;
            }

            case "empty-framework-dir":
            case "list-frameworks":
                toolArgs.Add(action);
                AppendArgs(toolArgs, args, 1);
                break;

            case "version":
                toolArgs.Add("--version");
                break;

            case "raw":
                if (args.Count < 2)
                {
                    err("Expected argumen untuk '/apktool raw <args...>'", "/apktool raw ");
                    return;
                }
                AppendArgs(toolArgs, args, 1);
                break;

            default:
                err($"Unknown subcommand '{action}'. Pilih: d, b, if, empty-framework-dir, version, raw, path", $"/apktool {action}");
                return;
        }

        EmitToolBanner(emit, "[Apktool] ", ChatColor.Magenta, toolPath, autoOut);
        if (kind == "jar")
        {
            if (javaExe is null)
            {
                err("java.exe tidak ditemukan di PATH atau JAVA_HOME. Install Java (JRE/JDK) terlebih dahulu.", "/apktool");
                return;
            }
            var jarArgs = new List<string>(toolArgs.Count + 2) { "-jar", toolPath };
            jarArgs.AddRange(toolArgs);
            await _adb.RunExecutableAsync(javaExe, jarArgs, "[Apktool] Gagal menjalankan java.exe untuk apktool.jar.", emit, ct).ConfigureAwait(false);
        }
        else if (kind == "bat")
        {
            var cmdArgs = new List<string>(toolArgs.Count + 2) { "/c", toolPath };
            cmdArgs.AddRange(toolArgs);
            await _adb.RunExecutableAsync("cmd.exe", cmdArgs, "[Apktool] Gagal menjalankan apktool.bat.", emit, ct).ConfigureAwait(false);
        }
        else
        {
            await _adb.RunExecutableAsync(toolPath, toolArgs, "[Apktool] Gagal menjalankan apktool.exe.", emit, ct).ConfigureAwait(false);
        }
    }

    private async Task HandleApkSignerAsync(
        List<string> args,
        Action<ChatLine> emit,
        Action<string, string?> err,
        CancellationToken ct)
    {
        if (args.Count == 0)
        {
            err("Expected subcommand APKSigner (sign, verify, raw, path)", "/apksigner ");
            return;
        }

        var action = args[0].ToLowerInvariant();
        var jarPath = AdbRunner.ResolveJarTool("APKSIGNER_JAR", "uber-apk-signer.jar", "uber-apk-signer*.jar", "apksigner*.jar");
        var javaExe = AdbRunner.ResolveJavaExecutable();
        var (inDir, outDir, _) = AdbRunner.GetApkWorkspaceDirs();

        if (action == "path")
        {
            EmitApkToolPathInfo(emit, "[APKSigner] ", ChatColor.Cyan, "JAR", jarPath, javaExe, inDir, decDir: null, outDir);
            return;
        }

        if (jarPath is null)
        {
            err(
                $"uber-apk-signer.jar tidak ditemukan. Letakkan di '{Path.Combine(AppContext.BaseDirectory, "Tools")}\\' atau set APKSIGNER_JAR.",
                $"/apksigner {action}");
            return;
        }

        if (javaExe is null)
        {
            err("java.exe tidak ditemukan di PATH atau JAVA_HOME. Install Java (JRE/JDK) terlebih dahulu.", "/apksigner");
            return;
        }

        var jarArgs = new List<string>(args.Count + 5) { "-jar", jarPath };
        string? autoOut = null;

        if (action == "raw")
        {
            if (args.Count < 2)
            {
                err("Expected argumen untuk '/apksigner raw <args...>'", "/apksigner raw ");
                return;
            }
            AppendArgs(jarArgs, args, 1);
        }
        else if (action is "sign" or "verify")
        {
            if (args.Count < 2)
            {
                err($"Expected file/folder APK untuk '/apksigner {action} <apk|folder>'", $"/apksigner {action} ");
                return;
            }

            var hasApksFlag = HasAnyFlag(args, 1, "-a", "--apks");
            var hasOutOrOverwrite = HasAnyFlag(args, 1, "-o", "--out", "--overwrite");
            var hasResignFlag = HasAnyFlag(args, 1, "--allowResign");
            var hasVerifyFlag = HasAnyFlag(args, 1, "-y", "--onlyVerify");

            if (!hasApksFlag && !args[1].StartsWith('-'))
            {
                var inputPath = ResolveWithWorkspace(args[1], outDir, inDir);
                jarArgs.Add("-a");
                jarArgs.Add(inputPath);
                AppendArgs(jarArgs, args, 2);
            }
            else
            {
                AppendArgs(jarArgs, args, 1);
            }

            if (action == "verify")
            {
                if (!hasVerifyFlag) jarArgs.Add("--onlyVerify");
            }
            else
            {
                if (!hasResignFlag && !hasVerifyFlag) jarArgs.Add("--allowResign");
                if (!hasOutOrOverwrite && !hasVerifyFlag)
                {
                    autoOut = outDir;
                    jarArgs.Add("-o");
                    jarArgs.Add(autoOut);
                }
            }
        }
        else
        {
            err($"Unknown subcommand '{action}'. Pilih: sign, verify, raw, path", $"/apksigner {action}");
            return;
        }

        EmitToolBanner(emit, "[APKSigner] ", ChatColor.Cyan, jarPath, autoOut);
        await _adb.RunExecutableAsync(
            javaExe,
            jarArgs,
            "[APKSigner] Gagal menjalankan java.exe untuk uber-apk-signer.jar.",
            emit,
            ct).ConfigureAwait(false);
    }

    private async Task HandleFastbootAsync(
        List<string> args,
        string? targetSerial,
        Action<ChatLine> emit,
        Action<string, ChatColor> log,
        Action<string, string?> err,
        CancellationToken ct)
    {
        if (args.Count == 0)
        {
            err("Expected subcommand Fastboot (devices, reboot, getvar, flash, boot, erase, format, oem, flashing, set_active, raw, path)", "/fastboot ");
            return;
        }

        var action = args[0].ToLowerInvariant();
        var fbExe = _adb.ResolveFastbootExecutable();
        var adbInstallDir = AdbRunner.GetAdbWorkspaceDirs().InstallDir;

        if (action == "path")
        {
            emit(ChatLine.Of(
                new ChatSegment("[Fastboot] ", ChatColor.Cyan),
                new ChatSegment($"Executable   : {fbExe ?? "Tidak ditemukan (letakkan di Tools\\platform-tools\\ atau PATH)"}", fbExe is not null ? ChatColor.Cyan : ChatColor.Yellow)));
            emit(ChatLine.Of(
                new ChatSegment("[Fastboot] ", ChatColor.Cyan),
                new ChatSegment($"Install Dir  : {adbInstallDir}", ChatColor.Gray)));
            return;
        }

        if (fbExe is null)
        {
            err("fastboot.exe tidak ditemukan. Pastikan platform-tools lengkap atau fastboot ada di PATH.", $"/fastboot {action}");
            return;
        }

        var fbArgs = new List<string>(args.Count + 1);
        var effectiveSerial = targetSerial;

        switch (action)
        {
            case "devices":
            case "list":
                fbArgs.Add("devices");
                fbArgs.Add("-l");
                effectiveSerial = null;
                break;

            case "reboot":
                fbArgs.Add("reboot");
                if (args.Count > 1) fbArgs.Add(args[1]);
                break;

            case "getvar":
                fbArgs.Add("getvar");
                fbArgs.Add(args.Count > 1 ? args[1] : "all");
                break;

            case "flash":
                if (args.Count < 3)
                {
                    err("Expected partisi dan file image untuk '/fastboot flash <partisi> <file_img>'", "/fastboot flash ");
                    return;
                }
                fbArgs.Add("flash");
                fbArgs.Add(args[1]);
                fbArgs.Add(ResolveWithWorkspace(args[2], adbInstallDir));
                AppendArgs(fbArgs, args, 3);
                break;

            case "boot":
                if (args.Count < 2)
                {
                    err("Expected file image untuk '/fastboot boot <file_img>'", "/fastboot boot ");
                    return;
                }
                fbArgs.Add("boot");
                fbArgs.Add(ResolveWithWorkspace(args[1], adbInstallDir));
                AppendArgs(fbArgs, args, 2);
                break;

            case "erase":
                if (args.Count < 2)
                {
                    err("Expected nama partisi untuk '/fastboot erase <partisi>'", "/fastboot erase ");
                    return;
                }
                fbArgs.Add("erase");
                fbArgs.Add(args[1]);
                break;

            case "format":
                if (args.Count < 2)
                {
                    err("Expected nama partisi untuk '/fastboot format <partisi>'", "/fastboot format ");
                    return;
                }
                fbArgs.Add("format");
                fbArgs.Add(args[1]);
                break;

            case "oem":
                if (args.Count < 2)
                {
                    err("Expected perintah OEM untuk '/fastboot oem <cmd...>'", "/fastboot oem ");
                    return;
                }
                fbArgs.Add("oem");
                AppendArgs(fbArgs, args, 1);
                break;

            case "flashing":
                if (args.Count < 2)
                {
                    err("Expected perintah flashing untuk '/fastboot flashing <unlock|lock|...>'", "/fastboot flashing ");
                    return;
                }
                fbArgs.Add("flashing");
                AppendArgs(fbArgs, args, 1);
                break;

            case "set_active":
                if (args.Count < 2)
                {
                    err("Expected slot (a|b) untuk '/fastboot set_active <slot>'", "/fastboot set_active ");
                    return;
                }
                fbArgs.Add("set_active");
                fbArgs.Add(args[1]);
                break;

            case "raw":
                if (args.Count < 2)
                {
                    err("Expected argumen untuk '/fastboot raw <args...>'", "/fastboot raw ");
                    return;
                }
                AppendArgs(fbArgs, args, 1);
                break;

            default:
                err($"Unknown subcommand '{action}'. Pilih: devices, reboot, getvar, flash, boot, erase, format, oem, flashing, set_active, raw, path", $"/fastboot {action}");
                return;
        }

        log($"Menjalankan fastboot {string.Join(" ", fbArgs)}...", ChatColor.Cyan);
        await _adb.RunFastbootAsync(fbArgs, effectiveSerial, emit, ct).ConfigureAwait(false);
    }

    private void HandleTools(Action<ChatLine> emit)
    {
        var sourceLabel = _adb.AdbSourceLabel;
        var fbExe = _adb.ResolveFastbootExecutable();
        var edPath = AdbRunner.ResolveJarTool("APKEDITOR_JAR", "APKEditor.jar", "APKEditor*.jar", "apkeditor*.jar");
        var (_, atPath) = AdbRunner.ResolveApktool();
        var sgPath = AdbRunner.ResolveJarTool("APKSIGNER_JAR", "uber-apk-signer.jar", "uber-apk-signer*.jar", "apksigner*.jar");

        emit(ChatLine.Of(
            new ChatSegment("[ADB] ", ChatColor.Green),
            new ChatSegment($"Platform Tools (adb): {sourceLabel}", ChatColor.DarkCyan)));
        emit(ChatLine.Of(
            new ChatSegment("[Fastboot] ", ChatColor.Cyan),
            new ChatSegment(fbExe is not null ? $"Platform Tools (fastboot): {fbExe}" : "Belum ditemukan (/fastboot path)", fbExe is not null ? ChatColor.DarkCyan : ChatColor.Gray)));
        emit(ChatLine.Of(
            new ChatSegment("[APKEditor] ", ChatColor.Yellow),
            new ChatSegment(edPath ?? "Belum ditemukan (/apkeditor path)", edPath is not null ? ChatColor.DarkCyan : ChatColor.Gray)));
        emit(ChatLine.Of(
            new ChatSegment("[Apktool] ", ChatColor.Magenta),
            new ChatSegment(atPath ?? "Belum ditemukan (/apktool path)", atPath is not null ? ChatColor.DarkCyan : ChatColor.Gray)));
        emit(ChatLine.Of(
            new ChatSegment("[APKSigner] ", ChatColor.Cyan),
            new ChatSegment(sgPath ?? "Belum ditemukan (/apksigner path)", sgPath is not null ? ChatColor.DarkCyan : ChatColor.Gray)));
    }

    private static void EmitError(Action<ChatLine> emit, string msg, string? preview = null)
    {
        foreach (var l in HelpCatalog.RenderError(msg, preview)) emit(l);
    }

    private static void EmitApkToolPathInfo(
        Action<ChatLine> emit,
        string tag,
        ChatColor tagColor,
        string toolLabel,
        string? toolValue,
        string? javaExe,
        string inDir,
        string? decDir,
        string outDir)
    {
        emit(ChatLine.Of(
            new ChatSegment(tag, tagColor),
            new ChatSegment($"{toolLabel.PadRight(12)} : {toolValue ?? "Tidak ditemukan"}", toolValue is not null ? ChatColor.Cyan : ChatColor.Yellow)));
        emit(ChatLine.Of(
            new ChatSegment(tag, tagColor),
            new ChatSegment($"Java         : {javaExe ?? "Tidak ditemukan di PATH / JAVA_HOME"}", javaExe is not null ? ChatColor.Cyan : ChatColor.Yellow)));
        emit(ChatLine.Of(
            new ChatSegment(tag, tagColor),
            new ChatSegment($"Input APK    : {inDir}", ChatColor.Gray)));
        if (decDir is not null)
        {
            emit(ChatLine.Of(
                new ChatSegment(tag, tagColor),
                new ChatSegment($"Decompiled   : {decDir}", ChatColor.Gray)));
        }
        emit(ChatLine.Of(
            new ChatSegment(tag, tagColor),
            new ChatSegment($"Output APK   : {outDir}", ChatColor.Gray)));
    }

    private static void EmitToolBanner(Action<ChatLine> emit, string tag, ChatColor tagColor, string toolPath, string? autoOut)
    {
        emit(ChatLine.Of(
            new ChatSegment(tag, tagColor),
            new ChatSegment($"Menjalankan {Path.GetFileName(toolPath)}...", ChatColor.Gray)));
        if (!string.IsNullOrEmpty(autoOut))
        {
            emit(ChatLine.Of(
                new ChatSegment(tag, tagColor),
                new ChatSegment($"Output -> {autoOut}", ChatColor.DarkCyan)));
        }
    }

    private static string GetAutoOutputBaseName(string path, bool isDirectoryInput)
    {
        var clean = path.TrimEnd('\\', '/');
        var name = isDirectoryInput ? Path.GetFileName(clean) : Path.GetFileNameWithoutExtension(clean);
        return string.IsNullOrWhiteSpace(name) ? "output" : name;
    }

    private static List<string> SliceArgs(List<string> source, int startIndex) =>
        startIndex >= source.Count ? new List<string>() : source.GetRange(startIndex, source.Count - startIndex);

    private static void AppendArgs(List<string> destination, List<string> source, int startIndex)
    {
        for (var i = startIndex; i < source.Count; i++)
        {
            destination.Add(source[i]);
        }
    }

    private static string JoinArgs(List<string> source, int startIndex)
    {
        if (startIndex >= source.Count) return string.Empty;
        if (startIndex == source.Count - 1) return source[startIndex];
        return string.Join(" ", source.Skip(startIndex));
    }

    private static bool HasAnyFlag(List<string> args, int startIndex, params string[] flags)
    {
        for (var i = startIndex; i < args.Count; i++)
        {
            var token = args[i];
            foreach (var flag in flags)
            {
                if (token.Equals(flag, StringComparison.OrdinalIgnoreCase)) return true;
            }
        }
        return false;
    }
}
