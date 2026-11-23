#Requires -Version 7.0
<#
.SYNOPSIS
  Generates the AudioLanes release signing key (ECDSA P-256).

.DESCRIPTION
  - Writes the PUBLIC key to src/AudioLanes.Core/Updates/update-public-key.pem (commit it).
  - Sends the PRIVATE key straight to the GitHub Actions secret UPDATE_SIGNING_KEY through stdin;
    it is never written to disk unless you pass -BackupPath.
  Run it once from the repository root. Re-running rotates the key: builds signed with the old key
  will no longer accept new updates, so only rotate if the key is compromised.

.PARAMETER Repository
  owner/repo that holds the source code and the CI secret.

.PARAMETER BackupPath
  Optional file to keep an offline copy of the private key (store it in your password manager / encrypted drive).
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string] $Repository = 'z115666/AudioLanes',
    [string] $BackupPath
)

$ErrorActionPreference = 'Stop'
$pemPath = Join-Path $PSScriptRoot '..' 'src' 'AudioLanes.Core' 'Updates' 'update-public-key.pem'

if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
    throw 'GitHub CLI (gh) is required: winget install GitHub.cli, then gh auth login.'
}

if ((Get-Content $pemPath -Raw) -notmatch 'NOT-CONFIGURED' -and -not $PSCmdlet.ShouldContinue(
        'A signing key is already configured. Rotating it breaks updates for builds signed with the old key. Continue?', 'Rotate key')) {
    return
}

$key = [System.Security.Cryptography.ECDsa]::Create([System.Security.Cryptography.ECCurve+NamedCurves]::nistP256)
try {
    $public = $key.ExportSubjectPublicKeyInfoPem()
    $private = $key.ExportPkcs8PrivateKeyPem()

    if ($PSCmdlet.ShouldProcess($Repository, 'Set secret UPDATE_SIGNING_KEY')) {
        $private | gh secret set UPDATE_SIGNING_KEY --repo $Repository
        if ($LASTEXITCODE -ne 0) { throw 'gh secret set failed.' }
    }

    if ($BackupPath) {
        Set-Content -Path $BackupPath -Value $private -NoNewline
        Write-Warning "Private key backup written to $BackupPath. Move it to a safe place."
    }

    Set-Content -Path $pemPath -Value $public -NoNewline
    Write-Host "Public key written to $pemPath. Commit it:" -ForegroundColor Green
    Write-Host '  git add src/AudioLanes.Core/Updates/update-public-key.pem'
    Write-Host '  git commit -m "Configure release signing key"'
}
finally {
    $private = $null
    $key.Dispose()
}
