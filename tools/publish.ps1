# 配布用ビルド（自己完結型・ReadyToRun）を作成し、Inno Setup があればインストーラーも作る。
# 使い方: powershell -ExecutionPolicy Bypass -File tools\publish.ps1
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$proj = Join-Path $root "src\AIMultiBrowser\AIMultiBrowser.csproj"
$publishDir = Join-Path $root "publish"
$out = Join-Path $publishDir "app"
$exeName = "AIMultiBrowser.exe"
$tempRoot = (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path
$stagePath = Join-Path $tempRoot ("AIMultiBrowser-" + [Guid]::NewGuid().ToString("N"))
$stage = New-Item -Path $stagePath -ItemType Directory

try {
    dotnet publish $proj -c Release -r win-x64 -p:PublishReadyToRun=true -o $stage.FullName
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }

    $published = @(Get-ChildItem -LiteralPath $stage.FullName -Force)
    if ($published.Count -ne 1 -or $published[0].PSIsContainer -or $published[0].Name -ne $exeName) {
        throw "Expected a single $exeName in the publish output."
    }

    foreach ($directory in @($publishDir, $out)) {
        $outputDirectory = New-Item -Path $directory -ItemType Directory -Force
        if ($outputDirectory.FullName -ne $directory -or ($outputDirectory.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Unexpected publish directory: $directory"
        }
    }

    # 新しい EXE が用意できてから、旧形式の配布ファイルを置き換える。
    $oldItems = Get-ChildItem -LiteralPath $out -Force | Where-Object { $_.Name -ne $exeName }
    $links = Get-ChildItem -LiteralPath $out -Force -Recurse |
        Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }
    if ($links) { throw "Unexpected links in the publish directory: $out" }

    $exePath = Join-Path $out $exeName
    Copy-Item -LiteralPath $published[0].FullName -Destination $exePath -Force
    foreach ($item in $oldItems) {
        Remove-Item -LiteralPath $item.FullName -Recurse -Force
    }
    Write-Output "Published: $exePath"
} finally {
    $resolvedStage = Get-Item -LiteralPath $stagePath
    if ($resolvedStage.FullName -eq $stagePath -and -not ($resolvedStage.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        Remove-Item -LiteralPath $resolvedStage.FullName -Recurse -Force
    }
}

$iscc = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1

if ($iscc) {
    & $iscc (Join-Path $root "installer\AIMultiBrowser.iss")
} else {
    Write-Output "Inno Setup 6 が見つからないため、インストーラーの作成は省略しました。"
}
