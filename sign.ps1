param([Parameter(Mandatory)][string]$File)
# Authenticode signing (run by Windows PowerShell 5.1 from build.bat). Certificate source:
#   1. env SIGN_THUMBPRINT: a code-signing cert in CurrentUser\My (use a real CA cert for release)
#   2. otherwise reuse/create self-signed CN=TrayMonitor (Self-Signed); internal use only, not trusted elsewhere
# Timestamp: set env SIGN_TIMESTAMP_URL to enable (no network access by default).
try {
    $ErrorActionPreference = 'Stop'
    $store = 'Cert:\CurrentUser\My'
    if ($env:SIGN_THUMBPRINT) {
        $cert = Get-Item "$store\$($env:SIGN_THUMBPRINT)"
    } else {
        $subject = 'CN=TrayMonitor (Self-Signed)'
        $cert = Get-ChildItem $store -CodeSigningCert | Where-Object { $_.Subject -eq $subject -and $_.NotAfter -gt (Get-Date) } | Select-Object -First 1
        if (-not $cert) {
            $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject $subject -CertStoreLocation $store -NotAfter (Get-Date).AddYears(10)
            Write-Host "Created self-signed cert: $($cert.Thumbprint)"
        }
    }
    $p = @{ FilePath = $File; Certificate = $cert; HashAlgorithm = 'SHA256' }
    if ($env:SIGN_TIMESTAMP_URL) { $p.TimestampServer = $env:SIGN_TIMESTAMP_URL }
    $r = Set-AuthenticodeSignature @p
    if (-not $r.SignerCertificate) { throw "Sign failed: $($r.StatusMessage)" }
    Write-Host "Signed: $($r.SignerCertificate.Thumbprint) [$($r.Status)]"
} catch {
    Write-Host "ERROR: $_"
    exit 1
}
