$ErrorActionPreference = 'Stop'

$ProjectRoot = Split-Path -Parent $PSScriptRoot
$DistDir = Join-Path $ProjectRoot 'dist'
New-Item -ItemType Directory -Force -Path $DistDir | Out-Null

$OutExe = Join-Path $DistDir 'Antigravity-LanguagePack-Setup.exe'
$Csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $Csc)) {
  throw ".NET Framework csc.exe를 찾을 수 없습니다: $Csc"
}

$argsList = New-Object System.Collections.Generic.List[string]
@(
  '/nologo',
  '/target:winexe',
  '/optimize+',
  '/utf8output',
  "/out:$OutExe",
  '/r:System.dll',
  '/r:System.Core.dll',
  '/r:System.Drawing.dll',
  '/r:System.Windows.Forms.dll',
  '/r:System.Web.Extensions.dll',
  "/resource:$(Join-Path $ProjectRoot 'runtime\main-bridge.js'),main-bridge.js",
  "/resource:$(Join-Path $ProjectRoot 'runtime\dom-engine.js'),dom-engine.js",
  "/resource:$(Join-Path $ProjectRoot 'lib\paths.js'),paths.js"
) | ForEach-Object { $argsList.Add($_) }

# locales/*.json 전체 자동 내장
$localeFiles = Get-ChildItem (Join-Path $ProjectRoot 'locales') -Filter '*.json' | Sort-Object Name
foreach ($lf in $localeFiles) {
  $argsList.Add("/resource:$($lf.FullName),locale:$($lf.Name)")
}

$argsList.Add((Join-Path $PSScriptRoot 'AsarPatcher.cs'))
$argsList.Add((Join-Path $PSScriptRoot 'Program.cs'))

Write-Host "[빌드] 다국어 언어팩 설치기(.exe) 컴파일 중... (내장 JSON: $($localeFiles.Count)개)" -ForegroundColor Cyan
& $Csc @argsList
if ($LASTEXITCODE -ne 0) {
  throw "컴파일 실패 (종료 코드: $LASTEXITCODE)"
}

$info = Get-Item $OutExe
Write-Host ("[완료] 빌드 성공: {0} ({1:N1} KB)" -f $info.FullName, ($info.Length / 1KB)) -ForegroundColor Green
