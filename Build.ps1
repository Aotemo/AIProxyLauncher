$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@("/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll","/r:System.Xaml.dll")
if (!(Test-Path .\Mark.png)) {
    & "$fx\csc.exe" /nologo /codepage:65001 @refs Assets.cs
    if ($LASTEXITCODE) {throw 'Asset build failed'}
    .\Assets.exe "$env:LOCALAPPDATA\ChatGPT-Launcher\ChatGPT.ico" "$env:LOCALAPPDATA\Programs\antigravity\Antigravity.exe"
    if ($LASTEXITCODE) {throw 'Asset export failed'}
}
& "$fx\csc.exe" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /win32icon:Launcher.ico @refs /r:System.Management.dll /r:System.Windows.Forms.dll /resource:Chooser.xaml /resource:Mark.png /resource:AGY.png /resource:ChatGPT.png /out:AIProxyLauncher.exe /r:System.Xml.Linq.dll /r:System.Drawing.dll Launcher.cs UI.cs Apps.cs Settings.cs Dialogs.cs Discovery.cs /r:Microsoft.CSharp.dll
if ($LASTEXITCODE) {throw 'Build failed'}
