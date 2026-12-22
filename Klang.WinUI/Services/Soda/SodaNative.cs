using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Klang_WinUI.Services.Soda;

/// <summary>定位受支持的官方原生组件（只读；不启动官方客户端，不读它的账号数据）。</summary>
internal static class SodaNative
{
    public sealed record Components(string Root, string DeviceNode, string BdmsNode, string MetaSec, SodaClientVersion Version);

    /// <summary>物理用户目录优先：开发环境可能重定向 LOCALAPPDATA，这里直接拼真实用户配置文件路径。</summary>
    private static IEnumerable<string> CandidateRoots()
    {
        var profile = Environment.GetEnvironmentVariable("USERPROFILE");
        if (!string.IsNullOrWhiteSpace(profile))
            yield return Path.Combine(profile, "AppData", "Local", "Programs", "Soda Music");
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Soda Music");
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Soda Music");
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Soda Music");
    }

    public static Components? Locate(out string? note) => Locate(CandidateRoots(), out note);

    /// <summary>优先选择较新的受支持版本，并要求三个组件都来自同一安装目录。</summary>
    internal static Components? Locate(IEnumerable<string> roots, out string? note)
    {
        note = null;
        var overrideDir = Environment.GetEnvironmentVariable("KLANG_SODA_SDK_DIR");
        if (!string.IsNullOrWhiteSpace(overrideDir) && Directory.Exists(overrideDir))
        {
            // 未标注版本的既有开发目录沿用旧配置。官方版本目录可直接指定。
            var version = SodaClientVersion.Find(Path.GetFileName(Path.TrimEndingDirectorySeparator(overrideDir)))
                ?? SodaClientVersion.Legacy;
            var components = Inspect(overrideDir, version);
            if (components != null) return components;
            note = "KLANG_SODA_SDK_DIR 中的官方汽水组件不齐全";
        }

        var installed = roots.Distinct(StringComparer.OrdinalIgnoreCase)
            .SelectMany(VersionDirs)
            .OrderByDescending(entry => entry.Number)
            .ToArray();
        foreach (var entry in installed)
        {
            if (SodaClientVersion.Find(Path.GetFileName(entry.Dir)) is not { } version) continue;
            var components = Inspect(entry.Dir, version);
            if (components != null) { note = null; return components; }
            note ??= $"官方汽水音乐 {version.Name} 的运行组件不齐全，请修复安装";
        }
        note ??= installed.Length > 0
            ? $"当前安装的是汽水音乐 {installed[0].Number}，Klang Soda 支持 3.7.0 和 3.9.0"
            : "未找到官方汽水音乐 3.7.0 或 3.9.0，请先安装";
        return null;
    }

    private static Components? Inspect(string dir, SodaClientVersion version)
    {
        var device = FindFile(dir, "device.node");
        var bdms = FindFile(dir, "bdms.node");
        if (device == null || bdms == null) return null;
        // metasecml.dll 有多个副本（如 mssdk\ 与 app.asar.unpacked\），优先取与 bdms.node 同目录的那份。
        var meta = NearbyMeta(bdms) ?? NearbyMeta(device) ?? FindFile(dir, "metasecml.dll");
        return meta == null ? null : new Components(dir, device, bdms, meta, version);
    }

    private static string? NearbyMeta(string? module)
    {
        if (string.IsNullOrEmpty(module)) return null;
        var candidate = Path.Combine(Path.GetDirectoryName(module)!, "metasecml.dll");
        return File.Exists(candidate) ? candidate : null;
    }

    private static IEnumerable<(string Dir, Version Number)> VersionDirs(string root)
    {
        string[] dirs;
        if (!Directory.Exists(root)) yield break;
        try { dirs = Directory.GetDirectories(root); } catch { yield break; }
        foreach (var dir in dirs)
            if (Version.TryParse(Path.GetFileName(dir), out var version))
                yield return (dir, version);
    }

    private static string? FindFile(string dir, string name)
    {
        try
        {
            return Directory.EnumerateFiles(dir, name, SearchOption.AllDirectories).FirstOrDefault();
        }
        catch { return null; }
    }

    /// <summary>稳定目录名：根路径 + 版本，避免同一版本被重复拷贝。</summary>
    public static string StageKey(Components components)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        var hash = Convert.ToHexString(sha.ComputeHash(
            System.Text.Encoding.UTF8.GetBytes(components.Root + "|" + components.Version.Name)), 0, 8).ToLowerInvariant();
        return $"{components.Version.Name}-{hash}";
    }

    /// <summary>
    /// 把 bdms.node / device.node / metasecml.dll 三件公共组件复制到私有目录（同目录）。
    /// 只复制这三件，绝不动官方目录、不复制账号缓存；文件缺失或大小不符时返回 null。
    /// </summary>
    public static Components? Stage(Components components, string destRoot)
    {
        if (string.Equals(Path.GetFullPath(components.Root), Path.GetFullPath(destRoot), StringComparison.OrdinalIgnoreCase))
            return components;
        try
        {
            Directory.CreateDirectory(destRoot);
        }
        catch { return null; }

        var device = CopyComponent(components.DeviceNode, destRoot);
        var bdms = CopyComponent(components.BdmsNode, destRoot);
        var meta = CopyComponent(components.MetaSec, destRoot);
        if (device == null || bdms == null || meta == null) return null;
        return new Components(destRoot, device, bdms, meta, components.Version);
    }

    private static string? CopyComponent(string? source, string destRoot)
    {
        if (string.IsNullOrEmpty(source) || !File.Exists(source)) return null;
        var target = Path.Combine(destRoot, Path.GetFileName(source));
        try
        {
            if (File.Exists(target) && new FileInfo(target).Length == new FileInfo(source).Length) return target;
            var temp = target + ".tmp";
            File.Copy(source, temp, true);
            if (new FileInfo(temp).Length != new FileInfo(source).Length) { File.Delete(temp); return null; }
            File.Move(temp, target, true);
            return target;
        }
        catch { return null; }
    }

    /// <summary>显式覆盖 → 应用随附 Node → PATH → Program Files；不依赖开发环境的 PATH。</summary>
    public static string? FindNode()
    {
        foreach (var name in new[] { "KLANG_SODA_NODE_EXE", "KLANG_SODA_NODE" })
        {
            var explicitPath = Environment.GetEnvironmentVariable(name);
            if (!string.IsNullOrWhiteSpace(explicitPath) && File.Exists(explicitPath)) return explicitPath;
        }

        var bundled = Path.Combine(AppContext.BaseDirectory, "Runtime", "Soda", "Node", "node.exe");
        if (File.Exists(bundled)) return bundled;

        var onPath = Environment.GetEnvironmentVariable("PATH")?.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => Path.Combine(p.Trim().Trim('"'), "node.exe"))
            .FirstOrDefault(File.Exists);
        if (onPath != null) return onPath;
        var fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs", "node.exe");
        return File.Exists(fallback) ? fallback : null;
    }
}

/// <summary>
/// 隐藏的 Node 子进程：官方原生模块只在 Node 宿主里加载。
/// stdin/stdout 各一行有界 JSON；stderr 全程排空；任何路径退出前都 Kill 整棵进程树。
/// </summary>
internal sealed class SodaNodeBridge
{
    private const int MaxJsonBytes = 128 * 1024;
    private readonly string _nodePath;
    private readonly string _scriptPath;
    private readonly string? _workingDirectory;

    public SodaNodeBridge(string nodePath, string scriptPath, string? workingDirectory = null)
    {
        _nodePath = nodePath;
        _scriptPath = scriptPath;
        _workingDirectory = workingDirectory;
    }

    public async Task<JsonElement> InvokeAsync(string command, object payload, int timeoutMs, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(_nodePath)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        if (!string.IsNullOrWhiteSpace(_workingDirectory) && Directory.Exists(_workingDirectory))
        {
            psi.WorkingDirectory = _workingDirectory;
            // 只把组件目录放在 PATH 最前，供 DLL 依赖解析；不引入其它私有路径。
            var currentPath = Environment.GetEnvironmentVariable("PATH") ?? "";
            psi.Environment["PATH"] = _workingDirectory + ";" + currentPath;
        }
        psi.ArgumentList.Add(_scriptPath);

        using var process = new Process { StartInfo = psi };
        try
        {
            process.Start();
        }
        catch (Exception ex)
        {
            throw new SodaException(SodaErrorKind.Unavailable, "无法启动 Node 辅助进程", 0, null, ex);
        }

        try
        {
            // stderr 必须排空，否则子进程写满管道会死锁。
            _ = process.StandardError.ReadToEndAsync();

            var payloadJson = JsonSerializer.Serialize(new { command, payload });
            if (payloadJson.Length > MaxJsonBytes) throw new SodaException(SodaErrorKind.Protocol, "请求过大");
            await process.StandardInput.WriteLineAsync(payloadJson).ConfigureAwait(false);
            await process.StandardInput.FlushAsync(ct).ConfigureAwait(false);
            process.StandardInput.Close();

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(timeoutMs);
            var line = await ReadBoundedLineAsync(process.StandardOutput, MaxJsonBytes, timeout.Token).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(line)) throw new SodaException(SodaErrorKind.Unavailable, "Node 辅助进程无输出");

            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (!root.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True)
            {
                var error = root.TryGetProperty("error", out var e) ? e.GetString() : "unknown";
                throw new SodaException(SodaErrorKind.Unavailable, $"原生组件：{error}");
            }
            return root.TryGetProperty("data", out var data) ? data.Clone() : default;
        }
        finally
        {
            try
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
            }
            catch { }
        }
    }

    /// <summary>边读边限长：超过上限立即失败，不等到整行读完。</summary>
    private static async Task<string> ReadBoundedLineAsync(StreamReader reader, int maxChars, CancellationToken ct)
    {
        var builder = new StringBuilder();
        var buffer = new char[1024];
        while (true)
        {
            var read = await reader.ReadAsync(buffer.AsMemory(0, buffer.Length), ct).ConfigureAwait(false);
            if (read == 0) break;
            for (var i = 0; i < read; i++)
            {
                var ch = buffer[i];
                if (ch == '\n') return builder.ToString().TrimEnd('\r');
                if (builder.Length >= maxChars) throw new SodaException(SodaErrorKind.Protocol, "Node 响应过大");
                builder.Append(ch);
            }
        }
        return builder.ToString();
    }
}
