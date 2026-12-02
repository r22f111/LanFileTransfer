<#
.SYNOPSIS
    一键还原、编译、（可选）测试并打包 LanFileTransfer。

.EXAMPLE
    .\build.ps1
    编译 Release，不跑测试。

.EXAMPLE
    .\build.ps1 -Test -Package
    编译 + 跑单测 + 在 artifacts\ 下产出可分发 zip。
#>
#Requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    [switch]$Test,

    [switch]$Package,

    [string]$Output = 'artifacts'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$solution = Join-Path $root 'LanFileTransfer.sln'
$testProject = Join-Path $root 'tests\LanFileTransfer.Core.Tests\LanFileTransfer.Core.Tests.csproj'
$appProject = Join-Path $root 'src\LanFileTransfer.App\LanFileTransfer.App.csproj'
$appBin = Join-Path $root "src\LanFileTransfer.App\bin\$Configuration\net48"

function Invoke-Step {
    param([string]$Title, [scriptblock]$Action)

    Write-Host ""
    Write-Host "==> $Title" -ForegroundColor Cyan
    & $Action
    if ($LASTEXITCODE -ne 0) {
        throw "$Title 失败（exit $LASTEXITCODE）"
    }
}

Push-Location $root
try {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        throw '未找到 dotnet，请先安装 .NET SDK 8：https://dotnet.microsoft.com/download'
    }

    Invoke-Step '还原依赖' { dotnet restore $solution }

    Invoke-Step '编译' { dotnet build $solution -c $Configuration --no-restore }

    if ($Test) {
        Invoke-Step '运行单元测试' {
            dotnet test $testProject -c $Configuration --no-build --logger 'console;verbosity=minimal'
        }
    }

    if ($Package) {
        Write-Host ""
        Write-Host '==> 打包' -ForegroundColor Cyan

        if (-not (Test-Path $appBin)) {
            throw "找不到编译产物：$appBin"
        }

        $version = (Select-String -Path $appProject -Pattern '<Version>(.+?)</Version>' |
            Select-Object -First 1).Matches[0].Groups[1].Value
        if (-not $version) { $version = '0.0.0' }

        $stage = Join-Path $Output "LanFileTransfer-$version"
        if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
        New-Item -ItemType Directory -Path $stage -Force | Out-Null

        # 只带走运行必需的文件，不把 pdb / xml 文档塞进发布包
        Get-ChildItem $appBin -File |
            Where-Object { $_.Extension -in '.exe', '.dll', '.config', '.manifest' } |
            Copy-Item -Destination $stage

        Copy-Item (Join-Path $root 'README.md') $stage -ErrorAction SilentlyContinue
        Copy-Item (Join-Path $root 'LICENSE') $stage -ErrorAction SilentlyContinue
        Copy-Item (Join-Path $root 'NOTICE') $stage -ErrorAction SilentlyContinue
        Copy-Item (Join-Path $root 'docs\PROTOCOL.md') $stage -ErrorAction SilentlyContinue

        $zip = Join-Path $Output "LanFileTransfer-$version-win-x64.zip"
        if (Test-Path $zip) { Remove-Item $zip -Force }
        Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -Force

        $size = [math]::Round((Get-Item $zip).Length / 1KB, 1)
        Write-Host "    产物：$zip ($size KB)" -ForegroundColor Green
    }

    Write-Host ""
    Write-Host "完成（$Configuration）。可执行文件：$appBin\LanFileTransfer.exe" -ForegroundColor Green
}
finally {
    Pop-Location
}
