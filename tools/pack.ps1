<#
.SYNOPSIS
    打包 DevDock 給使用者：測試 -> 清空 publish\ -> 發佈單一 exe -> 壓成 zip。

.DESCRIPTION
    輸出 dist\DevDock-<版本>-win-x64.zip 與同名 .sha256。
    版本取自 Directory.Build.props，並檢查 CHANGELOG.md 有對應紀錄。

.PARAMETER SkipTests
    略過 dotnet test（只建議在剛跑過測試時使用）。

.EXAMPLE
    pwsh tools/pack.ps1
#>
[CmdletBinding()]
param(
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$publishDir = Join-Path $root 'publish'
$distDir = Join-Path $root 'dist'

function Invoke-Step([string]$Name, [scriptblock]$Action) {
    Write-Host "==> $Name" -ForegroundColor Cyan
    & $Action
    if ($LASTEXITCODE -ne 0) { throw "$Name 失敗（exit code $LASTEXITCODE）" }
}

# 1. 取得版本並檢查 CHANGELOG
[xml]$props = Get-Content (Join-Path $root 'Directory.Build.props') -Raw
$version = $props.SelectSingleNode('/Project/PropertyGroup/Version')?.InnerText
if (-not $version) { throw '在 Directory.Build.props 找不到 Version' }

$changelog = Get-Content (Join-Path $root 'CHANGELOG.md') -Raw
if ($changelog -notmatch [regex]::Escape("## [$version]")) {
    throw "CHANGELOG.md 沒有 $version 的紀錄，請先補上"
}
Write-Host "版本：$version"

Push-Location $root
try {
    # 2. 測試
    if ($SkipTests) {
        Write-Warning '已略過測試'
    } else {
        Invoke-Step '執行測試' { dotnet test DevDock.slnx -c Release --nologo }
    }

    # 3. 清空 publish\（避免舊檔殘留）後發佈
    Write-Host '==> 清空 publish\' -ForegroundColor Cyan
    if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
    Invoke-Step '發佈單一 exe' {
        dotnet publish src/DevDock.App -p:PublishProfile=win-x64 --nologo
    }

    # 4. 檢查輸出：只能有 DevDock.exe，不可帶 pdb（含本機路徑）
    $exe = Join-Path $publishDir 'DevDock.exe'
    if (-not (Test-Path $exe)) { throw "找不到 $exe" }
    $extra = Get-ChildItem $publishDir -Recurse -File | Where-Object { $_.Name -ne 'DevDock.exe' }
    if ($extra) {
        throw "publish\ 出現預期外的檔案：$($extra.Name -join ', ')"
    }

    # 5. 組出 zip 內容：exe、README、範例設定、更新紀錄、使用手冊
    $name = "DevDock-$version-win-x64"
    $stage = Join-Path ([System.IO.Path]::GetTempPath()) "$name-$([guid]::NewGuid().ToString('N'))"
    New-Item -ItemType Directory -Path $stage | Out-Null
    try {
        Copy-Item $exe $stage
        foreach ($f in 'README.md', 'CHANGELOG.md', 'config.example.yaml') {
            Copy-Item (Join-Path $root $f) $stage
        }

        # 使用手冊：README 與手冊內的相對連結要在 zip 內仍然有效，所以維持 docs\ 結構
        $stageDocs = Join-Path $stage 'docs'
        New-Item -ItemType Directory -Path $stageDocs | Out-Null
        foreach ($f in 'user-guide.md', 'item-types.md') {
            Copy-Item (Join-Path $root "docs\$f") $stageDocs
        }
        Copy-Item (Join-Path $root 'docs\images') $stageDocs -Recurse

        New-Item -ItemType Directory -Path $distDir -Force | Out-Null
        $zip = Join-Path $distDir "$name.zip"
        if (Test-Path $zip) { Remove-Item $zip -Force }
        Write-Host '==> 壓縮' -ForegroundColor Cyan
        Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip
    } finally {
        Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
    }

    # 6. 雜湊值，讓使用者可驗證檔案沒被改過
    $hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -Path "$zip.sha256" -Value "$hash  $name.zip" -Encoding ascii

    $sizeMb = [math]::Round((Get-Item $zip).Length / 1MB, 1)
    Write-Host ''
    Write-Host "完成：$zip（$sizeMb MB）" -ForegroundColor Green
    Write-Host "SHA256：$hash"
} finally {
    Pop-Location
}
