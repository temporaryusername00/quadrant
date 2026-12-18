# Builds bin\OrbitManager.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
# No SDK or Visual Studio needed. The WebView2 DLLs in lib\ (Microsoft, from NuGet) are copied next to the exe.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $fw 'csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc (.NET Framework 4.x required)" }
$bin = Join-Path $root 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null
$out = Join-Path $bin 'OrbitManager.exe'
$lib = Join-Path $root 'lib'

# App icon: drawn by src\Brand.cs. Regenerated whenever the artwork code changes.
$brand = Join-Path $root 'src\Brand.cs'
$ico = Join-Path $root 'src\app.ico'
if (-not (Test-Path $ico) -or (Get-Item $brand).LastWriteTime -gt (Get-Item $ico).LastWriteTime) {
    # a child PowerShell, so the compiled helper type never clashes with an earlier build in this session
    powershell -NoProfile -Command "Add-Type -Path '$brand' -ReferencedAssemblies System.Drawing; [MultiRobloxGrid.Brand]::WriteIco('$ico')"
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $ico)) { throw "Couldn't draw the app icon" }
}

$src = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object FullName
& $csc /nologo /target:winexe /platform:x64 /optimize+ /warn:4 /nowarn:1998 /out:$out `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    /r:System.Security.dll "/r:$fw\System.Web.Extensions.dll" "/r:$fw\System.Runtime.dll" "/r:$fw\System.Threading.Tasks.dll" `
    "/r:$lib\Microsoft.Web.WebView2.Core.dll" "/r:$lib\Microsoft.Web.WebView2.WinForms.dll" `
    /win32manifest:"$root\src\app.manifest" /win32icon:"$ico" "/resource:$ico,Orbit.app.ico" $src
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
Copy-Item "$lib\Microsoft.Web.WebView2.Core.dll", "$lib\Microsoft.Web.WebView2.WinForms.dll", "$lib\WebView2Loader.dll" $bin -Force
Write-Host "Built $out"
