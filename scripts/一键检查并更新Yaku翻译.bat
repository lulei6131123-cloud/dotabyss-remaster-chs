@echo off
setlocal
"%SystemRoot%\System32\chcp.com" 65001 >nul
set "SELF=%~f0"
set "YAKU_ARGS=%*"
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -Command "$lines=[System.IO.File]::ReadAllLines($env:SELF,[System.Text.Encoding]::UTF8); $idx=[Array]::IndexOf($lines,'#__PS_START__'); $code=($lines[($idx+1)..($lines.Length-1)] -join \"`n\"); & ([scriptblock]::Create($code))"
set "EC=%ERRORLEVEL%"
echo.
if /i not "%~1"=="-NoPause" if /i not "%~2"=="-NoPause" pause
exit /b %EC%
#__PS_START__
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$argLine = if ($env:YAKU_ARGS) { $env:YAKU_ARGS } else { '' }
$checkOnly = $argLine -match '(^|\s)-CheckOnly(\s|$)'
$autoConfirm = $argLine -match '(^|\s)-AutoConfirm(\s|$)'
$customRoot = $null
if ($argLine -match '-GameRoot\s+"([^"]+)"') {
    $customRoot = $Matches[1]
} elseif ($argLine -match '-GameRoot\s+(\S+)') {
    $customRoot = $Matches[1]
}

$gameRoot = if ($customRoot) { [System.IO.Path]::GetFullPath($customRoot) } else { [System.IO.Path]::GetDirectoryName($env:SELF) }
$abyssModDir = Join-Path $gameRoot 'BepInEx\plugins\AbyssMod'
$cacheRoot = Join-Path $abyssModDir 'cache'
$transDir = Join-Path $cacheRoot 'translations'
$yakuSnapPath = Join-Path $cacheRoot 'yaku_manifest_zh_Hans.json'

Write-Host '============================================================' -ForegroundColor Cyan
Write-Host '  DotAbyss 1.6.9 - 一键检查并更新 Yaku 本地离线简中翻译' -ForegroundColor Cyan
Write-Host '============================================================' -ForegroundColor Cyan
Write-Host "当前目录: $gameRoot"

if (-not (Test-Path -LiteralPath (Join-Path $abyssModDir 'AbyssMod.dll'))) {
    Write-Host '[错误] 未检测到 BepInEx\plugins\AbyssMod\AbyssMod.dll！' -ForegroundColor Red
    Write-Host '请确认已将压缩包内的所有文件完整解压到游戏根目录（dotabyss_x_cl）后再运行本工具。' -ForegroundColor Yellow
    exit 1
}

$csharp = @'
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

public static class YakuSyncEngine
{
    private const string ManifestUrl = "https://yaku.ntr.best/api/projects/dotabyss/manifest/zh-Hans";
    private const string CdnBase = "https://translation.ntr.best/dotabyss/zh-Hans";
    private const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/134.0.0.0 Safari/537.36";
    private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

    private static JavaScriptSerializer NewSerializer()
    {
        return new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 128 };
    }

    public static Dictionary<string, object> ParseJsonObject(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) throw new InvalidDataException("JSON 内容为空");
        if (json[0] == '\uFEFF') json = json.Substring(1);
        var obj = NewSerializer().DeserializeObject(json) as Dictionary<string, object>;
        if (obj == null) throw new InvalidDataException("JSON 根节点不是对象");
        return obj;
    }

    public static Dictionary<string, string> ParseFlatStringMap(string json)
    {
        var raw = ParseJsonObject(json);
        return EnsureFlat(raw);
    }

    public static Dictionary<string, string> FlattenTree(IDictionary<string, object> node, bool firstWins)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        Walk(node, result, firstWins);
        return result;
    }

    private static void Walk(IDictionary<string, object> node, Dictionary<string, string> output, bool firstWins)
    {
        if (node == null) return;
        foreach (var kv in node)
        {
            string s = kv.Value as string;
            if (s != null)
            {
                if (output.ContainsKey(kv.Key) && firstWins) continue;
                output[kv.Key] = s;
            }
            else
            {
                var sub = kv.Value as IDictionary<string, object>;
                if (sub != null) Walk(sub, output, firstWins);
            }
        }
    }

    public static Dictionary<string, string> EnsureFlat(IDictionary<string, object> raw)
    {
        var direct = new Dictionary<string, string>(raw.Count, StringComparer.Ordinal);
        bool allString = true;
        foreach (var kv in raw)
        {
            string s = kv.Value as string;
            if (s == null) { allString = false; break; }
            direct[kv.Key] = s;
        }
        return allString ? direct : FlattenTree(raw, false);
    }

    public static string ComputeContentHash(Dictionary<string, string> dict)
    {
        var keys = dict.Keys.ToArray();
        Array.Sort(keys, StringComparer.Ordinal);
        var sb = new StringBuilder(keys.Length * 32);
        for (int i = 0; i < keys.Length; i++)
        {
            string k = keys[i];
            sb.Append(k).Append('\0').Append(dict[k]).Append('\0');
        }
        byte[] bytes = Utf8NoBom.GetBytes(sb.ToString());
        using (var md5 = MD5.Create())
        {
            byte[] hash = md5.ComputeHash(bytes);
            var hex = new StringBuilder(32);
            for (int i = 0; i < hash.Length; i++) hex.Append(hash[i].ToString("x2"));
            return hex.ToString();
        }
    }

    public static void WriteFlatJson(string path, Dictionary<string, string> dict)
    {
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var sb = new StringBuilder(dict.Count * 48 + 2);
        sb.Append('{');
        bool first = true;
        foreach (var kv in dict)
        {
            if (!first) sb.Append(',');
            first = false;
            AppendJsonString(sb, kv.Key);
            sb.Append(':');
            AppendJsonString(sb, kv.Value ?? "");
        }
        sb.Append('}');
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, sb.ToString(), Utf8NoBom);
        if (File.Exists(path)) File.Delete(path);
        File.Move(tmp, path);
    }

    private static void AppendJsonString(StringBuilder sb, string s)
    {
        sb.Append('"');
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgent);
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
        return client;
    }

    private static string FetchStringWithRetry(HttpClient client, string url, int retries)
    {
        Exception last = null;
        for (int a = 0; a <= retries; a++)
        {
            try
            {
                return client.GetStringAsync(url).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                last = ex.InnerException ?? ex;
                if (a < retries) Thread.Sleep(600);
            }
        }
        throw last;
    }

    public static Dictionary<string, string> FetchYakuManifest()
    {
        using (var client = CreateClient())
        {
            string text = FetchStringWithRetry(client, ManifestUrl, 2);
            return ParseFlatStringMap(text);
        }
    }

    public static List<string> FindOutdatedKeys(Dictionary<string, string> remoteManifest, string transDir, string yakuSnapPath)
    {
        Dictionary<string, string> localSnap = new Dictionary<string, string>(StringComparer.Ordinal);
        if (File.Exists(yakuSnapPath))
        {
            try { localSnap = ParseFlatStringMap(File.ReadAllText(yakuSnapPath, Encoding.UTF8)); }
            catch { localSnap = new Dictionary<string, string>(StringComparer.Ordinal); }
        }

        var outdated = new List<string>();
        foreach (var kv in remoteManifest.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            string key = kv.Key;
            string expectedHash = kv.Value;
            if (key == "static")
            {
                string sampleTable = Path.Combine(transDir, "m_weapons", "zh_Hans.json");
                string snapHash;
                if (!File.Exists(sampleTable) || !localSnap.TryGetValue("static", out snapHash) || !string.Equals(snapHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                {
                    outdated.Add(key);
                }
            }
            else if (key == "ui_texts")
            {
                string uiPath = Path.Combine(transDir, "ui_texts", "zh_Hans.json");
                string snapHash;
                if (!File.Exists(uiPath) || !localSnap.TryGetValue("ui_texts", out snapHash) || !string.Equals(snapHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                {
                    outdated.Add(key);
                }
            }
            else
            {
                string localFile = Path.Combine(transDir, key.Replace('/', Path.DirectorySeparatorChar), "zh_Hans.json");
                if (!File.Exists(localFile))
                {
                    outdated.Add(key);
                    continue;
                }
                try
                {
                    var localDict = ParseFlatStringMap(File.ReadAllText(localFile, Encoding.UTF8));
                    string actualHash = ComputeContentHash(localDict);
                    if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                    {
                        outdated.Add(key);
                    }
                }
                catch
                {
                    outdated.Add(key);
                }
            }
        }
        return outdated;
    }

    public static int DownloadAndApply(Dictionary<string, string> remoteManifest, List<string> keysToFetch, string transDir, string yakuSnapPath)
    {
        var downloaded = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        var errors = new ConcurrentBag<string>();
        using (var client = CreateClient())
        {
            int done = 0;
            int total = keysToFetch.Count;
            Parallel.ForEach(keysToFetch, new ParallelOptions { MaxDegreeOfParallelism = 6 }, key =>
            {
                try
                {
                    string url = CdnBase + "/" + key + ".json";
                    string raw = FetchStringWithRetry(client, url, 2);
                    downloaded[key] = raw;
                    int cur = Interlocked.Increment(ref done);
                    if (cur % 25 == 0 || cur == total)
                    {
                        Console.WriteLine(string.Format("  下载进度: {0} / {1}", cur, total));
                    }
                }
                catch (Exception ex)
                {
                    errors.Add(key + ": " + ex.Message);
                }
            });
        }

        if (!errors.IsEmpty)
        {
            throw new InvalidOperationException("部分翻译文件下载失败 (" + errors.Count + " 项): " + string.Join("; ", errors.Take(5)));
        }

        int writtenFiles = 0;
        foreach (string key in keysToFetch)
        {
            string rawJson = downloaded[key];
            if (key == "ui_texts")
            {
                var rawObj = ParseJsonObject(rawJson);
                var flat = FlattenTree(rawObj, true);
                string existingUi = Path.Combine(transDir, "ui_texts", "zh_Hans.json");
                if (File.Exists(existingUi))
                {
                    try
                    {
                        var oldUi = ParseFlatStringMap(File.ReadAllText(existingUi, Encoding.UTF8));
                        foreach (var kv in oldUi)
                        {
                            if (!flat.ContainsKey(kv.Key)) flat[kv.Key] = kv.Value;
                        }
                    }
                    catch { }
                }
                WriteFlatJson(existingUi, flat);
                writtenFiles++;
            }
            else if (key == "static")
            {
                var rawObj = ParseJsonObject(rawJson);
                foreach (var tableEntry in rawObj)
                {
                    Dictionary<string, string> flatTable = null;
                    var subObj = tableEntry.Value as IDictionary<string, object>;
                    if (subObj != null)
                    {
                        flatTable = FlattenTree(subObj, false);
                    }
                    else if (tableEntry.Value is string)
                    {
                        flatTable = new Dictionary<string, string>(StringComparer.Ordinal) { { tableEntry.Key, (string)tableEntry.Value } };
                    }
                    if (flatTable != null && flatTable.Count > 0)
                    {
                        string dest = Path.Combine(transDir, tableEntry.Key, "zh_Hans.json");
                        WriteFlatJson(dest, flatTable);
                        writtenFiles++;
                    }
                }
            }
            else
            {
                var flat = ParseFlatStringMap(rawJson);
                string actualHash = ComputeContentHash(flat);
                string expectedHash = remoteManifest[key];
                if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("校验和不一致: " + key);
                }
                string dest = Path.Combine(transDir, key.Replace('/', Path.DirectorySeparatorChar), "zh_Hans.json");
                WriteFlatJson(dest, flat);
                writtenFiles++;
            }
        }

        RebuildLocalManifest(transDir);
        WriteFlatJson(yakuSnapPath, remoteManifest);
        return writtenFiles;
    }

    public static void RebuildLocalManifest(string transDir)
    {
        var manifest = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (Directory.Exists(transDir))
        {
            foreach (string file in Directory.GetFiles(transDir, "zh_Hans.json", SearchOption.AllDirectories))
            {
                string relDir = Path.GetDirectoryName(file).Substring(transDir.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace('\\', '/');
                if (string.IsNullOrEmpty(relDir) || relDir == "manifest" || relDir.StartsWith("add-on/", StringComparison.OrdinalIgnoreCase) || string.Equals(relDir, "add-on", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                var dict = ParseFlatStringMap(File.ReadAllText(file, Encoding.UTF8));
                manifest[relDir] = ComputeContentHash(dict);
            }
        }
        var outDict = new Dictionary<string, string>(manifest.Count, StringComparer.Ordinal);
        foreach (var kv in manifest) outDict[kv.Key] = kv.Value;
        WriteFlatJson(Path.Combine(transDir, "manifest", "zh_Hans.json"), outDict);
    }
}
'@

Add-Type -TypeDefinition $csharp -ReferencedAssemblies 'System.Net.Http', 'System.Web.Extensions'

Write-Host '[1/3] 正在连接 Yaku 在线翻译源获取最新清单...' -ForegroundColor Gray
try {
    $remoteManifest = [YakuSyncEngine]::FetchYakuManifest()
} catch {
    Write-Host ("[错误] 无法连接到 Yaku 翻译源 (yaku.ntr.best): " + $_.Exception.Message) -ForegroundColor Red
    Write-Host '提示：当前无法联网更新，但游戏仍可直接使用本地已有的离线汉化缓存正常运行。' -ForegroundColor Yellow
    exit 2
}

Write-Host '[2/3] 正在校验本地离线汉化缓存与 Yaku 清单是否对齐...' -ForegroundColor Gray
$outdated = [YakuSyncEngine]::FindOutdatedKeys($remoteManifest, $transDir, $yakuSnapPath)
$totalCount = $remoteManifest.Count
$outdatedCount = $outdated.Count
$alignedCount = $totalCount - $outdatedCount

Write-Host ''
Write-Host ("  Yaku 在线清单总数 : {0} 项" -f $totalCount)
Write-Host ("  本地已对齐词库数   : {0} 项" -f $alignedCount) -ForegroundColor Green
if ($outdatedCount -eq 0) {
    Write-Host '  待更新 / 缺失项    : 0 项' -ForegroundColor Green
    Write-Host ''
    Write-Host '[完成] 当前本地离线汉化已与 Yaku 最新源 100% 对齐，无需下载！' -ForegroundColor Green
    exit 0
}

Write-Host ("  待更新 / 缺失项    : {0} 项" -f $outdatedCount) -ForegroundColor Yellow
$preview = ($outdated | Select-Object -First 10) -join ', '
if ($outdatedCount -gt 10) { $preview += ' ...' }
Write-Host ("  变更预览           : {0}" -f $preview) -ForegroundColor DarkGray
Write-Host ''

if ($checkOnly) {
    Write-Host '[仅检查模式] 已完成差异检测，未写入任何文件。' -ForegroundColor Cyan
    exit 0
}

if (-not $autoConfirm) {
    $ans = Read-Host "是否立即下载并更新这 $outdatedCount 项最新翻译到本地？(直接按回车或输入 Y 确认 / 输入 N 取消)"
    if ($ans -and $ans.Trim().ToUpperInvariant() -ne 'Y') {
        Write-Host '已取消更新。' -ForegroundColor Yellow
        exit 0
    }
}

$running = Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -match 'dotabyss_x_cl|ドットアビスX|UnityCrashHandler64' }
if ($running) {
    Write-Host '[安全拦截] 检测到游戏正在运行中！请先关闭游戏后再执行翻译更新。' -ForegroundColor Red
    exit 3
}
$gaPath = Join-Path $gameRoot 'GameAssembly.dll'
if (Test-Path -LiteralPath $gaPath) {
    try {
        $fs = [System.IO.File]::Open($gaPath, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::None)
        $fs.Close()
    } catch {
        Write-Host '[安全拦截] GameAssembly.dll 正在被游戏占用！请先完全退出游戏后再试。' -ForegroundColor Red
        exit 3
    }
}

Write-Host '[3/3] 正在从 Yaku 下载并展平写入本地离线缓存（保留 add-on 补充词条）...' -ForegroundColor Cyan
$written = [YakuSyncEngine]::DownloadAndApply($remoteManifest, $outdated, $transDir, $yakuSnapPath)
Write-Host ''
Write-Host ("[成功] 已更新并写入 {0} 个本地汉化缓存文件！现在直接启动游戏即可离线生效。" -f $written) -ForegroundColor Green
exit 0
