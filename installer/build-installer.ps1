# GOZ-25: Gözcü kurulum dosyasını üretir.
# Kullanım (repo kökünden, VS Developer PowerShell):
#   .\installer\build-installer.ps1                         # imzasız
#   .\installer\build-installer.ps1 -Thumbprint <parmakizi> # test sertifikasıyla imzalı
#
# Adımlar: 1) self-contained yayın  2) kendi dosyalarımızı imzala  3) Inno Setup ile paketle (kurulum + kaldırıcı imzalanır)
# Sertifika Windows sertifika deposundan parmak iziyle kullanılır; .pfx dosyası ya da şifre gerekmez, repoya bir şey girmez.
# İmzalama sign.ps1 ile yapılır (Windows SDK / signtool gerekmez).

param(
    [string]$Thumbprint,
    [string]$Iscc
)

$ErrorActionPreference = "Stop"
$root       = Split-Path $PSScriptRoot -Parent
$project    = Join-Path $root "Gozcu\Gozcu.App\Gozcu.App.csproj"
$publishDir = Join-Path $PSScriptRoot "publish"
$signScript = Join-Path $PSScriptRoot "sign.ps1"

# ISCC.exe: Inno Setup 7 (64 veya 32 bit) ya da 6 klasöründe aranır.
if (-not $Iscc) {
    $Iscc = @(
        "$env:ProgramFiles\Inno Setup 7\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $Iscc -or -not (Test-Path $Iscc)) { throw "Inno Setup bulunamadı (https://jrsoftware.org/isdl.php adresinden kurun)." }

# 1) Yayın: self-contained, kullanıcıda .NET kurulu olması gerekmez. Trim kullanılmaz (WPF desteklemiyor).
Write-Host "1/3 Yayınlanıyor..." -ForegroundColor Cyan
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
dotnet publish $project -c Release -r win-x64 --self-contained true -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish başarısız." }

$isccArgs = @()

if ($Thumbprint) {
    # 2) Yalnızca kendi dosyalarımız imzalanır (.NET ve paket DLL'leri zaten kendi yayıncılarınca imzalı).
    Write-Host "2/3 Uygulama dosyaları imzalanıyor..." -ForegroundColor Cyan
    $ownFiles = Get-ChildItem $publishDir -File | Where-Object { $_.Name -like "Gozcu*.exe" -or $_.Name -like "Gozcu*.dll" }
    foreach ($file in $ownFiles) {
        & $signScript -Thumbprint $Thumbprint -Path $file.FullName
        if ($LASTEXITCODE -ne 0) { throw "İmzalanamadı: $($file.Name)" }
    }

    # Inno Setup kurulum dosyasını ve kaldırıcıyı aynı betikle imzalar ($q = tırnak, $f = tırnaklı dosya adı).
    $isccArgs += "/DSIGN"
    $isccArgs += ('/Ssigntool=powershell.exe -NoProfile -ExecutionPolicy Bypass -File $q' + $signScript + '$q -Thumbprint ' + $Thumbprint + ' -Path $f')
} else {
    Write-Host "2/3 Parmak izi verilmedi, imzalama atlandı." -ForegroundColor Yellow
}

# 3) Paketleme
Write-Host "3/3 Kurulum dosyası oluşturuluyor..." -ForegroundColor Cyan
& $Iscc @isccArgs (Join-Path $PSScriptRoot "Gozcu.iss")
if ($LASTEXITCODE -ne 0) { throw "Inno Setup derlemesi başarısız." }

Write-Host "Hazır: $(Join-Path $PSScriptRoot 'output')" -ForegroundColor Green
