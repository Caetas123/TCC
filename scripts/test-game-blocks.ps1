$ErrorActionPreference = 'Stop'
$temp = (Get-Item -LiteralPath ([IO.Path]::GetTempPath())).FullName.TrimEnd([IO.Path]::DirectorySeparatorChar)
$root = Join-Path $temp ('tlt-block-test-' + [Guid]::NewGuid().ToString('N'))
$package = Join-Path $root 'package'
$archive = Join-Path $root 'archive'
$null = New-Item -ItemType Directory -Path $package, $archive
$key = [Security.Cryptography.RSA]::Create(2048)
try {
  $manifest = Join-Path $root 'manifest.json'
  $public = Join-Path $root 'public.pem'
  [IO.File]::WriteAllText($public, $key.ExportSubjectPublicKeyInfoPem())
  $bytes = [Text.Encoding]::UTF8.GetBytes('signed game block')
  $sha = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)).ToLowerInvariant()
  $asset = Join-Path $package "block-$sha.br"
  $out = [IO.File]::Create($asset)
  $encoder = [IO.Compression.BrotliStream]::new($out, [IO.Compression.CompressionLevel]::Optimal)
  try { $encoder.Write($bytes) } finally { $encoder.Dispose(); $out.Dispose() }
  $size = (Get-Item -LiteralPath $asset).Length
  $game = @{schema=1;channel='stable';number=3;notes=@{commit=('1' * 40)};files=@(@{
    blocks=@(@{sha256=$sha;size=$bytes.Length;compressedSize=$size})
  })} | ConvertTo-Json -Depth 6 -Compress
  $data = [Text.Encoding]::UTF8.GetBytes($game)
  $signature = $key.SignData($data, [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pss)
  @{manifest=[Convert]::ToBase64String($data);signature=[Convert]::ToBase64String($signature)} |
    ConvertTo-Json -Compress | Set-Content -LiteralPath $manifest -Encoding utf8NoBOM

  $arguments = @{Manifest=$manifest;PublicKey=$public;Archive=$archive;Package=$package}
  $sync = Join-Path $PSScriptRoot 'sync-game-blocks.ps1'
  & $sync @arguments
  $stored = Join-Path $archive "blocks/$($sha.Substring(0,2))/$sha-$size.br"
  if ((Get-FileHash -LiteralPath $stored).Hash -cne (Get-FileHash -LiteralPath $asset).Hash) {
    throw 'Verified archive block differs from the package.'
  }
  Remove-Item -LiteralPath $asset
  & $sync @arguments
  [IO.File]::WriteAllBytes($stored, [byte[]]::new($size))
  $rejected = $false
  try { & $sync @arguments } catch { $rejected = $true }
  if (!$rejected) { throw 'A corrupt archived block passed verification.' }
  Write-Host 'PASS signed block archive supports verification, repeated sync and corruption rejection.'
} finally {
  $key.Dispose()
  $resolved = (Resolve-Path -LiteralPath $root).ProviderPath
  if ((Split-Path -Parent $resolved) -ne $temp -or $resolved -ne $root) { throw 'Unexpected test cleanup path.' }
  Remove-Item -LiteralPath $resolved -Recurse
}
