@echo off
setlocal
"%SystemRoot%\System32\chcp.com" 65001 >nul
set "SELF=%~f0"
set "CHECK_ARGS=%*"
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -Command "$lines=[System.IO.File]::ReadAllLines($env:SELF,[System.Text.Encoding]::UTF8); $idx=[Array]::IndexOf($lines,'#__PS_START__'); $code=($lines[($idx+1)..($lines.Length-1)] -join \"`n\"); & ([scriptblock]::Create($code))"
set "EC=%ERRORLEVEL%"
echo.
if /i not "%~1"=="-NoPause" if /i not "%~2"=="-NoPause" pause
exit /b %EC%
#__PS_START__
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$argLine = if ($env:CHECK_ARGS) { $env:CHECK_ARGS } else { '' }
$customRoot = $null
if ($argLine -match '-GameRoot\s+"([^"]+)"') {
    $customRoot = $Matches[1]
} elseif ($argLine -match '-GameRoot\s+(\S+)') {
    $customRoot = $Matches[1]
}
$gameRoot = if ($customRoot) { [System.IO.Path]::GetFullPath($customRoot) } else { [System.IO.Path]::GetDirectoryName($env:SELF) }

Add-Type -AssemblyName System.Web.Extensions

$state = @{
    Pass = 0
    Warn = 0
    Fail = 0
    FixHints = New-Object System.Collections.Generic.List[string]
}

function Report-Pass([string]$title, [string]$detail) {
    $state.Pass++
    Write-Host ("  [通过] {0}" -f $title) -ForegroundColor Green
    if ($detail) { Write-Host ("         {0}" -f $detail) -ForegroundColor DarkGray }
}
function Report-Warn([string]$title, [string]$detail, [string]$hint) {
    $state.Warn++
    Write-Host ("  [警告] {0}" -f $title) -ForegroundColor Yellow
    if ($detail) { Write-Host ("         {0}" -f $detail) -ForegroundColor Yellow }
    if ($hint) { [void]$state.FixHints.Add($hint) }
}
function Report-Fail([string]$title, [string]$detail, [string]$hint) {
    $state.Fail++
    Write-Host ("  [失败] {0}" -f $title) -ForegroundColor Red
    if ($detail) { Write-Host ("         {0}" -f $detail) -ForegroundColor Red }
    if ($hint) { [void]$state.FixHints.Add($hint) }
}
function Test-DictKey($dict, [string]$key) {
    if ($null -eq $dict -or -not ($dict -is [System.Collections.IDictionary])) { return $false }
    foreach ($k in $dict.Keys) {
        if ([string]$k -eq $key) { return $true }
    }
    return $false
}

Write-Host '============================================================' -ForegroundColor Cyan
Write-Host '  DotAbyss 1.6.9 - MOD 部署环境一键自检工具（只读安全检查）' -ForegroundColor Cyan
Write-Host '============================================================' -ForegroundColor Cyan
Write-Host ("检测目录: {0}" -f $gameRoot)
Write-Host ''

# 1. 游戏根目录与套娃文件夹检查
$exePath = Join-Path $gameRoot 'ドットアビスX.exe'
$gaPath = Join-Path $gameRoot 'GameAssembly.dll'
$upPath = Join-Path $gameRoot 'UnityPlayer.dll'
$metaPath = Join-Path $gameRoot 'ドットアビスX_Data\il2cpp_data\Metadata\global-metadata.dat'
$parentExe = $false
try {
    $parentDir = Split-Path -Parent $gameRoot
    if ($parentDir -and (Test-Path -LiteralPath (Join-Path $parentDir 'ドットアビスX.exe'))) { $parentExe = $true }
} catch {}

if ((Test-Path -LiteralPath $exePath) -and (Test-Path -LiteralPath $gaPath) -and (Test-Path -LiteralPath $upPath) -and (Test-Path -LiteralPath $metaPath)) {
    $gaTime = (Get-Item -LiteralPath $gaPath).LastWriteTime.ToString('yyyy-MM-dd HH:mm')
    Report-Pass '1. 游戏根目录定位检查' ("已定位 DMM PC-X 版本体（GameAssembly.dll 更新时间: {0}）" -f $gaTime)
} elseif ($parentExe) {
    Report-Fail '1. 游戏根目录定位检查' '检测到多套了一层子文件夹！游戏本体 ドットアビスX.exe 在上一级目录中。' '请把当前文件夹内的所有文件剪切并覆盖到上一级包含 ドットアビスX.exe 的根目录中。'
} else {
    $missingBase = @()
    foreach ($pair in @(@('ドットアビスX.exe',$exePath), @('GameAssembly.dll',$gaPath), @('UnityPlayer.dll',$upPath), @('global-metadata.dat',$metaPath))) {
        if (-not (Test-Path -LiteralPath $pair[1])) { $missingBase += $pair[0] }
    }
    Report-Fail '1. 游戏根目录定位检查' ('当前目录不是游戏根目录，缺少游戏本体文件: ' + ($missingBase -join ', ')) '请将整个 MOD 压缩包解压到包含 ドットアビスX.exe 的 dotabyss_x_cl 游戏根目录后再运行自检。'
}

# 2. BepInEx 6 注入引导与 .NET 6 运行时完整性检查
$coreFiles = @(
    'winhttp.dll',
    'doorstop_config.ini',
    '.doorstop_version',
    'dotnet\coreclr.dll',
    'dotnet\hostpolicy.dll',
    'BepInEx\core\BepInEx.Core.dll',
    'BepInEx\core\BepInEx.Unity.IL2CPP.dll',
    'BepInEx\core\0Harmony.dll',
    'BepInEx\core\Il2CppInterop.Runtime.dll'
)
$missingCore = @()
foreach ($rel in $coreFiles) {
    if (-not (Test-Path -LiteralPath (Join-Path $gameRoot $rel))) { $missingCore += $rel }
}
$unityLibsDir = Join-Path $gameRoot 'BepInEx\unity-libs'
$unityLibCount = if (Test-Path -LiteralPath $unityLibsDir) { @(Get-ChildItem -LiteralPath $unityLibsDir -Recurse -File -ErrorAction SilentlyContinue).Count } else { 0 }

if ($missingCore.Count -eq 0 -and $unityLibCount -gt 0) {
    $coreVer = '未知'
    try {
        $coreVer = [System.Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $gameRoot 'BepInEx\core\BepInEx.Core.dll')).ProductVersion
    } catch {}
    Report-Pass '2. BepInEx 6 注入框架与 .NET 运行时检查' ("引导组件齐全（BepInEx Core: {0}，unity-libs 文件: {1} 个）" -f $coreVer, $unityLibCount)
} else {
    $detail = if ($missingCore.Count -gt 0) { '缺少关键运行库文件（可能被杀毒软件拦截误删）: ' + ($missingCore -join ', ') } else { 'BepInEx\unity-libs 目录为空或缺失' }
    Report-Fail '2. BepInEx 6 注入框架与 .NET 运行时检查' $detail '请关闭杀毒软件/将游戏目录加入 Windows Defender 排除项后，重新完整解压 MOD 压缩包。'
}

# 3. 双插件本体与旧版冲突残留检查
$abyssModDll = Join-Path $gameRoot 'BepInEx\plugins\AbyssMod\AbyssMod.dll'
$abyssSniffDll = Join-Path $gameRoot 'BepInEx\plugins\AbyssSniff\AbyssSniff.dll'
$utilityDll = Join-Path $gameRoot 'BepInEx\plugins\AbyssMod\Utility.dll'
$fontFile = Join-Path $gameRoot 'BepInEx\plugins\AbyssMod\fonts\ttcuyuanj'
$pluginsDir = Join-Path $gameRoot 'BepInEx\plugins'
$missingPlugins = @()
if (-not (Test-Path -LiteralPath $abyssModDll)) { $missingPlugins += 'BepInEx\plugins\AbyssMod\AbyssMod.dll' }
if (-not (Test-Path -LiteralPath $abyssSniffDll)) { $missingPlugins += 'BepInEx\plugins\AbyssSniff\AbyssSniff.dll' }
if (-not (Test-Path -LiteralPath $utilityDll)) { $missingPlugins += 'BepInEx\plugins\AbyssMod\Utility.dll' }
if (-not (Test-Path -LiteralPath $fontFile)) { $missingPlugins += 'BepInEx\plugins\AbyssMod\fonts\ttcuyuanj' }

$conflictFiles = @()
if (Test-Path -LiteralPath $pluginsDir) {
    $allPluginDlls = @(Get-ChildItem -LiteralPath $pluginsDir -Recurse -Filter '*.dll' -File -ErrorAction SilentlyContinue)
    foreach ($d in $allPluginDlls) {
        if ($d.FullName -ne $abyssModDll -and $d.FullName -ne $abyssSniffDll -and $d.Name -ne 'Utility.dll') {
            $conflictFiles += $d.FullName.Substring($gameRoot.Length).TrimStart('\','/')
        }
    }
    $legacyReleaseDir = Join-Path $gameRoot 'BepInEx\plugins\AbyssSniff\Release'
    if (Test-Path -LiteralPath $legacyReleaseDir) {
        $conflictFiles += 'BepInEx\plugins\AbyssSniff\Release\'
    }
}

if ($missingPlugins.Count -gt 0) {
    Report-Fail '3. 插件本体与冲突残留检查' ('缺少核心插件文件: ' + ($missingPlugins -join ', ')) '请检查杀毒软件隔离区，并重新完整解压 MOD 压缩包以补齐缺失的插件文件（含 Utility.dll 与 fonts\ttcuyuanj）。'
} elseif ($conflictFiles.Count -gt 0) {
    Report-Fail '3. 插件本体与冲突残留检查' ('检测到会导致崩溃冲突的多余/旧版 DLL 或目录: ' + ($conflictFiles -join ', ')) '请先删除 BepInEx\plugins 中上述多余的旧版残留文件（尤其是桥接 DLL 绝不可放入 plugins 目录）。'
} else {
    $sniffVer = '未知'
    try { $sniffVer = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($abyssSniffDll).ProductVersion } catch {}
    Report-Pass '3. 插件本体与冲突残留检查' ("AbyssMod (汉化) + AbyssSniff v{0} 齐全，且无旧版冲突 DLL" -f $sniffVer)
}

# 4. 系统 VC++ x64 运行库、Windows 下载安全锁与目录写权限检查
$sys32 = [Environment]::GetFolderPath('System')
$vcOk = (Test-Path -LiteralPath (Join-Path $sys32 'vcruntime140.dll')) -and (Test-Path -LiteralPath (Join-Path $sys32 'msvcp140.dll'))
$writeOk = $false
try {
    if (-not ('AbyssSniffDirAccess' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class AbyssSniffDirAccess
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    public static bool CanWriteDirectory(string path)
    {
        IntPtr handle = CreateFileW(path, 0x40000000u, 7u, IntPtr.Zero, 3u, 0x02000000u, IntPtr.Zero);
        if (handle == IntPtr.Zero || handle == new IntPtr(-1))
        {
            return false;
        }
        CloseHandle(handle);
        return true;
    }
}
'@
    }
    $writeOk = [AbyssSniffDirAccess]::CanWriteDirectory($gameRoot)
} catch { $writeOk = $false }

$blockedDlls = 0
foreach ($checkDll in @((Join-Path $gameRoot 'winhttp.dll'), $abyssModDll, $abyssSniffDll)) {
    if (Test-Path -LiteralPath $checkDll) {
        try {
            $zi = Get-Item -LiteralPath $checkDll -Stream 'Zone.Identifier' -ErrorAction SilentlyContinue
            if ($zi) { $blockedDlls++ }
        } catch {}
    }
}

if (-not $vcOk) {
    Report-Fail '4. 系统运行库与目录读写权限检查' '系统缺少 Microsoft Visual C++ 2015-2022 (x64) 运行库 (vcruntime140.dll)' '请前往微软官网下载安装最新的 VC_redist.x64.exe 运行库后再启动游戏。'
} elseif (-not $writeOk) {
    Report-Fail '4. 系统运行库与目录读写权限检查' '当前游戏目录没有写入权限，BepInEx 将无法生成桥接文件或保存开关状态' '请勿将游戏放在只读受限目录，或右键以管理员权限调整游戏文件夹读写权限。'
} elseif ($blockedDlls -gt 0) {
    Report-Warn '4. 系统运行库与目录读写权限检查' ("VC++ 运行库与写权限正常，但检测到 {0} 个核心 DLL 带有 Windows 外部下载安全锁定标记 (Zone.Identifier)" -f $blockedDlls) '若启动游戏无插件面板，可右键 winhttp.dll / AbyssSniff.dll -> 属性 -> 勾选底部「解除锁定」并确定。'
} else {
    Report-Pass '4. 系统运行库与目录读写权限检查' 'VC++ x64 运行库已就绪、目录可正常读写、DLL 无安全锁定拦截'
}

# 5. IL2CPP 桥接目录 (BepInEx\interop) 与游戏进程状态检查
$interopDir = Join-Path $gameRoot 'BepInEx\interop'
$interopDllCount = if (Test-Path -LiteralPath $interopDir) { @(Get-ChildItem -LiteralPath $interopDir -Filter '*.dll' -File -ErrorAction SilentlyContinue).Count } else { 0 }
$asmHashFile = Join-Path $interopDir 'assembly-hash.txt'
$runningProcs = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -match 'dotabyss_x_cl|ドットアビスX' })

if ($interopDllCount -ge 150 -and (Test-Path -LiteralPath $asmHashFile)) {
    $note = "已存在 $interopDllCount 个桥接 DLL"
    if ((Test-Path -LiteralPath $gaPath) -and ((Get-Item -LiteralPath $gaPath).LastWriteTimeUtc -gt (Get-Item -LiteralPath $asmHashFile).LastWriteTimeUtc)) {
        $note += '（注：游戏本体近期更新过，下次启动游戏时 BepInEx 会自动耗约 1~3 分钟重新生成最新桥接）'
    }
    if ($runningProcs.Count -gt 0) { $note += ' | 当前游戏正在运行中' }
    Report-Pass '5. IL2CPP 桥接状态检查' $note
} else {
    Report-Warn '5. IL2CPP 桥接状态检查' ("当前 interop 桥接文件数为 {0}（首次安装或刚清理后属正常现象）" -f $interopDllCount) '首次启动游戏时 BepInEx 会自动生成 interop 桥接（约需 1~3 分钟，请确保网络畅通并耐心等待）。'
}

# 6. 配置文件 (reroll_config.json / AbyssMod.cfg) 语法与袋子 ID 防呆检查
$rerollCfgPath = Join-Path $gameRoot 'BepInEx\plugins\AbyssSniff\reroll_config.json'
$abyssCfgPath = Join-Path $gameRoot 'BepInEx\config\AbyssMod.cfg'
if (-not (Test-Path -LiteralPath $rerollCfgPath)) {
    Report-Warn '6. 配置文件语法与规则防呆检查' '未找到 reroll_config.json（首次启动游戏时插件会自动生成默认配置）' ''
} else {
    $rawCfg = [System.IO.File]::ReadAllText($rerollCfgPath, [System.Text.Encoding]::UTF8)
    try {
        $ser = New-Object System.Web.Script.Serialization.JavaScriptSerializer
        $ser.MaxJsonLength = [int]::MaxValue
        $cfgObj = $ser.DeserializeObject($rawCfg)
        if (-not ($cfgObj -is [System.Collections.IDictionary])) { throw 'JSON 根节点不是对象 {...}' }

        $crossBagWarns = New-Object System.Collections.Generic.List[string]
        if ((Test-DictKey $cfgObj 'nether_rules') -and ($cfgObj['nether_rules'] -is [System.Collections.IEnumerable])) {
            foreach ($r in $cfgObj['nether_rules']) {
                if ($r -is [System.Collections.IDictionary] -and (Test-DictKey $r 'pass_content_ids') -and $r['pass_content_ids']) {
                    foreach ($cid in $r['pass_content_ids']) {
                        $idNum = [int]$cid
                        if ($idNum -ge 210400 -and $idNum -le 210499) {
                            [void]$crossBagWarns.Add("普通深渊 nether_rules 中误填了禁踏领域的 Rank6 袋子 ID ($idNum)")
                        }
                    }
                }
                if ($r -is [System.Collections.IDictionary] -and (Test-DictKey $r 'pass_requirements') -and $r['pass_requirements']) {
                    foreach ($req in $r['pass_requirements']) {
                        if ($req -is [System.Collections.IDictionary] -and (Test-DictKey $req 'content_ids') -and $req['content_ids']) {
                            foreach ($cid in $req['content_ids']) {
                                $idNum = [int]$cid
                                if ($idNum -ge 210400 -and $idNum -le 210499) {
                                    [void]$crossBagWarns.Add("普通深渊 nether_rules 中误填了禁踏领域的 Rank6 袋子 ID ($idNum)")
                                }
                            }
                        }
                    }
                }
            }
        }
        if ((Test-DictKey $cfgObj 'nether2') -and ($cfgObj['nether2'] -is [System.Collections.IDictionary])) {
            $n2 = $cfgObj['nether2']
            if ((Test-DictKey $n2 'rules') -and ($n2['rules'] -is [System.Collections.IEnumerable])) {
                foreach ($r in $n2['rules']) {
                    if ($r -is [System.Collections.IDictionary] -and (Test-DictKey $r 'pass_content_ids') -and $r['pass_content_ids']) {
                        foreach ($cid in $r['pass_content_ids']) {
                            $idNum = [int]$cid
                            if ($idNum -ge 210200 -and $idNum -le 210399) {
                                [void]$crossBagWarns.Add("深渊-禁踏领域 nether2.rules 中误填了普通深渊的 Rank5 袋子 ID ($idNum)")
                            }
                        }
                    }
                    if ($r -is [System.Collections.IDictionary] -and (Test-DictKey $r 'pass_requirements') -and $r['pass_requirements']) {
                        foreach ($req in $r['pass_requirements']) {
                            if ($req -is [System.Collections.IDictionary] -and (Test-DictKey $req 'content_ids') -and $req['content_ids']) {
                                foreach ($cid in $req['content_ids']) {
                                    $idNum = [int]$cid
                                    if ($idNum -ge 210200 -and $idNum -le 210399) {
                                        [void]$crossBagWarns.Add("深渊-禁踏领域 nether2.rules 中误填了普通深渊的 Rank5 袋子 ID ($idNum)")
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        if ($crossBagWarns.Count -gt 0) {
            Report-Fail '6. 配置文件语法与规则防呆检查' ('JSON 语法合法，但发现跨深渊袋子 ID 混填: ' + (($crossBagWarns | Select-Object -Unique) -join '；')) '请对照《深渊reroll修改教程.txt》核对袋子 ID：普通深渊用 2102xx/2103xx，禁踏领域用 2104xx。'
        } elseif (-not (Test-Path -LiteralPath $abyssCfgPath)) {
            Report-Warn '6. 配置文件语法与规则防呆检查' 'reroll_config.json 语法合法，但未找到 BepInEx\config\AbyssMod.cfg（首次启动会自动生成）' ''
        } else {
            Report-Pass '6. 配置文件语法与规则防呆检查' 'reroll_config.json JSON 语法与深渊袋子 ID 分区校验通过，AbyssMod.cfg 正常'
        }
    } catch {
        $errMsg = $_.Exception.Message
        Report-Fail '6. 配置文件语法与规则防呆检查' ("reroll_config.json 存在 JSON 语法错误（常见于手改漏写/多写逗号或使用了中文标点）: {0}" -f $errMsg) '请用记事本检查 reroll_config.json 中的英文逗号与引号，或从压缩包重新提取默认 reroll_config.json。'
    }
}

# 7. 本地离线汉化词库完整性检查
$transRoot = Join-Path $gameRoot 'BepInEx\plugins\AbyssMod\cache\translations'
$mustTables = @('ui_texts\zh_Hans.json', 'names\zh_Hans.json', 'm_weapons\zh_Hans.json', 'm_nether_codes\zh_Hans.json')
$missingTrans = @()
foreach ($mt in $mustTables) {
    if (-not (Test-Path -LiteralPath (Join-Path $transRoot $mt))) { $missingTrans += $mt }
}
$novelDir = Join-Path $transRoot 'novels'
$novelCount = if (Test-Path -LiteralPath $novelDir) { @(Get-ChildItem -LiteralPath $novelDir -Directory -ErrorAction SilentlyContinue).Count } else { 0 }

if ($missingTrans.Count -eq 0 -and $novelCount -ge 1000) {
    Report-Pass '7. 本地离线汉化词库完整性检查' ("核心界面/装备/深渊代码词库齐全，离线剧情缓存共 {0} 篇" -f $novelCount)
} else {
    Report-Warn '7. 本地离线汉化词库完整性检查' ("离线汉化缓存不完整（缺少: {0}，剧情篇数: {1}）" -f ($missingTrans -join ', '), $novelCount) '可双击根目录的「一键检查并更新Yaku翻译.bat」自动联网修复并补齐离线词库。'
}

Write-Host ''
Write-Host '------------------------------------------------------------' -ForegroundColor Cyan
Write-Host ("自检汇总: 通过 {0} 项 | 警告 {1} 项 | 失败 {2} 项" -f $state.Pass, $state.Warn, $state.Fail) -ForegroundColor Cyan
if ($state.Fail -eq 0 -and $state.Warn -eq 0) {
    Write-Host '[结论] 当前环境完全符合 MOD 部署要求，可直接启动游戏！' -ForegroundColor Green
    exit 0
} elseif ($state.Fail -eq 0) {
    Write-Host '[结论] 核心环境可用，存在少量提示项（详见上方黄色说明）：' -ForegroundColor Yellow
    foreach ($h in $state.FixHints) { Write-Host ("  - " + $h) -ForegroundColor Yellow }
    exit 0
} else {
    Write-Host '[结论] 检测到阻塞性环境问题，请按以下提示处理后再启动游戏：' -ForegroundColor Red
    foreach ($h in $state.FixHints) { Write-Host ("  - " + $h) -ForegroundColor Yellow }
    exit 1
}
