$ErrorActionPreference = 'Stop'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /codepage:65001 /target:winexe /optimize+ /win32manifest:AutoLayout.manifest /out:AutoLayout.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll AutoLayout.cs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "Built: $PWD\AutoLayout.exe"
