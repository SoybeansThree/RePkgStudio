param(
    [string]$Configuration = "Release",
    [switch]$SkipTests,
    [switch]$SkipInstaller
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
Push-Location $root
try {
    if (-not $SkipTests) {
        Write-Host "==> 运行测试" -ForegroundColor Cyan
        # 先单独编译，再直接运行测试程序集。
        # 直接捕获 `dotnet run` 的标准输出时，部分终端会在测试结束前截断尾部汇总行。
        dotnet build "tests\RePkgStudio.TestRunner\RePkgStudio.TestRunner.csproj" -c $Configuration --nologo
        if ($LASTEXITCODE -ne 0) {
            throw "测试项目编译失败，已中止发布。"
        }
        $runnerDll = "tests\RePkgStudio.TestRunner\bin\$Configuration\net8.0-windows\RePkgStudio.TestRunner.dll"
        $testOutput = & dotnet $runnerDll 2>&1
        $testExitCode = $LASTEXITCODE
        $testOutput | ForEach-Object { Write-Host $_ }
        $testSummary = ($testOutput | Out-String)
        if ($testExitCode -ne 0 -or $testSummary -notmatch "失败 0，跳过") {
            throw "测试失败，已中止发布。"
        }
    }

    # 仅发布框架依赖版本：程序本身只有几 MB，.NET 8+ Desktop Runtime 由系统提供，
    # 安装向导会检测本机运行时，缺失时提供从 Microsoft 官方站点快捷安装的选项。
    # 本项目不提供内置运行时的自包含或便携版本。
    $frameworkDir = "artifacts\publish\framework\win-x64"
    Write-Host "==> 发布框架依赖版程序（win-x64，复用本机 .NET 8+ Desktop Runtime）" -ForegroundColor Cyan
    if (Test-Path -LiteralPath $frameworkDir) {
        Remove-Item -LiteralPath $frameworkDir -Recurse -Force
    }
    dotnet publish "src\RePkgStudio.App\RePkgStudio.App.csproj" `
        -c $Configuration `
        -r win-x64 `
        --self-contained false `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        -o $frameworkDir
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish（框架依赖版）失败。"
    }

    if ($SkipInstaller) {
        Write-Host "==> 已跳过安装包。发布目录位置：$frameworkDir\RePkgStudio.exe" -ForegroundColor Green
        return
    }

    $isccCandidates = @(
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"),
        (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"),
        (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe")
    ) | Where-Object { $_ -and (Test-Path -LiteralPath $_) }
    $iscc = $isccCandidates | Select-Object -First 1
    if (-not $iscc) {
        throw "未找到 Inno Setup 6（ISCC.exe）。请安装后重试，或加 -SkipInstaller 只发布程序。"
    }

    Write-Host "==> 编译安装包（框架依赖版）" -ForegroundColor Cyan
    New-Item -ItemType Directory -Force -Path "artifacts\installer" | Out-Null
    & $iscc "installer\RePkgStudio.iss"
    if ($LASTEXITCODE -ne 0) {
        throw "Inno Setup 编译失败。"
    }

    $issText = Get-Content -LiteralPath "installer\RePkgStudio.iss" -Raw
    if ($issText -notmatch '#define\s+MyAppVersion\s+"([^"]+)"') {
        throw "无法从 installer\RePkgStudio.iss 读取 MyAppVersion。"
    }
    $appVersion = $Matches[1]
    Write-Host "==> 完成：artifacts\installer\RePKG-Studio-Setup-$appVersion.exe" -ForegroundColor Green
    Write-Host "    安装包不捆绑运行时；检测到本机 .NET 8+ Desktop Runtime 时直接复用，缺失时可在向导中快捷安装。" -ForegroundColor DarkGray
}
finally {
    Pop-Location
}
