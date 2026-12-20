param(
    [Parameter(Mandatory)][ValidatePattern('^v[0-9]+\.[0-9]+\.[0-9]+$')][string]$Tag,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$Hash
)
$ErrorActionPreference = 'Stop'
$body = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $PSScriptRoot 'template.md')
$file = Join-Path $PSScriptRoot "$Tag.json"
# A tag without custom highlights still gets installation instructions in all four languages.
$notes = if (Test-Path -LiteralPath $file) {
    Get-Content -Raw -Encoding UTF8 -LiteralPath $file | ConvertFrom-Json
}
foreach ($code in 'en','ko','ja','ru') {
    $text = ($notes.$code -join "`n").Trim()
    if ($notes -and !$text) { throw "Missing $code notes for $Tag" }
    $body = $body.Replace("{{$code}}", $text)
}
$body.Replace('{{tag}}',$Tag).Replace('{{sha256}}',$Hash.ToLowerInvariant()).Trim()
