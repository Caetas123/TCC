[CmdletBinding()]
param([string]$RemoteArchive)

$ErrorActionPreference = 'Stop'
$temp = (Get-Item -LiteralPath ([IO.Path]::GetTempPath())).FullName.TrimEnd([IO.Path]::DirectorySeparatorChar)
$nonce = [Guid]::NewGuid().ToString('N')
$root = Join-Path $temp ('tlt-block-test-' + $nonce)
$package = Join-Path $root 'package'
$null = New-Item -ItemType Directory -Path $package
$archive = if ($RemoteArchive) { (Resolve-Path -LiteralPath $RemoteArchive).ProviderPath } else {
  (New-Item -ItemType Directory -Path (Join-Path $root 'archive')).FullName
}
$key = [Security.Cryptography.RSA]::Create(2048)
try {
  $manifest = Join-Path $root 'manifest.json'
  $public = Join-Path $root 'public.pem'
  [IO.File]::WriteAllText($public, $key.ExportSubjectPublicKeyInfoPem())
  $bytes = [Text.Encoding]::UTF8.GetBytes("signed test block $nonce")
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
  if ($RemoteArchive) {
    $branch = "archive-test-$nonce"
    $ref = "refs/heads/$branch"
    $relative = "blocks/$($sha.Substring(0,2))/$sha-$size.br"
    $base = git -C $archive rev-parse HEAD
    if ($LASTEXITCODE) { throw 'Could not identify the archive test checkout.' }
    $mainBefore = git -C $archive ls-remote origin refs/heads/main
    if ($LASTEXITCODE -or $mainBefore -cne "$base`trefs/heads/main") { throw 'The test checkout must start on archive main.' }
    if (Test-Path -LiteralPath (Join-Path $archive $relative)) { throw 'The test block already exists.' }
    try {
      & $sync @arguments -Push -ArchiveBranch $branch
      $commit = git -C $archive rev-parse HEAD
      if ($LASTEXITCODE -or $commit -ceq $base) { throw 'The archive sync did not commit a new block.' }
      $remote = git -C $archive ls-remote origin $ref
      if ($LASTEXITCODE -or $remote -cne "$commit`t$ref") { throw 'GitHub did not receive the new block commit.' }
      $download = Join-Path $root 'downloaded.br'
      Invoke-WebRequest -Uri "https://raw.githubusercontent.com/Caetas123/game-blocks-the-last-teacher/$commit/$relative" `
        -OutFile $download -TimeoutSec 30 -MaximumRetryCount 4 -RetryIntervalSec 2
      $digest = (Get-FileHash -LiteralPath $download).Hash.ToLowerInvariant()
      if ((Get-Item -LiteralPath $download).Length -ne $size -or $digest -cne (Get-FileHash -LiteralPath $asset).Hash.ToLowerInvariant()) {
        throw 'The public test block differs from the signed package.'
      }
      Write-Host "PASS new block downloaded from GitHub before publication: $relative (SHA-256 $digest, archive commit $commit)."
    } finally {
      $head = git -C $archive rev-parse HEAD
      if ($LASTEXITCODE) { throw 'Could not identify the archive test commit for cleanup.' }
      $remote = git -C $archive ls-remote origin $ref
      if ($LASTEXITCODE) { throw 'Could not check the temporary archive branch.' }
      if ($remote) {
        if ($head -ceq $base -or $remote -cne "$head`t$ref") { throw 'The temporary archive branch changed unexpectedly.' }
        git -C $archive push "--force-with-lease=${ref}:$head" origin ":$ref"
        if ($LASTEXITCODE) { throw 'Could not remove the temporary archive branch.' }
      }
      $mainAfter = git -C $archive ls-remote origin refs/heads/main
      if ($LASTEXITCODE -or $mainAfter -cne $mainBefore) { throw 'Archive main changed during the write test.' }
    }
    return
  }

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
