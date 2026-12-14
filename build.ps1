# Sniply'i derler (builds Sniply). Windows'un icindeki hazir derleyiciyi kullanir; hicbir sey indirmez.
# -Cikti: exe'nin yazilacagi yer (verilmezse bu klasordeki Sniply.exe; calisan program once kapatilmali).
param([string]$Cikti = '')
$ErrorActionPreference = 'Stop'
$kok = Split-Path -Parent $MyInvocation.MyCommand.Path
$fw  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$md  = 'C:\Windows\System32\WinMetadata'
$cikti = if ($Cikti) { $Cikti } else { Join-Path $kok 'Sniply.exe' }

$secenekler = @(
    '/nologo', '/target:winexe', '/optimize+', '/platform:anycpu', '/codepage:65001',
    "/out:$cikti",
    "/win32icon:$(Join-Path $kok 'src\Sniply.ico')",
    (Join-Path $kok 'src\Tema.cs'),
    "/win32manifest:$(Join-Path $kok 'src\app.manifest')",
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
    "/r:$fw\System.Runtime.dll",
    "/r:$fw\System.Runtime.WindowsRuntime.dll",
    "/r:$fw\System.Runtime.InteropServices.WindowsRuntime.dll",
    "/r:$fw\System.Threading.Tasks.dll",
    "/r:$fw\System.IO.dll",
    "/r:$md\Windows.Foundation.winmd",
    "/r:$md\Windows.Globalization.winmd",
    "/r:$md\Windows.Graphics.winmd",
    "/r:$md\Windows.Media.winmd",
    "/r:$md\Windows.Storage.winmd",
    (Join-Path $kok 'src\Sniply.cs')
)

& "$fw\csc.exe" @secenekler
if ($LASTEXITCODE -ne 0) { throw "Derleme basarisiz (kod $LASTEXITCODE)" }
"Tamam: $cikti"
