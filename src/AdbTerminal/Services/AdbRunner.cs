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
    private static readonly object ToolsExtractSync = new();
    private static bool _toolsExtracted;

    private readonly object _sync = new();
    private readonly object _resolveSync = new();
    private CancellationTokenSource? _activeCts;
    private Process? _activeProcess;
    private string? _resolvedAdbPath;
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
        try
        {
            if (proc is not null && !proc.HasExited)
            {
                proc.Kill(entireProcessTree: true);
            }
        }
        catch { }
    }

    public string EnsureAdbResolved()
    {
        lock (_resolveSync)
        {
            if (!string.IsNullOrEmpty(_resolvedAdbPath) && File.Exists(_resolvedAdbPath))
            {
                return _resolvedAdbPath;
            }

            // 1. Cek folder platform-tools tepat di sebelah aplikasi
            var baseDir = AppContext.BaseDirectory;
            var adjacentCandidates = new[]
            {
                Path.Combine(baseDir, "platform-tools", "adb.exe"),
                Path.Combine(baseDir, "adb.exe")
            };
            foreach (var candidate in adjacentCandidates)
            {
                if (File.Exists(candidate))
                {
                    _resolvedAdbPath = candidate;
                    _resolvedToolsDir = Path.GetDirectoryName(candidate);
                    _adbSourceLabel = $"Bundled ({_resolvedToolsDir})";
                    return _resolvedAdbPath;
                }
            }

            // 2. Ekstrak platform-tools.zip yang tertanam di dalam .exe (jika ada)
            var extracted = TryExtractEmbeddedPlatformTools();
            if (!string.IsNullOrEmpty(extracted) && File.Exists(extracted))
            {
                _resolvedAdbPath = extracted;
                _resolvedToolsDir = Path.GetDirectoryName(extracted);
                _adbSourceLabel = $"Embedded Bundled ({_resolvedToolsDir})";
                return _resolvedAdbPath;
            }

            // 3. Fallback ke PATH sistem Windows
            var pathAdb = FindAdbInPath();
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

    private static string? TryExtractEmbeddedPlatformTools()
    {
        var dir = TryExtractEmbeddedBundle(EmbeddedPlatformToolsResource, "platform-tools", "adb.exe");
        if (string.IsNullOrEmpty(dir)) return null;
        var adb = Path.Combine(dir, "adb.exe");
        return File.Exists(adb) ? adb : null;
    }

    public static void EnsureToolsExtracted()
    {
        lock (ToolsExtractSync)
        {
            if (_toolsExtracted) return;
            _toolsExtracted = true;
            TryExtractEmbeddedBundle(EmbeddedToolsResource, "tools", "APKEditor.jar");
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

            var candidates = new[]
            {
                Path.Combine(AppContext.BaseDirectory, folderName),
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ADB-Terminal",
                    folderName)
            };

            foreach (var targetRoot in candidates)
            {
                var extractedDir = TryExtractZipToFolder(stream, targetRoot, hashHex, folderName, probeFile);
                if (!string.IsNullOrEmpty(extractedDir))
                {
                    return extractedDir;
                }
            }
            return null;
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

            zipStream.Position = 0;
            var folderPrefix = folderName + Path.DirectorySeparatorChar;
            using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Read, leaveOpen: true))
            {
                foreach (var entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;

                    var relPath = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                    if (relPath.StartsWith(folderPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        relPath = relPath[folderPrefix.Length..];
                    }
                    if (string.IsNullOrWhiteSpace(relPath)) continue;

                    var destPath = Path.GetFullPath(Path.Combine(targetRoot, relPath));
                    if (!destPath.StartsWith(Path.GetFullPath(targetRoot), StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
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
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim().Trim('"'), exeName);
                if (File.Exists(candidate)) return candidate;
            }
            catch { }
        }
        return null;
    }

    private static string? FindAdbInPath() => FindExecutableInPath("adb.exe");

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
        if (!string.IsNullOrWhiteSpace(envPath) && File.Exists(envPath.Trim('"')))
        {
            return Path.GetFullPath(envPath.Trim('"'));
        }

        var localTools = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ADB-Terminal",
            "tools");

        var dirs = new[]
        {
            Environment.CurrentDirectory,
            Path.Combine(AppContext.BaseDirectory, "tools"),
            Path.Combine(AppContext.BaseDirectory, "apkeditor"),
            Path.Combine(AppContext.BaseDirectory, "apktool"),
            AppContext.BaseDirectory,
            localTools
        };

        foreach (var dir in dirs)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) continue;
            foreach (var pat in patterns)
            {
                try
                {
                    var match = Directory.EnumerateFiles(dir, pat, SearchOption.TopDirectoryOnly)
                        .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                        .FirstOrDefault();
                    if (!string.IsNullOrEmpty(match)) return match;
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

        var dirs = new[]
        {
            Environment.CurrentDirectory,
            Path.Combine(AppContext.BaseDirectory, "tools"),
            Path.Combine(AppContext.BaseDirectory, "apktool"),
            AppContext.BaseDirectory
        };
        foreach (var dir in dirs)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) continue;
            foreach (var name in new[] { "apktool.exe", "apktool.bat" })
            {
                var p = Path.Combine(dir, name);
                if (File.Exists(p)) return (name.EndsWith(".bat") ? "bat" : "exe", p);
            }
        }

        var pathExe = FindExecutableInPath("apktool.exe");
        if (!string.IsNullOrEmpty(pathExe)) return ("exe", pathExe);

        var pathBat = FindExecutableInPath("apktool.bat") ?? FindExecutableInPath("apktool.cmd");
        if (!string.IsNullOrEmpty(pathBat)) return ("bat", pathBat);

        return (null, null);
    }

    public static (string InputDir, string OutputDir, string DecompiledDir) GetApkWorkspaceDirs()
    {
        var roots = new[]
        {
            AppContext.BaseDirectory,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ADB-Terminal")
        };

        foreach (var root in roots)
        {
            var inDir = Path.Combine(root, "Input APK");
            var outDir = Path.Combine(root, "Output APK");
            var decDir = Path.Combine(root, "Decompiled APK");
            try
            {
                Directory.CreateDirectory(inDir);
                Directory.CreateDirectory(outDir);
                Directory.CreateDirectory(decDir);
                return (inDir, outDir, decDir);
            }
            catch { }
        }

        return (
            Path.Combine(AppContext.BaseDirectory, "Input APK"),
            Path.Combine(AppContext.BaseDirectory, "Output APK"),
            Path.Combine(AppContext.BaseDirectory, "Decompiled APK"));
    }

    public static void EnsureApkWorkspaceFolders() => _ = GetApkWorkspaceDirs();

    public async Task<int> RunAdbAsync(
        IEnumerable<string> args,
        string? targetSerial,
        Action<ChatLine> emit,
        CancellationToken externalCt = default)
    {
        var psi = CreateStartInfo(args, targetSerial);
        return await RunStreamingProcessAsync(
            psi,
            "[ADB] 'adb.exe' tidak ditemukan (baik bawaan maupun di PATH Windows).",
            emit,
            externalCt).ConfigureAwait(false);
    }

    public async Task<int> RunExecutableAsync(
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
        return await RunStreamingProcessAsync(psi, notFoundMessage, emit, externalCt).ConfigureAwait(false);
    }

    private async Task<int> RunStreamingProcessAsync(
        ProcessStartInfo psi,
        string notFoundMessage,
        Action<ChatLine> emit,
        CancellationToken externalCt)
    {
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
        using var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };

        var stdoutDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var stderrDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        proc.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) stdoutDone.TrySetResult(true);
            else emit(ChatLine.Single(e.Data, ChatColor.White));
        };

        proc.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) stderrDone.TrySetResult(true);
            else emit(ChatLine.Single(e.Data, ChatColor.Yellow));
        };

        SetActive(linkedCts, proc);
        try
        {
            if (!proc.Start())
            {
                emit(ChatLine.Single("[ADB] Gagal memulai proses.", ChatColor.Red));
                return -1;
            }

            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();

            try
            {
                await proc.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                try { if (!proc.HasExited) proc.Kill(entireProcessTree: true); } catch { }
                emit(ChatLine.Single("[ADB] Proses dihentikan oleh user.", ChatColor.Yellow));
            }

            await Task.WhenAll(stdoutDone.Task, stderrDone.Task).ConfigureAwait(false);
            return proc.HasExited ? proc.ExitCode : -1;
        }
        catch (Win32Exception)
        {
            emit(ChatLine.Single(notFoundMessage, ChatColor.Red));
            return -1;
        }
        finally
        {
            ClearActive(linkedCts, proc);
        }
    }

    public async Task<(int ExitCode, List<string> Stdout, List<string> Stderr)> RunAdbCaptureAsync(
        IEnumerable<string> args,
        string? targetSerial,
        CancellationToken externalCt = default)
    {
        var stdout = new List<string>();
        var stderr = new List<string>();
        var psi = CreateStartInfo(args, targetSerial);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
        using var proc = new Process { StartInfo = psi };

        var stdoutDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var stderrDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        proc.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) stdoutDone.TrySetResult(true);
            else lock (stdout) stdout.Add(e.Data);
        };
        proc.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) stderrDone.TrySetResult(true);
            else lock (stderr) stderr.Add(e.Data);
        };

        SetActive(linkedCts, proc);
        try
        {
            if (!proc.Start()) return (-1, stdout, stderr);
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();

            try
            {
                await proc.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                try { if (!proc.HasExited) proc.Kill(entireProcessTree: true); } catch { }
            }

            await Task.WhenAll(stdoutDone.Task, stderrDone.Task).ConfigureAwait(false);
            return (proc.HasExited ? proc.ExitCode : -1, stdout, stderr);
        }
        catch (Win32Exception)
        {
            stderr.Add("'adb.exe' tidak ditemukan (baik bawaan maupun di PATH Windows).");
            return (-1, stdout, stderr);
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
        if (!string.IsNullOrEmpty(_resolvedToolsDir))
        {
            var curPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            psi.EnvironmentVariables["PATH"] = $"{_resolvedToolsDir};{curPath}";
        }
        if (!string.IsNullOrEmpty(targetSerial))
        {
            psi.ArgumentList.Add("-s");
            psi.ArgumentList.Add(targetSerial);
        }
        psi.ArgumentList.Add("exec-out");
        psi.ArgumentList.Add("screencap");
        psi.ArgumentList.Add("-p");

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
        using var proc = new Process { StartInfo = psi };
        SetActive(linkedCts, proc);
        try
        {
            if (!proc.Start()) return (false, "Gagal memulai adb exec-out screencap.");

            var errTask = proc.StandardError.ReadToEndAsync(linkedCts.Token);
            await using (var fs = File.Create(outputPath))
            {
                await proc.StandardOutput.BaseStream.CopyToAsync(fs, linkedCts.Token).ConfigureAwait(false);
            }

            await proc.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);
            var errText = await errTask.ConfigureAwait(false);

            if (proc.ExitCode != 0)
            {
                try { File.Delete(outputPath); } catch { }
                return (false, string.IsNullOrWhiteSpace(errText) ? "screencap gagal." : errText.Trim());
            }
            return (true, null);
        }
        catch (Win32Exception)
        {
            return (false, "'adb.exe' tidak ditemukan (baik bawaan maupun di PATH Windows).");
        }
        catch (OperationCanceledException)
        {
            try { if (!proc.HasExited) proc.Kill(entireProcessTree: true); } catch { }
            return (false, "Screenshot dibatalkan.");
        }
        finally
        {
            ClearActive(linkedCts, proc);
        }
    }

    public async Task<List<string>> GetConnectedDevicesAsync(CancellationToken ct = default)
    {
        var psi = CreateStartInfo(new[] { "devices" }, null);
        using var proc = new Process { StartInfo = psi };
        try
        {
            if (!proc.Start()) return new List<string>();
            var output = await proc.StandardOutput.ReadToEndAsync(ct).ConfigureAwait(false);
            await proc.WaitForExitAsync(ct).ConfigureAwait(false);

            var list = new List<string>();
            foreach (var rawLine in output.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries).Skip(1))
            {
                var m = Regex.Match(rawLine.Trim(), @"^(\S+)\s+(device|recovery|sideload)\b");
                if (m.Success)
                {
                    list.Add(m.Groups[1].Value);
                }
            }
            return list;
        }
        catch
        {
            return new List<string>();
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
        if (!string.IsNullOrEmpty(_resolvedToolsDir))
        {
            var curPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            psi.EnvironmentVariables["PATH"] = $"{_resolvedToolsDir};{curPath}";
        }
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
        lock (_sync)
        {
            if (ReferenceEquals(_activeCts, cts)) _activeCts = null;
            if (ReferenceEquals(_activeProcess, proc)) _activeProcess = null;
        }
        RunningStateChanged?.Invoke(false);
    }
}
