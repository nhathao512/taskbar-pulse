# Đóng gói app thành dist\TaskbarMonitor-<phiên bản>-win-x64.zip để gửi cho người khác.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'src\TaskbarMonitor.App\TaskbarMonitor.App.csproj'
$version = ([xml](Get-Content $project -Encoding UTF8)).SelectSingleNode('//Version').InnerText
$dist = Join-Path $root 'dist'
$build = Join-Path $dist 'build'

dotnet test (Join-Path $root 'tests\TaskbarMonitor.Core.Tests') -c Release --artifacts-path $build --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Test không đạt, dừng đóng gói.' }

# self-contained: kèm sẵn .NET nên máy khác không cần cài gì. PublishSingleFile: gộp thành một file .exe.
# Không bật nén trong .exe vì sẽ tốn thêm RAM khi chạy; file zip đã nén rồi.
dotnet publish $project -c Release -r win-x64 --self-contained true --artifacts-path $build --nologo -v q `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none
if ($LASTEXITCODE -ne 0) { throw 'Đóng gói lỗi.' }

$exe = Join-Path $build 'publish\TaskbarMonitor.App\release_win-x64\TaskbarMonitor.App.exe'
$zip = Join-Path $dist "TaskbarMonitor-$version-win-x64.zip"
Compress-Archive -Path $exe, (Join-Path $root 'README.md') -DestinationPath $zip -Force

"Xong: $zip ({0:F0} MB)" -f ((Get-Item $zip).Length / 1MB)
"SHA256: $((Get-FileHash $zip -Algorithm SHA256).Hash)"
