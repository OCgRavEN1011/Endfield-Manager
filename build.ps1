$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $csc)) { throw 'Requires Windows x64 with .NET Framework 4.8' }
New-Item -Path bin -ItemType Directory -Force | Out-Null
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /win32icon:assets\Endfield.ico /out:bin\EndfieldManager.exe /resource:assets\OfficialMark.png,OfficialMark.png /resource:assets\TvMark.png,TvMark.png Manager.cs Terminal.cs WindowShell.cs Engine.cs Shutdown.cs Online.cs /r:System.Web.Extensions.dll /resource:assets\Global.txt,Global.txt /resource:assets\Official.txt,Official.txt /resource:assets\Bilibili.txt,Bilibili.txt /resource:assets\Streaming.txt,Streaming.txt
if ($LASTEXITCODE) { throw 'Build failed' }
& $csc /nologo /out:bin\Tests.exe Tests.cs Engine.cs Shutdown.cs Online.cs /r:System.Web.Extensions.dll /resource:assets\Global.txt,Global.txt /resource:assets\Official.txt,Official.txt /resource:assets\Bilibili.txt,Bilibili.txt /resource:assets\Streaming.txt,Streaming.txt
if ($LASTEXITCODE) { throw 'Test build failed' }
& .\bin\Tests.exe
if ($LASTEXITCODE) { throw 'Tests failed' }
