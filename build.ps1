# Builds HallowNotes.exe with the C# compiler that ships with Windows (.NET Framework 4.8) - nothing to install.
#   .\build.ps1          the app (+ HallowNotes.exe.config, copied into package\ too)
#   .\build.ps1 -Tests   also tests\NotesTests.exe (piece table edits + undo / redo + several carets, every lexer on samples, find /
#                        replace + regex, encodings round trip + detection, line endings, a generated 200 MB file's open time and memory,
#                        typing latency in a 100,000-line file, diff, pretty print, macros, session backup / restore of unsaved text,
#                        pipe / status contents). Everything the tests write is inside HALLOW_NOTES_TESTDIR (a temp folder); the
#                        clipboard is a fake one.
param([switch]$Tests)
$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fw\WPF"
$src = Join-Path $PSScriptRoot 'src'
$out = Join-Path $PSScriptRoot 'HallowNotes.exe'
$refs = "$wpf\PresentationFramework.dll", "$wpf\PresentationCore.dll", "$wpf\WindowsBase.dll", "$wpf\UIAutomationProvider.dll", "$wpf\UIAutomationTypes.dll", "$fw\System.Xaml.dll", "$fw\System.Xml.dll",
    "$fw\System.Windows.Forms.dll", "$fw\System.Drawing.dll", "$fw\System.Runtime.Serialization.dll", "$fw\System.Core.dll", "$fw\System.IO.Compression.dll", "$fw\System.IO.Compression.FileSystem.dll",
    "$fw\System.Web.Extensions.dll"
# app.manifest: per-monitor DPI aware v2 (embedded); app.config -> HallowNotes.exe.config: WPF's per-monitor DPI switch
$common = @('/nologo', '/optimize+', '/langversion:5', '/codepage:65001', "/win32icon:$src\hallow.ico", "/win32manifest:$src\app.manifest", "/resource:$src\Theme.xaml,HallowNotes.Theme.xaml", "/resource:$src\hallow.ico,HallowNotes.hallow.ico") + ($refs | ForEach-Object { "/reference:$_" })
$files = Get-ChildItem $src -Filter *.cs | ForEach-Object FullName
& "$fw\csc.exe" @($common + @('/target:winexe', "/out:$out", '/main:HallowNotes.Program') + $files)
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
Copy-Item (Join-Path $src 'app.config') "$out.config" -Force
$pkg = Join-Path $PSScriptRoot 'package'
if (Test-Path $pkg) { Copy-Item $out $pkg -Force; Copy-Item "$out.config" $pkg -Force; Copy-Item (Join-Path $PSScriptRoot 'FontAwesome-LICENSE.txt') $pkg -Force }
"Built $out ($([math]::Round((Get-Item $out).Length / 1KB)) KB) + HallowNotes.exe.config"
if ($Tests) {
    $t = Join-Path $PSScriptRoot 'tests\NotesTests.exe'
    $testFiles = @(Get-ChildItem (Join-Path $PSScriptRoot 'tests') -Filter *.cs | ForEach-Object FullName)
    & "$fw\csc.exe" @($common + @('/target:exe', "/out:$t", '/main:HallowNotes.Tests.Run') + $files + $testFiles)
    if ($LASTEXITCODE -ne 0) { throw "Test build failed" }
    Copy-Item (Join-Path $src 'app.config') "$t.config" -Force
    "Built $t"
}
