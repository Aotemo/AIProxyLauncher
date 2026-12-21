$ErrorActionPreference='Stop'
$tempDir = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString()))
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@("/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll","/r:System.Xaml.dll")
Push-Location $PSScriptRoot
try {
    & "$fx\csc.exe" /nologo /target:winexe "/out:$tempDir\Sample.exe" Sample.cs
    if ($LASTEXITCODE) { throw 'Sample build failed' }
    & "$fx\csc.exe" /nologo "/out:$tempDir\Tests.exe" /main:Tests /codepage:65001 @refs /r:System.Management.dll /r:System.Windows.Forms.dll /resource:Chooser.xaml /resource:Mark.png /resource:AGY.png /resource:ChatGPT.png /r:System.Xml.Linq.dll /r:System.Drawing.dll Launcher.cs UI.cs Apps.cs Settings.cs Dialogs.cs Discovery.cs /r:Microsoft.CSharp.dll Tests.cs
    if ($LASTEXITCODE) { throw 'Test build failed' }
    Set-Location $tempDir.FullName
    .\Tests.exe
    if ($LASTEXITCODE) { throw 'Tests failed' }
} finally {
    Pop-Location
    foreach ($name in 'Sample.exe','Tests.exe','result.txt','apps.xml','apps.xml.bak','launcher.log','test.png','demo.lnk','demo.png') {
        $file=Join-Path $tempDir.FullName $name
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
    }
    if (!(Get-ChildItem -LiteralPath $tempDir.FullName -Force)) { Remove-Item -LiteralPath $tempDir.FullName }
}
