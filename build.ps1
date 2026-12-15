param([switch]$Install, [switch]$Test)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = $PSScriptRoot
$packages = Join-Path $root '.build\packages'
$flavor = 'Clean'
$app = Join-Path $root ".build\$flavor"
$appName = 'WeekPlanClean'
$setupName = 'WeekPlan-Clean'
$version = (Get-Content -Raw -LiteralPath "$root\desktop\version.txt").Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected a three-part version.' }
New-Item -ItemType Directory -Force -Path $packages,"$app\web","$root\dist" | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Get-VerifiedFile([string]$Url,[string]$File,[string]$Hash) {
    if (!(Test-Path -LiteralPath $File)) {
        & curl.exe -fLsS --retry 2 --max-time 120 $Url -o "$File.partial"
        if ($LASTEXITCODE -ne 0) { throw "Download failed: $Url" }
        if ((Get-FileHash -LiteralPath "$File.partial").Hash -ne $Hash) { throw "Unexpected hash: $Url" }
        Rename-Item -LiteralPath "$File.partial" -NewName ([IO.Path]::GetFileName($File))
    }
    if ((Get-FileHash -LiteralPath $File).Hash -ne $Hash) { throw "Unexpected hash: $File" }
}

function Get-BuildPackage([string]$Id,[string]$Release,[string]$Hash) {
    $base = "$packages\$Id.$Release"
    Get-VerifiedFile "https://api.nuget.org/v3-flatcontainer/$Id/$Release/$Id.$Release.nupkg" "$base.nupkg" $Hash
    if (!(Test-Path -LiteralPath $base)) { [IO.Compression.ZipFile]::ExtractToDirectory("$base.nupkg",$base) }
    return $base
}

$sdk = Get-BuildPackage 'microsoft.web.webview2' '1.0.4370.26' '1C0DACAC84B70109B3FD42F90C53A0BA942ABC3A87590D7A4E0CCD86E4A06CF4'
$inno = Get-BuildPackage 'tools.innosetup' '6.7.3' 'F780898E402FF80612CC8D9FCB8C6E02932BD1CB4C900FFDAA31F9341CFB49F4'
$language = "$packages\ChineseSimplified.isl"
Get-VerifiedFile 'https://raw.githubusercontent.com/jrsoftware/issrc/6ef32198ef1f7b7b375cd4b6b90896c2a58eb4c2/Files/Languages/ChineseSimplified.isl' $language 'E0B0B350E2245F3C5E65586DFE43D574F6E7F06F2261149ABA284954B3FC9A8D'
$lib = "$sdk\lib\net462"
Copy-Item -LiteralPath "$root\index.html" -Destination "$app\web\index.html"
Copy-Item -LiteralPath "$lib\Microsoft.Web.WebView2.Core.dll","$lib\Microsoft.Web.WebView2.WinForms.dll","$sdk\runtimes\win-x64\native\WebView2Loader.dll" -Destination $app
Copy-Item -LiteralPath "$sdk\LICENSE.txt" -Destination "$app\WebView2-LICENSE.txt"
Copy-Item -LiteralPath "$sdk\NOTICE.txt" -Destination "$app\WebView2-NOTICE.txt"
$assembly = "$app\Version.cs"
'[assembly: System.Reflection.AssemblyVersion("' + $version + '.0")]' | Set-Content -Encoding ASCII -LiteralPath $assembly
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /utf8output "/out:$app\WeekPlan.exe" "/win32icon:$root\assets\weekplan.ico" "/win32manifest:$root\desktop\app.manifest" "/r:$app\Microsoft.Web.WebView2.Core.dll" "/r:$app\Microsoft.Web.WebView2.WinForms.dll" /r:System.Windows.Forms.dll /r:System.Drawing.dll "$root\desktop\WeekPlan.cs" "$root\desktop\LaunchPanel.cs" $assembly
if ($LASTEXITCODE -ne 0) { throw 'C# compilation failed.' }
if ($Test) {
    $testApp = Start-Process -FilePath "$app\WeekPlan.exe" -ArgumentList '--self-test' -WindowStyle Hidden -PassThru
    if (!$testApp.WaitForExit(45000) -or $testApp.ExitCode -ne 0) {
        throw "Self-test failed. See $env:LOCALAPPDATA\$appName\self-test.txt"
    }
    Write-Output "WebView2 self-test passed for $version"
}
& "$inno\tools\ISCC.exe" /Qp "/DAppVersion=$version" "$root\desktop\setup.iss"
if ($LASTEXITCODE -ne 0) { throw 'Setup compilation failed.' }
$setup = "$root\dist\$setupName-Setup-$version-x64.exe"
if (!(Test-Path -LiteralPath $setup)) { throw "Missing installer: $setup" }
Write-Output $setup
if ($Install) {
    if (Get-Process -Name WeekPlan -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq "$env:LOCALAPPDATA\Programs\$appName\WeekPlan.exe" }) { throw 'Close WeekPlan before installing the update.' }
    $options = @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',('/LOG="' + $root + '\.build\install.log"'))
    $process = Start-Process -FilePath $setup -ArgumentList $options -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "Setup failed: $($process.ExitCode), check .build\install.log" }
}
