# SnipLingo'nun yeni surumunu GitHub'da yayinlar (publishes a new SnipLingo release on GitHub).
#
# Calisan SnipLingo'lar bu surumu kendiliginden gorur ve "Guncelle" secenegini gosterir.
#
# Kullanim:
#   1) src\SnipLingo.cs icindeki  SURUM = "1.0.0"  satirindaki sayiyi artir (ornek: 1.0.1).
#   2) Degisiklikleri kaydet ve gonder (git commit, git push).
#   3) .\release.ps1 -Not "Bu surumde ne degisti"
#
# GitHub girisi icin bu bilgisayarda "git push" ile kaydedilmis girisi kullanir; sifre ya da anahtar sormaz, yazmaz.
param([string]$Not = '')
$ErrorActionPreference = 'Stop'
$kok = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $kok
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

# 1) Surum numarasi kaynak koddan okunur.
$kaynak = [IO.File]::ReadAllText((Join-Path $kok 'src\SnipLingo.cs'))
if ($kaynak -notmatch 'public const string SURUM = "(\d+\.\d+\.\d+)";') { throw 'src\SnipLingo.cs icinde SURUM satiri bulunamadi.' }
$surum = $Matches[1]
$etiket = "v$surum"

# 2) Depo adi git baglantisindan okunur.
$uzak = git remote get-url origin
if ($uzak -notmatch 'github\.com[:/]([^/]+)/([^/]+?)(\.git)?$') { throw "GitHub deposu anlasilamadi: $uzak" }
$depo = $Matches[1] + '/' + $Matches[2]

# 3) Yayinlanan surum GitHub'daki kodla ayni olmali.
if (git status --porcelain) { throw 'Kaydedilmemis degisiklik var. Once git commit ve git push yap.' }
git fetch -q origin
if ((git rev-parse HEAD) -ne (git rev-parse origin/main)) { throw 'Bu bilgisayardaki kod GitHub''daki ile ayni degil. Once git push yap.' }
$kayit = git rev-parse HEAD

# 4) Derle. Calisan programa dokunmamak icin gecici bir klasore derlenir.
$gecici = Join-Path $env:TEMP "SnipLingo-surum-$surum"
New-Item -ItemType Directory -Force $gecici | Out-Null
$exe = Join-Path $gecici 'SnipLingo.exe'
& (Join-Path $kok 'build.ps1') -Cikti $exe | Out-Null
if ((Get-Item $exe).VersionInfo.FileVersion -ne "$surum.0") { throw 'Derlenen exe''nin surumu beklenenle ayni degil.' }
$boyut = (Get-Item $exe).Length
$ozet = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLower()

# 5) Kayitli GitHub girisi (ekrana ya da dosyaya yazilmaz).
$girdi = Join-Path $gecici 'giris.txt'
[IO.File]::WriteAllText($girdi, "protocol=https`nhost=github.com`n`n")
$env:GCM_INTERACTIVE = 'never'
$yanit = cmd /c "git credential fill < `"$girdi`" 2>nul"
Remove-Item $girdi -Force
$anahtar = ($yanit | Where-Object { $_ -like 'password=*' }) -replace '^password=', ''
$yanit = $null
if (-not $anahtar) { throw 'Kayitli GitHub girisi bulunamadi. Once bir kez "git push" yapip giris yap.' }
$baslik = @{ 'User-Agent' = 'SnipLingo-release'; 'Accept' = 'application/vnd.github+json'; 'Authorization' = "Bearer $anahtar" }
$anahtar = $null
$api = "https://api.github.com/repos/$depo"

# 6) Ayni surum daha once yayinlanmis olmamali.
$var = $true
try { Invoke-RestMethod -Uri "$api/releases/tags/$etiket" -Headers $baslik | Out-Null }
catch { if ($_.Exception.Response.StatusCode.value__ -eq 404) { $var = $false } else { throw } }
if ($var) { throw "$etiket zaten yayinlanmis. src\SnipLingo.cs icindeki SURUM'u artir." }

# 7) Once taslak olustur, exe'yi yukle ve dogrula, en son yayinla (boylece exe'siz surum hic gorunmez).
$govde = @{ tag_name = $etiket; target_commitish = $kayit; name = "SnipLingo $surum"; body = $Not; draft = $true } | ConvertTo-Json
$s = Invoke-RestMethod -Method Post -Uri "$api/releases" -Headers $baslik -ContentType 'application/json; charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes($govde))
$y = Invoke-RestMethod -Method Post -Uri "https://uploads.github.com/repos/$depo/releases/$($s.id)/assets?name=SnipLingo.exe" -Headers $baslik -ContentType 'application/octet-stream' -InFile $exe
if ($y.size -ne $boyut -or ($y.digest -and $y.digest -ne "sha256:$ozet")) {
    throw 'Yuklenen dosya dogrulanamadi. Taslak surum GitHub''da duruyor; Releases sayfasindan silip yeniden dene.'
}
$s = Invoke-RestMethod -Method Patch -Uri "$api/releases/$($s.id)" -Headers $baslik -ContentType 'application/json' -Body '{"draft":false}'
$baslik = $null
Remove-Item $gecici -Recurse -Force

"Yayinlandi: SnipLingo $surum"
"Sayfa:    $($s.html_url)"
"Indirme:  https://github.com/$depo/releases/latest/download/SnipLingo.exe"
"SHA-256:  $ozet"
