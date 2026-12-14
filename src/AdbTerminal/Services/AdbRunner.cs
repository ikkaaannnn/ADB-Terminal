using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AdbTerminal.Models;

namespace AdbTerminal.Services;

public sealed class AdbRunner
{
    private const string EmbeddedPlatformToolsResource = "AdbTerminal.Assets.platform-tools.zip";
    private const string EmbeddedToolsResource = "AdbTerminal.Assets.tools.zip";
    private const string AdbNotFoundMessage = "[ADB] 'adb.exe' tidak ditemukan (baik bawaan maupun di PATH Windows).";
    private const string AdbNotFoundShort = "'adb.exe' tidak ditemukan (baik bawaan maupun di PATH Windows).";

    private static readonly Regex AdbDeviceLineRegex = new(
        @"^(\S+)\s+(device|recovery|sideload|unauthorized|fastboot)\b",
        RegexOptions.Compiled);

    private static readonly string[] LineSeparators = { "\r\n", "\n" };
    private static readonly string[] ApktoolBinaryNames = { "apktool.exe", "apktool.bat" };
    private static readonly string[] AdbWorkspaceRelativeDirs =
    {
        Path.Combine("ADB", "Sideload"),
        Path.Combine("ADB", "Install"),
        Path.Combine("ADB", "Push"),
        Path.Combine("ADB", "Pull"),
        Path.Combine("ADB", "Screenshot")
    };
    private static readonly string[] ApkWorkspaceRelativeDirs =
    {
        Path.Combine("APK Modding", "Input APK"),
        Path.Combine("APK Modding", "Output APK"),
        Path.Combine("APK Modding", "Decompiled APK")
    };

    private static readonly string LocalAppDataRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ADB-Terminal");

    private static readonly object ToolsExtractSync = new();
    private static readonly object WorkspaceSync = new();
    private static bool _toolsExtracted;
    private static bool _platformToolsExtractAttempted;
    private static string? _cachedPlatformToolsAdb;
    private static (string SideloadDir, string InstallDir, string PushDir, string PullDir, string ScreenshotDir)? _cachedAdbWorkspaceDirs;
    private static (string InputDir, string OutputDir, string DecompiledDir)? _cachedApkWorkspaceDirs;

    private readonly object _sync = new();
    private readonly object _resolveSync = new();
    private CancellationTokenSource? _activeCts;
    private Process? _activeProcess;
    private string? _resolvedAdbPath;
    private string? _resolvedFastbootPath;
    private string? _resolvedToolsDir;
    private string _adbSourceLabel = "Belum diperiksa";

    public bool IsRunning
    {
        get { lock (_sync) return _activeProcess is not null || _activeCts is not null; }
    }

    public string AdbSourceLabel
    {
        get
        {
            EnsureAdbResolved();
            return _adbSourceLabel;
        }
    }

    public string? ResolvedAdbPath
    {
        get
        {
            EnsureAdbResolved();
            return _resolvedAdbPath;
        }
    }

    public event Action<bool>? RunningStateChanged;

    public void StopActiveProcess()
    {
        CancellationTokenSource? cts;
        Process? proc;
        lock (_sync)
        {
            cts = _activeCts;
            proc = _activeProcess;
        }

        try { cts?.Cancel(); } catch { }
        TryKillProcess(proc);
    }

    public string EnsureAdbResolved()
    {
        lock (_resolveSync)
        {
            if (!string.IsNullOrEmpty(_resolvedAdbPath)
                && !string.Equals(_resolvedAdbPath, "adb", StringComparison.OrdinalIgnoreCase)
                && File.Exists(_resolvedAdbPath))
            {
                return _resolvedAdbPath;
            }

            // 1. Cek folder Tools\platform-tools (atau legacy platform-tools) di sebelah aplikasi
            var adjacent = FindAdjacentExecutable("adb.exe");
            if (!string.IsNullOrEmpty(adjacent))
            {
                _resolvedAdbPath = adjacent;
                _resolvedToolsDir = Path.GetDirectoryName(adjacent);
                _adbSourceLabel = $"Bundled ({_resolvedToolsDir})";
                return _resolvedAdbPath;
            }

            // 2. Ekstrak platform-tools.zip yang tertanam di dalam .exe (hanya dicoba sekali per sesi)
            var extracted = TryExtractEmbeddedPlatformTools();
            if (!string.IsNullOrEmpty(extracted) && File.Exists(extracted))
            {
                _resolvedAdbPath = extracted;
                _resolvedToolsDir = Path.GetDirectoryName(extracted);
                _adbSourceLabel = $"Embedded Bundled ({_resolvedToolsDir})";
                return _resolvedAdbPath;
            }

            // 3. Fallback ke PATH sistem Windows
            var pathAdb = FindExecutableInPath("adb.exe");
            if (!string.IsNullOrEmpty(pathAdb))
            {
                _resolvedAdbPath = pathAdb;
                _resolvedToolsDir = Path.GetDirectoryName(pathAdb);
                _adbSourceLabel = $"System PATH ({pathAdb})";
                return _resolvedAdbPath;
            }

            _resolvedAdbPath = "adb";
            _resolvedToolsDir = null;
            _adbSourceLabel = "System PATH (adb tidak ditemukan)";
            return _resolvedAdbPath;
        }
    }

    public string? ResolveFastbootExecutable()
    {
        lock (_resolveSync)
        {
            if (!string.IsNullOrEmpty(_resolvedFastbootPath) && File.Exists(_resolvedFastbootPath))
            {
                return _resolvedFastbootPath;
            }

            EnsureAdbResolved();
            if (!string.IsNullOrEmpty(_resolvedToolsDir))
            {
                var candidate = Path.Combine(_resolvedToolsDir, "fastboot.exe");
                if (File.Exists(candidate))
                {
                    _resolvedFastbootPath = candidate;
                    return _resolvedFastbootPath;
                }
            }

            var adjacent = FindAdjacentExecutable("fastboot.exe");
            if (!string.IsNullOrEmpty(adjacent))
            {
                _resolvedFastbootPath = adjacent;
                return _resolvedFastbootPath;
            }

            var pathFb = FindExecutableInPath("fastboot.exe");
            if (!string.IsNullOrEmpty(pathFb))
            {
                _resolvedFastbootPath = pathFb;
                return _resolvedFastbootPath;
            }

            return null;
        }
    }

    private static string? FindAdjacentExecutable(string exeName)
    {
        var baseDir = AppContext.BaseDirectory;
        var candidate = Path.Combine(baseDir, "Tools", "platform-tools", exeName);
        if (File.Exists(candidate)) return candidate;

        candidate = Path.Combine(baseDir, "platform-tools", exeName);
        if (File.Exists(candidate)) return candidate;

        candidate = Path.Combine(baseDir, exeName);
        return File.Exists(candidate) ? candidate : null;
    }

    private static string? TryExtractEmbeddedPlatformTools()
    {
        lock (ToolsExtractSync)
        {
            if (_platformToolsExtractAttempted)
            {
                return _cachedPlatformToolsAdb is not null && File.Exists(_cachedPlatformToolsAdb)
                    ? _cachedPlatformToolsAdb
                    : null;
            }

            _platformToolsExtractAttempted = true;
            var dir = TryExtractEmbeddedBundle(
                EmbeddedPlatformToolsResource,
                Path.Combine("Tools", "platform-tools"),
                "adb.exe");
            if (string.IsNullOrEmpty(dir)) return null;

            var adb = Path.Combine(dir, "adb.exe");
            _cachedPlatformToolsAdb = File.Exists(adb) ? adb : null;
            return _cachedPlatformToolsAdb;
        }
    }

    public static void EnsureToolsExtracted()
    {
        if (_toolsExtracted) return;
        lock (ToolsExtractSync)
        {
            if (_toolsExtracted) return;
            _toolsExtracted = true;
            TryExtractEmbeddedBundle(EmbeddedToolsResource, "Tools", "APKEditor.jar");
        }
    }

    private static string? TryExtractEmbeddedBundle(string resourceName, string folderName, string probeFile)
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream(resourceName);
            if (stream is null) return null;

            string hashHex;
            using (var sha = SHA256.Create())
            {
                hashHex = Convert.ToHexString(sha.ComputeHash(stream))[..12];
            }

            var primaryRoot = Path.Combine(AppContext.BaseDirectory, folderName);
            var extractedDir = TryExtractZipToFolder(stream, primaryRoot, hashHex, folderName, probeFile);
            if (!string.IsNullOrEmpty(extractedDir)) return extractedDir;

            var fallbackRoot = Path.Combine(LocalAppDataRoot, folderName);
            return TryExtractZipToFolder(stream, fallbackRoot, hashHex, folderName, probeFile);
        }
        catch
        {
            return null;
        }
    }

    private static string? TryExtractZipToFolder(
        Stream zipStream,
        string targetRoot,
        string hashHex,
        string folderName,
        string probeFile)
    {
        try
        {
            var probePath = Path.Combine(targetRoot, probeFile);
            var stampFile = Path.Combine(targetRoot, ".bundle-version");

            if (File.Exists(probePath) && File.Exists(stampFile))
            {
                var currentStamp = File.ReadAllText(stampFile).Trim();
                if (string.Equals(currentStamp, hashHex, StringComparison.OrdinalIgnoreCase))
                {
                    return targetRoot;
                }
            }

            Directory.CreateDirectory(targetRoot);

            var fullTargetRoot = Path.GetFullPath(targetRoot);
            var fullTargetRootWithSep = fullTargetRoot.EndsWith(Path.DirectorySeparatorChar)
                ? fullTargetRoot
                : fullTargetRoot + Path.DirectorySeparatorChar;

            zipStream.Position = 0;
            var fullPrefix = folderName + Path.DirectorySeparatorChar;
            var leafPrefix = Path.GetFileName(folderName) + Path.DirectorySeparatorChar;
            var createdDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { fullTargetRoot };

            using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Read, leaveOpen: true))
            {
                foreach (var entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;

                    var relPath = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                    if (relPath.StartsWith(fullPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        relPath = relPath[fullPrefix.Length..];
                    }
                    else if (relPath.StartsWith(leafPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        relPath = relPath[leafPrefix.Length..];
                    }
                    if (string.IsNullOrWhiteSpace(relPath)) continue;

                    var destPath = Path.GetFullPath(Path.Combine(fullTargetRoot, relPath));
                    if (!destPath.StartsWith(fullTargetRootWithSep, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var destDir = Path.GetDirectoryName(destPath);
                    if (!string.IsNullOrEmpty(destDir) && createdDirs.Add(destDir))
                    {
                        Directory.CreateDirectory(destDir);
                    }

                    entry.ExtractToFile(destPath, overwrite: true);
                }
            }

            File.WriteAllText(stampFile, hashHex);
            return File.Exists(probePath) ? targetRoot : null;
        }
        catch
        {
            return null;
        }
    }

    private static string? FindExecutableInPath(string exeName)
    {
        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathEnv)) return null;

        foreach (var segment in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var dir = segment.Trim().Trim('"');
            if (dir.Length == 0) continue;
            try
            {
                var candidate = Path.Combine(dir, exeName);
                if (File.Exists(candidate)) return candidate;
            }
            catch { }
        }
        return null;
    }

    public static string? ResolveJavaExecutable()
    {
        var javaHome = Environment.GetEnvironmentVariable("JAVA_HOME");
        if (!string.IsNullOrWhiteSpace(javaHome))
        {
            var candidate = Path.Combine(javaHome.Trim().Trim('"'), "bin", "java.exe");
            if (File.Exists(candidate)) return candidate;
        }
        return FindExecutableInPath("java.exe");
    }

    public static string? ResolveJarTool(string envVarName, params string[] patterns)
    {
        EnsureToolsExtracted();

        var envPath = Environment.GetEnvironmentVariable(envVarName);
        if (!string.IsNullOrWhiteSpace(envPath))
        {
            var trimmed = envPath.Trim().Trim('"');
            if (File.Exists(trimmed)) return Path.GetFullPath(trimmed);
        }

        foreach (var dir in GetToolSearchDirs())
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) continue;
            foreach (var pat in patterns)
            {
                try
                {
                    string? best = null;
                    foreach (var file in Directory.EnumerateFiles(dir, pat, SearchOption.TopDirectoryOnly))
                    {
                        if (best is null || StringComparer.OrdinalIgnoreCase.Compare(file, best) < 0)
                        {
                            best = file;
                        }
                    }
                    if (!string.IsNullOrEmpty(best)) return best;
                }
                catch { }
            }
        }
        return null;
    }

    public static (string? Kind, string? Path) ResolveApktool()
    {
        var jar = ResolveJarTool("APKTOOL_JAR", "apktool.jar", "apktool_*.jar", "apktool*.jar");
        if (!string.IsNullOrEmpty(jar)) return ("jar", jar);

        foreach (var dir in GetToolSearchDirs())
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) continue;
            foreach (var name in ApktoolBinaryNames)
            {
                var p = Path.Combine(dir, name);
                if (File.Exists(p)) return (name.EndsWith(".bat", StringComparison.OrdinalIgnoreCase) ? "bat" : "exe", p);
            }
        }

        var pathExe = FindExecutableInPath("apktool.exe");
        if (!string.IsNullOrEmpty(pathExe)) return ("exe", pathExe);

        var pathBat = FindExecutableInPath("apktool.bat") ?? FindExecutableInPath("apktool.cmd");
        if (!string.IsNullOrEmpty(pathBat)) return ("bat", pathBat);

        return (null, null);
    }

    private static string[] GetToolSearchDirs()
    {
        var baseDir = AppContext.BaseDirectory;
        return new[]
        {
            Environment.CurrentDirectory,
            Path.Combine(baseDir, "Tools"),
            Path.Combine(baseDir, "Tools", "apkeditor"),
            Path.Combine(baseDir, "Tools", "apktool"),
            Path.Combine(baseDir, "apkeditor"),
            Path.Combine(baseDir, "apktool"),
            baseDir,
            Path.Combine(LocalAppDataRoot, "Tools")
        };
    }

    private static string EnsureWritableWorkspaceRoot(string[] probeFolders)
    {
        var roots = new[] { AppContext.BaseDirectory, LocalAppDataRoot };
        foreach (var root in roots)
        {
            try
            {
                foreach (var folder in probeFolders)
                {
                    Directory.CreateDirectory(Path.Combine(root, folder));
                }
                return root;
            }
            catch { }
        }
        return AppContext.BaseDirectory;
    }

    public static (string SideloadDir, string InstallDir, string PushDir, string PullDir, string ScreenshotDir) GetAdbWorkspaceDirs()
    {
        if (_cachedAdbWorkspaceDirs is { } cached) return cached;

        lock (WorkspaceSync)
        {
            if (_cachedAdbWorkspaceDirs is { } existing) return existing;

            var root = EnsureWritableWorkspaceRoot(AdbWorkspaceRelativeDirs);
            var dirs = (
                Path.Combine(root, AdbWorkspaceRelativeDirs[0]),
                Path.Combine(root, AdbWorkspaceRelativeDirs[1]),
                Path.Combine(root, AdbWorkspaceRelativeDirs[2]),
                Path.Combine(root, AdbWorkspaceRelativeDirs[3]),
                Path.Combine(root, AdbWorkspaceRelativeDirs[4]));
            _cachedAdbWorkspaceDirs = dirs;
            return dirs;
        }
    }

    public static (string InputDir, string OutputDir, string DecompiledDir) GetApkWorkspaceDirs()
    {
        if (_cachedApkWorkspaceDirs is { } cached) return cached;

        lock (WorkspaceSync)
        {
            if (_cachedApkWorkspaceDirs is { } existing) return existing;

            var root = EnsureWritableWorkspaceRoot(ApkWorkspaceRelativeDirs);
            var dirs = (
                Path.Combine(root, ApkWorkspaceRelativeDirs[0]),
                Path.Combine(root, ApkWorkspaceRelativeDirs[1]),
                Path.Combine(root, ApkWorkspaceRelativeDirs[2]));
            _cachedApkWorkspaceDirs = dirs;
            return dirs;
        }
    }

    public static void EnsureAllWorkspaceFolders()
    {
        var (sl, ins, push, pull, ss) = GetAdbWorkspaceDirs();
        var (inp, outp, dec) = GetApkWorkspaceDirs();
        foreach (var dir in new[] { sl, ins, push, pull, ss, inp, outp, dec })
        {
            try { Directory.CreateDirectory(dir); } catch { }
        }
    }

    public Task<int> RunAdbAsync(
        IEnumerable<string> args,
        string? targetSerial,
        Action<ChatLine> emit,
        CancellationToken externalCt = default)
    {
        var psi = CreateStartInfo(args, targetSerial);
        return RunStreamingProcessAsync(psi, AdbNotFoundMessage, emit, externalCt);
    }

    public Task<int> RunFastbootAsync(
        IEnumerable<string> args,
        string? targetSerial,
        Action<ChatLine> emit,
        CancellationToken externalCt = default)
    {
        var fastbootExe = ResolveFastbootExecutable();
        if (string.IsNullOrEmpty(fastbootExe))
        {
            emit(ChatLine.Single(
                "[Fastboot] 'fastboot.exe' tidak ditemukan (baik di platform-tools maupun di PATH Windows).",
                ChatColor.Red));
            return Task.FromResult(-1);
        }

        var fullArgs = new List<string>();
        if (!string.IsNullOrWhiteSpace(targetSerial))
        {
            fullArgs.Add("-s");
            fullArgs.Add(targetSerial);
        }
        fullArgs.AddRange(args);

        return RunExecutableAsync(
            fastbootExe,
            fullArgs,
            "[Fastboot] Gagal menjalankan fastboot.exe.",
            emit,
            externalCt);
    }

    public Task<int> RunExecutableAsync(
        string executable,
        IEnumerable<string> args,
        string notFoundMessage,
        Action<ChatLine> emit,
        CancellationToken externalCt = default)
    {
        var psi = new ProcessStartInfo(executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Environment.CurrentDirectory,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var arg in args)
        {
            psi.ArgumentList.Add(arg);
        }
        return RunStreamingProcessAsync(psi, notFoundMessage, emit, externalCt);
    }

    private Task<int> RunStreamingProcessAsync(
        ProcessStartInfo psi,
        string notFoundMessage,
        Action<ChatLine> emit,
        CancellationToken externalCt) =>
        RunProcessCoreAsync(
            psi,
            line => emit(ChatLine.Single(line, ChatColor.White)),
            line => emit(ChatLine.Single(line, ChatColor.Yellow)),
            () => emit(ChatLine.Single("[ADB] Gagal memulai proses.", ChatColor.Red)),
            () => emit(ChatLine.Single("[ADB] Proses dihentikan oleh user.", ChatColor.Yellow)),
            () => emit(ChatLine.Single(notFoundMessage, ChatColor.Red)),
            externalCt);

    public async Task<(int ExitCode, List<string> Stdout, List<string> Stderr)> RunAdbCaptureAsync(
        IEnumerable<string> args,
        string? targetSerial,
        CancellationToken externalCt = default)
    {
        var stdout = new List<string>();
        var stderr = new List<string>();
        var psi = CreateStartInfo(args, targetSerial);

        var exitCode = await RunProcessCoreAsync(
            psi,
            line => stdout.Add(line),
            line => stderr.Add(line),
            onStartFailed: null,
            onCanceled: null,
            onNotFound: () => stderr.Add(AdbNotFoundShort),
            externalCt).ConfigureAwait(false);

        return (exitCode, stdout, stderr);
    }

    private async Task<int> RunProcessCoreAsync(
        ProcessStartInfo psi,
        Action<string> onStdout,
        Action<string> onStderr,
        Action? onStartFailed,
        Action? onCanceled,
        Action? onNotFound,
        CancellationToken externalCt)
    {
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
        using var proc = new Process { StartInfo = psi };

        var stdoutDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var stderrDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        proc.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) stdoutDone.TrySetResult(true);
            else onStdout(e.Data);
        };

        proc.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) stderrDone.TrySetResult(true);
            else onStderr(e.Data);
        };

        SetActive(linkedCts, proc);
        try
        {
            if (!proc.Start())
            {
                onStartFailed?.Invoke();
                return -1;
            }

            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();

            var canceled = false;
            try
            {
                await proc.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                canceled = true;
                TryKillProcess(proc);
                onCanceled?.Invoke();
            }

            var ioTask = Task.WhenAll(stdoutDone.Task, stderrDone.Task);
            if (canceled)
            {
                await Task.WhenAny(ioTask, Task.Delay(1500)).ConfigureAwait(false);
            }
            else
            {
                await ioTask.ConfigureAwait(false);
            }

            return proc.HasExited ? proc.ExitCode : -1;
        }
        catch (Win32Exception)
        {
            onNotFound?.Invoke();
            return -1;
        }
        finally
        {
            ClearActive(linkedCts, proc);
        }
    }

    public async Task<(bool Ok, string? Error)> CaptureScreenshotAsync(
        string? targetSerial,
        string outputPath,
        CancellationToken externalCt = default)
    {
        var adbExe = EnsureAdbResolved();
        var psi = new ProcessStartInfo(adbExe)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        ConfigureAdbEnvironment(psi);

        if (!string.IsNullOrEmpty(targetSerial))
        {
            psi.ArgumentList.Add("-s");
            psi.ArgumentList.Add(targetSerial);
        }
        psi.ArgumentList.Add("exec-out");
        psi.ArgumentList.Add("screencap");
        psi.ArgumentList.Add("-p");

        var outputDir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
        using var proc = new Process { StartInfo = psi };
        SetActive(linkedCts, proc);
        try
        {
            if (!proc.Start()) return (false, "Gagal memulai adb exec-out screencap.");

            var errTask = proc.StandardError.ReadToEndAsync(linkedCts.Token);
            await using (var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await proc.StandardOutput.BaseStream.CopyToAsync(fs, linkedCts.Token).ConfigureAwait(false);
            }

            await proc.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);
            var errText = await errTask.ConfigureAwait(false);

            if (proc.ExitCode != 0)
            {
                TryDeleteFile(outputPath);
                return (false, string.IsNullOrWhiteSpace(errText) ? "screencap gagal." : errText.Trim());
            }
            return (true, null);
        }
        catch (Win32Exception)
        {
            TryDeleteFile(outputPath);
            return (false, AdbNotFoundShort);
        }
        catch (OperationCanceledException)
        {
            TryKillProcess(proc);
            TryDeleteFile(outputPath);
            return (false, "Screenshot dibatalkan.");
        }
        finally
        {
            ClearActive(linkedCts, proc);
        }
    }

    public async Task<List<string>> GetConnectedDevicesAsync(CancellationToken ct = default)
    {
        var adbTask = QueryAdbDevicesAsync(ct);
        var fastbootTask = QueryFastbootDevicesAsync(ct);

        await Task.WhenAll(adbTask, fastbootTask).ConfigureAwait(false);

        var adbDevices = await adbTask.ConfigureAwait(false);
        var fastbootDevices = await fastbootTask.ConfigureAwait(false);

        if (fastbootDevices.Count == 0) return adbDevices;
        if (adbDevices.Count == 0) return fastbootDevices;

        var seen = new HashSet<string>(adbDevices, StringComparer.OrdinalIgnoreCase);
        foreach (var serial in fastbootDevices)
        {
            if (seen.Add(serial))
            {
                adbDevices.Add(serial);
            }
        }
        return adbDevices;
    }

    private async Task<List<string>> QueryAdbDevicesAsync(CancellationToken ct)
    {
        var list = new List<string>();
        try
        {
            var psi = CreateStartInfo(new[] { "devices" }, null);
            var output = await RunQuickCaptureStdoutAsync(psi, ct).ConfigureAwait(false);
            if (string.IsNullOrEmpty(output)) return list;

            var lines = output.Split(LineSeparators, StringSplitOptions.RemoveEmptyEntries);
            for (var i = 1; i < lines.Length; i++)
            {
                var m = AdbDeviceLineRegex.Match(lines[i].Trim());
                if (m.Success)
                {
                    list.Add(m.Groups[1].Value);
                }
            }
        }
        catch { }
        return list;
    }

    private async Task<List<string>> QueryFastbootDevicesAsync(CancellationToken ct)
    {
        var list = new List<string>();
        try
        {
            var fbExe = ResolveFastbootExecutable();
            if (string.IsNullOrEmpty(fbExe)) return list;

            var fbPsi = new ProcessStartInfo(fbExe)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            fbPsi.ArgumentList.Add("devices");

            var output = await RunQuickCaptureStdoutAsync(fbPsi, ct).ConfigureAwait(false);
            if (string.IsNullOrEmpty(output)) return list;

            foreach (var rawLine in output.Split(LineSeparators, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = rawLine.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2
                    && (parts[1].Equals("fastboot", StringComparison.OrdinalIgnoreCase)
                        || parts[1].Equals("device", StringComparison.OrdinalIgnoreCase)))
                {
                    list.Add(parts[0]);
                }
            }
        }
        catch { }
        return list;
    }

    private static async Task<string?> RunQuickCaptureStdoutAsync(ProcessStartInfo psi, CancellationToken ct)
    {
        using var proc = new Process { StartInfo = psi };
        if (!proc.Start()) return null;

        // Baca stdout dan stderr secara paralel agar tidak deadlock saat buffer penuh
        var stdoutTask = proc.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = proc.StandardError.ReadToEndAsync(ct);

        try
        {
            await Task.WhenAll(stdoutTask, stderrTask, proc.WaitForExitAsync(ct)).ConfigureAwait(false);
            return await stdoutTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            TryKillProcess(proc);
            throw;
        }
    }

    private ProcessStartInfo CreateStartInfo(IEnumerable<string> args, string? targetSerial)
    {
        var adbExe = EnsureAdbResolved();
        var psi = new ProcessStartInfo(adbExe)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        ConfigureAdbEnvironment(psi);

        if (!string.IsNullOrEmpty(targetSerial))
        {
            psi.ArgumentList.Add("-s");
            psi.ArgumentList.Add(targetSerial);
        }
        foreach (var arg in args)
        {
            psi.ArgumentList.Add(arg);
        }
        return psi;
    }

    private void ConfigureAdbEnvironment(ProcessStartInfo psi)
    {
        if (string.IsNullOrEmpty(_resolvedToolsDir)) return;
        var curPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        psi.Environment["PATH"] = $"{_resolvedToolsDir}{Path.PathSeparator}{curPath}";
    }

    private void SetActive(CancellationTokenSource cts, Process proc)
    {
        lock (_sync)
        {
            _activeCts = cts;
            _activeProcess = proc;
        }
        RunningStateChanged?.Invoke(true);
    }

    private void ClearActive(CancellationTokenSource cts, Process proc)
    {
        var cleared = false;
        lock (_sync)
        {
            if (ReferenceEquals(_activeCts, cts))
            {
                _activeCts = null;
                cleared = true;
            }
            if (ReferenceEquals(_activeProcess, proc))
            {
                _activeProcess = null;
                cleared = true;
            }
        }
        if (cleared) RunningStateChanged?.Invoke(false);
    }

    private static void TryKillProcess(Process? proc)
    {
        try
        {
            if (proc is not null && !proc.HasExited)
            {
                proc.Kill(entireProcessTree: true);
            }
        }
        catch { }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch { }
    }
}
