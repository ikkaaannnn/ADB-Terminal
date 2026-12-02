using System.IO;
using System.Text.RegularExpressions;
using AdbTerminal.Models;

namespace AdbTerminal.Services;

public sealed class CommandDispatcher
{
    private static readonly Regex TokenRegex = new(@"""([^""]*)""?|'([^']*)'?|(\S+)", RegexOptions.Compiled);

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
        var user = string.IsNullOrWhiteSpace(Environment.UserName) ? "Player" : Environment.UserName;

        if (!trimmed.StartsWith('/'))
        {
            emit(ChatLine.Of(
                new ChatSegment($"[{ts}] ", ChatColor.DarkGray),
                new ChatSegment($"<{user}> ", ChatColor.Green),
                new ChatSegment(trimmed, ChatColor.White)));
            return;
        }

        var tokens = SplitCommandLine(trimmed);
        if (tokens.Count == 0) return;

        var cmd = tokens[0].ToLowerInvariant();
        if (cmd == "/clear-chat")
        {
            onClearChat();
            return;
        }
        if (cmd == "/exit")
        {
            onExit();
            return;
        }

        if (targetSerial is null)
        {
            emit(ChatLine.Of(
                new ChatSegment($"[{ts}] ", ChatColor.DarkGray),
                new ChatSegment($"<{user}> ", ChatColor.Cyan),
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
        string Tag() => string.IsNullOrEmpty(targetSerial) ? "[ADB]" : $"[ADB:{targetSerial}]";
        void Log(string msg, ChatColor color = ChatColor.Gray) => emit(ChatLine.Single($"{Tag()} {msg}", color));
        void Err(string msg, string? preview = null)
        {
            foreach (var l in HelpCatalog.RenderError(msg, preview)) emit(l);
        }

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
                    new ChatSegment(string.Join(" ", tokens.Skip(1)), ChatColor.White)));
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
                await HandleExecuteAsync(tokens, emit, onClearChat, onExit, ct).ConfigureAwait(false);
                break;

            case "/dev":
                await HandleDevAsync(Arg(1) ?? "list", Arg(2), targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
                break;

            case "/app":
                await HandleAppAsync(tokens.Skip(1).ToList(), targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
                break;

            case "/install":
                await HandleAppAsync(new List<string> { "install", Arg(1) ?? string.Empty }, targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
                break;

            case "/list":
            {
                var subTokens = new List<string> { "list", Arg(1) ?? "all" };
                if (Arg(2) is { } flt) subTokens.Add(flt);
                await HandleAppAsync(subTokens, targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
                break;
            }

            case "/clear":
                await HandleAppAsync(new List<string> { "clear", Arg(1) ?? string.Empty }, targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
                break;

            case "/kill":
                await HandleAppAsync(new List<string> { "kill", Arg(1) ?? string.Empty }, targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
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
                await HandleInputAsync(tokens.Skip(1).ToList(), targetSerial, emit, Err, ct).ConfigureAwait(false);
                break;

            case "/file":
                await HandleFileAsync(tokens.Skip(1).ToList(), targetSerial, emit, Err, ct).ConfigureAwait(false);
                break;

            case "/cd":
                HandleCd(tokens.Count > 1 ? string.Join(" ", tokens.Skip(1)) : null, Log, Err);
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
                await HandleSideloadAsync(tokens.Skip(1).ToList(), targetSerial, emit, Log, Err, ct).ConfigureAwait(false);
                break;

            case "/twrp":
                await HandleTwrpAsync(tokens.Skip(1).ToList(), targetSerial, emit, Err, ct).ConfigureAwait(false);
                break;

            case "/apkeditor":
                await HandleApkEditorAsync(tokens.Skip(1).ToList(), emit, Log, Err, ct).ConfigureAwait(false);
                break;

            case "/apktool":
                await HandleApktoolAsync(tokens.Skip(1).ToList(), emit, Log, Err, ct).ConfigureAwait(false);
                break;

            case "/apksigner":
                await HandleApkSignerAsync(tokens.Skip(1).ToList(), emit, Err, ct).ConfigureAwait(false);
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
        CancellationToken ct)
    {
        if (tokens.Count < 4 || !tokens[2].Equals("run", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var l in HelpCatalog.RenderError(
                         "Expected '/execute <@a|@s|@usb|@wifi|@d:serial> run <command> [args...]'",
                         string.Join(" ", tokens.Take(3))))
                emit(l);
            return;
        }

        var selector = tokens[1];
        var subCmd = tokens[3].StartsWith('/') ? tokens[3] : $"/{tokens[3]}";
        var subTokens = new List<string> { subCmd };
        subTokens.AddRange(tokens.Skip(4));

        if (!HelpCatalog.TryResolve(subCmd, out _))
        {
            foreach (var l in HelpCatalog.RenderError($"Unknown command '{tokens[3]}'", $"/execute {selector} run {tokens[3]}"))
                emit(l);
            return;
        }

        if (selector.Equals("@s", StringComparison.OrdinalIgnoreCase))
        {
            await ExecuteTokensAsync(subTokens, string.Join(" ", subTokens), emit, onClearChat, onExit, null, ct).ConfigureAwait(false);
            return;
        }

        List<string> targets;
        if (selector.StartsWith("@d:", StringComparison.OrdinalIgnoreCase))
        {
            var serial = selector[3..];
            if (string.IsNullOrWhiteSpace(serial))
            {
                foreach (var l in HelpCatalog.RenderError("Expected serial setelah '@d:'", $"/execute {selector}"))
                    emit(l);
                return;
            }
            targets = new List<string> { serial };
        }
        else
        {
            var devices = await _adb.GetConnectedDevicesAsync(ct).ConfigureAwait(false);
            targets = selector.ToLowerInvariant() switch
            {
                "@a" => devices,
                "@usb" => devices.Where(d => !d.Contains(':')).ToList(),
                "@wifi" => devices.Where(d => d.Contains(':')).ToList(),
                _ => new List<string>()
            };

            if (selector.ToLowerInvariant() is not ("@a" or "@usb" or "@wifi"))
            {
                foreach (var l in HelpCatalog.RenderError(
                             $"Unknown selector '{selector}'. Gunakan @a, @s, @usb, @wifi, atau @d:<serial>",
                             $"/execute {selector}"))
                    emit(l);
                return;
            }
        }

        if (targets.Count == 0)
        {
            foreach (var l in HelpCatalog.RenderError($"No entity/device was found matching '{selector}'", $"/execute {selector}"))
                emit(l);
            return;
        }

        foreach (var serial in targets)
        {
            emit(ChatLine.Single($"[ADB:{serial}] Menjalankan {subCmd} pada target '{serial}'...", ChatColor.Cyan));
            await ExecuteTokensAsync(subTokens, string.Join(" ", subTokens), emit, onClearChat, onExit, serial, ct).ConfigureAwait(false);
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
                await _adb.RunAdbAsync(new[] { "tcpip", "5555" }, targetSerial, emit, ct).ConfigureAwait(false);
                await _adb.RunAdbAsync(new[] { "connect", $"{arg1}:5555" }, null, emit, ct).ConfigureAwait(false);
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
                await _adb.RunAdbAsync(new[] { "start-server" }, null, emit, ct).ConfigureAwait(false);
                log("ADB server siap!", ChatColor.Green);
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
                if (args.Count < 2) { err("Expected daftar file APK", "/app multi "); return; }
                await _adb.RunAdbAsync(new[] { "install-multiple" }.Concat(args.Skip(1).Select(ResolveApkInstallPath)), targetSerial, emit, ct).ConfigureAwait(false);
                break;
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
                    : "_" + Regex.Replace(targetSerial, @"[:\\/*?<>|]", "_");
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
                if (args.Count < 3) { err("Expected <x> <y>", $"/input tap {string.Join(" ", args.Skip(1))}"); return; }
                await _adb.RunAdbAsync(new[] { "shell", "input", "tap", args[1], args[2] }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "swipe":
                if (args.Count < 5) { err("Expected <x1> <y1> <x2> <y2> [ms]", $"/input swipe {string.Join(" ", args.Skip(1))}"); return; }
                var ms = args.Count >= 6 ? args[5] : "300";
                await _adb.RunAdbAsync(new[] { "shell", "input", "swipe", args[1], args[2], args[3], args[4], ms }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "text":
                if (args.Count < 2) { err("Expected teks", "/input text "); return; }
                var encoded = string.Join(" ", args.Skip(1)).Replace(" ", "%s");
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

        switch (rule.ToLowerInvariant())
        {
            case "anim":
                await _adb.RunAdbAsync(new[] { "shell", "settings", "put", "global", "window_animation_scale", value }, targetSerial, emit, ct).ConfigureAwait(false);
                await _adb.RunAdbAsync(new[] { "shell", "settings", "put", "global", "transition_animation_scale", value }, targetSerial, emit, ct).ConfigureAwait(false);
                await _adb.RunAdbAsync(new[] { "shell", "settings", "put", "global", "animator_duration_scale", value }, targetSerial, emit, ct).ConfigureAwait(false);
                log($"Gamerule anim is now set to: {value}x", ChatColor.Green);
                break;

            case "brightness":
                await _adb.RunAdbAsync(new[] { "shell", "settings", "put", "system", "screen_brightness", value }, targetSerial, emit, ct).ConfigureAwait(false);
                log($"Gamerule brightness is now set to: {value}", ChatColor.Green);
                break;

            case "airplane":
            {
                var v = value.ToLowerInvariant() switch
                {
                    "1" or "on" or "true" => "1",
                    "0" or "off" or "false" => "0",
                    _ => null
                };
                if (v is null) { err("Expected true/false/on/off/1/0", $"/gamerule airplane {value}"); return; }
                await _adb.RunAdbAsync(new[] { "shell", "settings", "put", "global", "airplane_mode_on", v }, targetSerial, emit, ct).ConfigureAwait(false);
                log($"Gamerule airplane is now set to: {value}", ChatColor.Green);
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
                await _adb.RunAdbAsync(new[] { "shell", "svc", rule.ToLowerInvariant(), v }, targetSerial, emit, ct).ConfigureAwait(false);
                log($"Gamerule {rule.ToLowerInvariant()} is now set to: {v}", ChatColor.Green);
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
        switch (mode.ToLowerInvariant())
        {
            case "system":
                await _adb.RunAdbAsync(new[] { "reboot" }, targetSerial, emit, ct).ConfigureAwait(false);
                break;
            case "recovery":
            case "bootloader":
            case "edl":
                await _adb.RunAdbAsync(new[] { "reboot", mode.ToLowerInvariant() }, targetSerial, emit, ct).ConfigureAwait(false);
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
                    await _adb.RunAdbAsync(new[] { "shell", "twrp", "wipe", "dalvik" }, targetSerial, emit, ct).ConfigureAwait(false);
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
                await _adb.RunAdbAsync(new[] { "shell", "twrp" }.Concat(args.Skip(1)), targetSerial, emit, ct).ConfigureAwait(false);
                break;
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
            var zips = Directory.EnumerateFiles(resolved, "*.zip", SearchOption.TopDirectoryOnly)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (zips.Count == 0)
            {
                zips = Directory.EnumerateFiles(resolved, "*.zip", SearchOption.AllDirectories)
                    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                    .ToList();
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
        Action<string, ChatColor> log,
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
            emit(ChatLine.Of(
                new ChatSegment("[APKEditor] ", ChatColor.Yellow),
                new ChatSegment($"JAR          : {jarPath ?? "Tidak ditemukan"}", jarPath is not null ? ChatColor.Cyan : ChatColor.Yellow)));
            emit(ChatLine.Of(
                new ChatSegment("[APKEditor] ", ChatColor.Yellow),
                new ChatSegment($"Java         : {javaExe ?? "Tidak ditemukan di PATH / JAVA_HOME"}", javaExe is not null ? ChatColor.Cyan : ChatColor.Yellow)));
            emit(ChatLine.Of(
                new ChatSegment("[APKEditor] ", ChatColor.Yellow),
                new ChatSegment($"Input APK    : {inDir}", ChatColor.Gray)));
            emit(ChatLine.Of(
                new ChatSegment("[APKEditor] ", ChatColor.Yellow),
                new ChatSegment($"Decompiled   : {decDir}", ChatColor.Gray)));
            emit(ChatLine.Of(
                new ChatSegment("[APKEditor] ", ChatColor.Yellow),
                new ChatSegment($"Output APK   : {outDir}", ChatColor.Gray)));
            return;
        }

        if (jarPath is null)
        {
            err(
                $"APKEditor.jar tidak ditemukan. Letakkan di '{AppContext.BaseDirectory}tools\\' atau set APKEDITOR_JAR.",
                $"/apkeditor {action}");
            return;
        }

        if (javaExe is null)
        {
            err("java.exe tidak ditemukan di PATH atau JAVA_HOME. Install Java (JRE/JDK) terlebih dahulu.", "/apkeditor");
            return;
        }

        var jarArgs = new List<string> { "-jar", jarPath };
        string? autoOut = null;
        if (action == "raw")
        {
            if (args.Count < 2)
            {
                err("Expected argumen untuk '/apkeditor raw <args...>'", "/apkeditor raw ");
                return;
            }
            jarArgs.AddRange(args.Skip(1));
        }
        else if (action is "d" or "b" or "m" or "p" or "x" or "info")
        {
            if (args.Count < 2)
            {
                err($"Expected input file/folder untuk '/apkeditor {action} <input> [-o <out>]'", $"/apkeditor {action} ");
                return;
            }

            jarArgs.Add(action);
            var rest = args.Skip(1).ToList();
            var hasInputFlag = rest.Any(r => r.Equals("-i", StringComparison.OrdinalIgnoreCase));
            var hasOutputFlag = rest.Any(r => r.Equals("-o", StringComparison.OrdinalIgnoreCase));
            var inputBaseDir = action == "b" ? decDir : inDir;

            if (!hasInputFlag && !rest[0].StartsWith('-'))
            {
                var inputPath = ResolveWithWorkspace(rest[0], inputBaseDir);
                jarArgs.Add("-i");
                jarArgs.Add(inputPath);
                jarArgs.AddRange(rest.Skip(1));

                if (!hasOutputFlag && action != "info")
                {
                    var cleanInput = inputPath.TrimEnd('\\', '/');
                    var name = action == "b"
                        ? Path.GetFileName(cleanInput)
                        : Path.GetFileNameWithoutExtension(cleanInput);
                    if (string.IsNullOrWhiteSpace(name)) name = "output";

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
                jarArgs.AddRange(rest);
            }
        }
        else
        {
            err($"Unknown subcommand '{action}'. Pilih: d, b, m, p, x, info, raw, path", $"/apkeditor {action}");
            return;
        }

        emit(ChatLine.Of(
            new ChatSegment("[APKEditor] ", ChatColor.Yellow),
            new ChatSegment($"Menjalankan {Path.GetFileName(jarPath)}...", ChatColor.Gray)));
        if (!string.IsNullOrEmpty(autoOut))
        {
            emit(ChatLine.Of(
                new ChatSegment("[APKEditor] ", ChatColor.Yellow),
                new ChatSegment($"Output -> {autoOut}", ChatColor.DarkCyan)));
        }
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
        Action<string, ChatColor> log,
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
            emit(ChatLine.Of(
                new ChatSegment("[Apktool] ", ChatColor.Magenta),
                new ChatSegment($"Tool         : {(toolPath is not null ? $"{toolPath} ({kind})" : "Tidak ditemukan")}", toolPath is not null ? ChatColor.Cyan : ChatColor.Yellow)));
            emit(ChatLine.Of(
                new ChatSegment("[Apktool] ", ChatColor.Magenta),
                new ChatSegment($"Java         : {javaExe ?? "Tidak ditemukan di PATH / JAVA_HOME"}", javaExe is not null ? ChatColor.Cyan : ChatColor.Yellow)));
            emit(ChatLine.Of(
                new ChatSegment("[Apktool] ", ChatColor.Magenta),
                new ChatSegment($"Input APK    : {inDir}", ChatColor.Gray)));
            emit(ChatLine.Of(
                new ChatSegment("[Apktool] ", ChatColor.Magenta),
                new ChatSegment($"Decompiled   : {decDir}", ChatColor.Gray)));
            emit(ChatLine.Of(
                new ChatSegment("[Apktool] ", ChatColor.Magenta),
                new ChatSegment($"Output APK   : {outDir}", ChatColor.Gray)));
            return;
        }

        if (kind is null || toolPath is null)
        {
            err(
                $"Apktool tidak ditemukan. Letakkan apktool.jar/apktool.bat di '{AppContext.BaseDirectory}tools\\' atau tambahkan ke PATH.",
                $"/apktool {action}");
            return;
        }

        var toolArgs = new List<string>();
        string? autoOut = null;
        switch (action)
        {
            case "d":
            case "b":
            case "if":
                if (args.Count < 2)
                {
                    err($"Expected target file/folder untuk '/apktool {action} <target>'", $"/apktool {action} ");
                    return;
                }
                toolArgs.Add(action);
                var rest = args.Skip(1).ToList();
                var target = rest[0];
                var hasOutputFlag = rest.Any(r => r.Equals("-o", StringComparison.OrdinalIgnoreCase)
                                               || r.Equals("--output", StringComparison.OrdinalIgnoreCase));
                if (!target.StartsWith('-'))
                {
                    var wsBase = action == "b" ? decDir : inDir;
                    target = ResolveWithWorkspace(target, wsBase);
                }
                toolArgs.Add(target);
                toolArgs.AddRange(rest.Skip(1));

                if (!hasOutputFlag && !target.StartsWith('-') && action is "d" or "b")
                {
                    var cleanTarget = target.TrimEnd('\\', '/');
                    var name = action == "b"
                        ? Path.GetFileName(cleanTarget)
                        : Path.GetFileNameWithoutExtension(cleanTarget);
                    if (string.IsNullOrWhiteSpace(name)) name = "output";

                    autoOut = action == "d"
                        ? Path.Combine(decDir, name)
                        : Path.Combine(outDir, $"{name}.apk");
                    toolArgs.Add("-o");
                    toolArgs.Add(autoOut);
                }
                break;

            case "empty-framework-dir":
            case "list-frameworks":
                toolArgs.Add(action);
                toolArgs.AddRange(args.Skip(1));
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
                toolArgs.AddRange(args.Skip(1));
                break;

            default:
                err($"Unknown subcommand '{action}'. Pilih: d, b, if, empty-framework-dir, version, raw, path", $"/apktool {action}");
                return;
        }

        emit(ChatLine.Of(
            new ChatSegment("[Apktool] ", ChatColor.Magenta),
            new ChatSegment($"Menjalankan {Path.GetFileName(toolPath)}...", ChatColor.Gray)));
        if (!string.IsNullOrEmpty(autoOut))
        {
            emit(ChatLine.Of(
                new ChatSegment("[Apktool] ", ChatColor.Magenta),
                new ChatSegment($"Output -> {autoOut}", ChatColor.DarkCyan)));
        }
        if (kind == "jar")
        {
            if (javaExe is null)
            {
                err("java.exe tidak ditemukan di PATH atau JAVA_HOME. Install Java (JRE/JDK) terlebih dahulu.", "/apktool");
                return;
            }
            var jarArgs = new List<string> { "-jar", toolPath };
            jarArgs.AddRange(toolArgs);
            await _adb.RunExecutableAsync(javaExe, jarArgs, "[Apktool] Gagal menjalankan java.exe untuk apktool.jar.", emit, ct).ConfigureAwait(false);
        }
        else if (kind == "bat")
        {
            var cmdArgs = new List<string> { "/c", toolPath };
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
            emit(ChatLine.Of(
                new ChatSegment("[APKSigner] ", ChatColor.Cyan),
                new ChatSegment($"JAR          : {jarPath ?? "Tidak ditemukan"}", jarPath is not null ? ChatColor.Cyan : ChatColor.Yellow)));
            emit(ChatLine.Of(
                new ChatSegment("[APKSigner] ", ChatColor.Cyan),
                new ChatSegment($"Java         : {javaExe ?? "Tidak ditemukan di PATH / JAVA_HOME"}", javaExe is not null ? ChatColor.Cyan : ChatColor.Yellow)));
            emit(ChatLine.Of(
                new ChatSegment("[APKSigner] ", ChatColor.Cyan),
                new ChatSegment($"Input APK    : {inDir}", ChatColor.Gray)));
            emit(ChatLine.Of(
                new ChatSegment("[APKSigner] ", ChatColor.Cyan),
                new ChatSegment($"Output APK   : {outDir}", ChatColor.Gray)));
            return;
        }

        if (jarPath is null)
        {
            err(
                $"uber-apk-signer.jar tidak ditemukan. Letakkan di '{AppContext.BaseDirectory}Tools\\' atau set APKSIGNER_JAR.",
                $"/apksigner {action}");
            return;
        }

        if (javaExe is null)
        {
            err("java.exe tidak ditemukan di PATH atau JAVA_HOME. Install Java (JRE/JDK) terlebih dahulu.", "/apksigner");
            return;
        }

        var jarArgs = new List<string> { "-jar", jarPath };
        string? autoOut = null;

        if (action == "raw")
        {
            if (args.Count < 2)
            {
                err("Expected argumen untuk '/apksigner raw <args...>'", "/apksigner raw ");
                return;
            }
            jarArgs.AddRange(args.Skip(1));
        }
        else if (action is "sign" or "verify")
        {
            if (args.Count < 2)
            {
                err($"Expected file/folder APK untuk '/apksigner {action} <apk|folder>'", $"/apksigner {action} ");
                return;
            }

            var rest = args.Skip(1).ToList();
            var hasApksFlag = rest.Any(r => r.Equals("-a", StringComparison.OrdinalIgnoreCase)
                                         || r.Equals("--apks", StringComparison.OrdinalIgnoreCase));
            var hasOutOrOverwrite = rest.Any(r => r.Equals("-o", StringComparison.OrdinalIgnoreCase)
                                               || r.Equals("--out", StringComparison.OrdinalIgnoreCase)
                                               || r.Equals("--overwrite", StringComparison.OrdinalIgnoreCase));
            var hasResignFlag = rest.Any(r => r.Equals("--allowResign", StringComparison.OrdinalIgnoreCase));
            var hasVerifyFlag = rest.Any(r => r.Equals("-y", StringComparison.OrdinalIgnoreCase)
                                           || r.Equals("--onlyVerify", StringComparison.OrdinalIgnoreCase));

            if (!hasApksFlag && !rest[0].StartsWith('-'))
            {
                var inputPath = ResolveWithWorkspace(rest[0], outDir, inDir);
                jarArgs.Add("-a");
                jarArgs.Add(inputPath);
                jarArgs.AddRange(rest.Skip(1));
            }
            else
            {
                jarArgs.AddRange(rest);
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

        emit(ChatLine.Of(
            new ChatSegment("[APKSigner] ", ChatColor.Cyan),
            new ChatSegment($"Menjalankan {Path.GetFileName(jarPath)}...", ChatColor.Gray)));
        if (!string.IsNullOrEmpty(autoOut))
        {
            emit(ChatLine.Of(
                new ChatSegment("[APKSigner] ", ChatColor.Cyan),
                new ChatSegment($"Output -> {autoOut}", ChatColor.DarkCyan)));
        }
        await _adb.RunExecutableAsync(
            javaExe,
            jarArgs,
            "[APKSigner] Gagal menjalankan java.exe untuk uber-apk-signer.jar.",
            emit,
            ct).ConfigureAwait(false);
    }
}
