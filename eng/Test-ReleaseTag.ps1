#requires -Version 7.4

[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('\Av[0-9][0-9A-Za-z.-]*\z')][string]$Tag,
    [Parameter(Mandatory)][ValidatePattern('\A[a-f0-9]{40}\z')][string]$Commit
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$signer = '5CC3DCD680DC401861A93978D03F638CD9398C31'
$object = git -C $root rev-parse --verify "refs/tags/$Tag^{tag}"
if ($LASTEXITCODE) { throw "Expected an annotated tag for $Tag." }

# Check the name and target inside the signed object, including on a detached checkout.
$header = @(git -C $root cat-file tag $object)
if ($LASTEXITCODE -or $header[0] -cne "object $Commit" -or $header[1] -cne 'type commit' -or $header[2] -cne "tag $Tag") {
    throw "Expected $Tag to name commit $Commit."
}
$status = @(git -C $root verify-tag --raw $object 2>&1)
if ($LASTEXITCODE -or !($status -cmatch "^\[GNUPG:\] VALIDSIG $signer ")) {
    throw "Cannot verify the signature on $Tag with release key $signer."
}
Write-Host "Verified $Tag at $Commit with release key $signer."
