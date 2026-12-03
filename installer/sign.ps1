# GOZ-25: Tek bir dosyayı Windows sertifika deposundaki kod imzalama sertifikasıyla imzalar.
# Windows SDK (signtool) gerekmez, PowerShell'in kendi Set-AuthenticodeSignature komutu kullanılır.
# build-installer.ps1 ve Inno Setup (kurulum + kaldırıcı) bu betiği çağırır.
param(
    [Parameter(Mandatory)] [string]$Thumbprint,
    [Parameter(Mandatory)] [string]$Path,
    [string]$TimestampUrl = "http://timestamp.digicert.com"
)

$ErrorActionPreference = "Stop"
$cert = Get-Item "Cert:\CurrentUser\My\$Thumbprint" -ErrorAction SilentlyContinue
if (-not $cert) { Write-Error "Sertifika bulunamadı: $Thumbprint"; exit 1 }

$result = Set-AuthenticodeSignature -FilePath $Path -Certificate $cert -HashAlgorithm SHA256 -TimestampServer $TimestampUrl

# Test sertifikasının kökü güvenilir olmadığı için Status "UnknownError" olabilir; imza yine de dosyaya eklenmiştir.
# Asıl kontrol: imzalayan sertifika dosyaya yazıldı mı?
if ($null -eq $result.SignerCertificate -or $result.SignerCertificate.Thumbprint -ne $cert.Thumbprint) {
    Write-Error "İmzalanamadı: $Path ($($result.StatusMessage))"
    exit 1
}
Write-Host "İmzalandı: $(Split-Path $Path -Leaf)"
exit 0
