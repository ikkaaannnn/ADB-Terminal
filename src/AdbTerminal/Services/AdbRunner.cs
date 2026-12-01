using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using AdbTerminal.Models;

namespace AdbTerminal.Services;

public sealed class AdbRunner
{
    private readonly object _sync = new();
    private CancellationTokenSource? _activeCts;
    private Process? _activeProcess;

    public bool IsRunning
    {
        get { lock (_sync) return _activeProcess is not null || _activeCts is not null; }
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

    public async Task<int> RunAdbAsync(
        IEnumerable<string> args,
        string? targetSerial,
        Action<ChatLine> emit,
        CancellationToken externalCt = default)
    {
        var psi = CreateStartInfo(args, targetSerial);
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
            else emit(ChatLine.Single(e.Data, ChatColor.Red));
        };

        SetActive(linkedCts, proc);
        try
        {
            if (!proc.Start())
            {
                emit(ChatLine.Single("[ADB] Gagal memulai proses adb.", ChatColor.Red));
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
            emit(ChatLine.Single("[ADB] 'adb.exe' tidak ditemukan di PATH Windows. Install Android Platform Tools dan tambahkan ke PATH.", ChatColor.Red));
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
            stderr.Add("'adb.exe' tidak ditemukan di PATH Windows.");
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
        var psi = new ProcessStartInfo("adb")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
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
            return (false, "'adb.exe' tidak ditemukan di PATH Windows.");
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

    private static ProcessStartInfo CreateStartInfo(IEnumerable<string> args, string? targetSerial)
    {
        var psi = new ProcessStartInfo("adb")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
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
