#requires -Version 7.4

$ErrorActionPreference = 'Stop'
$commit = 'a' * 40
$repository = 'example/toolkit'
$tag = 'v' + @(& "$PSScriptRoot/../Get-Components.ps1")[0].version
$digest = 'sha256:' + '0' * 64

function gh {
    $global:LASTEXITCODE = 0
    $endpoint = $args -like 'repos/*' | Select-Object -First 1
    switch -Wildcard ($endpoint) {
        '*/workflows/ci.yml/runs?*' {
            return @{ id = 1; head_sha = $commit; head_branch = 'main'; conclusion = 'success';
                event = 'push'; head_repository = @{ full_name = $repository } } | ConvertTo-Json
        }
        '*/runs/1/artifacts?*' {
            if ($args -notcontains '--paginate' -or $args -notcontains '--slurp') { throw 'Expected all artifact pages.' }
            return @"
[
  {"artifacts":[{"id":10,"name":"release-assets","expired":false,"created_at":"2026-01-01T00:00:00Z"}]},
  {"artifacts":[
    {"id":11,"name":"release-assets","expired":false,"created_at":"2026-01-02T00:00:00Z"},
    {"id":12,"name":"release-assets","expired":false,"created_at":"2026-01-02T00:00:00Z","digest":"$digest"},
    {"id":13,"name":"release-assets","expired":true,"created_at":"2026-01-03T00:00:00Z"}
  ]}
]
"@
        }
        '*/artifacts/12/zip' { return 'content with a different digest' }
        default { throw "Unexpected GitHub request for $endpoint." }
    }
}

try {
    & "$PSScriptRoot/../Get-ValidatedReleasePackage.ps1" -Tag $tag -Commit $commit -Repository $repository -PackageDirectory ([IO.Path]::GetTempPath())
    throw 'Accepted an archive with a different digest.'
} catch {
    if ($_.Exception.Message -ne 'SHA-256 digest mismatch for artifact 12.') { throw }
}
Write-Host 'Passed release archive selection across workflow attempts.'
