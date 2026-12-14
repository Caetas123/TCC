[CmdletBinding(DefaultParameterSetName = 'Package')]
param(
  [Parameter(Mandatory)][string]$Manifest,
  [Parameter(Mandatory)][string]$PublicKey,
  [Parameter(Mandatory)][string]$Archive,
  [Parameter(Mandatory, ParameterSetName = 'Package')][string]$Package,
  [Parameter(Mandatory, ParameterSetName = 'Published')][switch]$Published,
  [switch]$Push,
  [ValidatePattern('^(main|archive-test-[a-f0-9]{32})$')][string]$ArchiveBranch = 'main'
)
$ErrorActionPreference = 'Stop'
$Archive = (Resolve-Path -LiteralPath $Archive).ProviderPath
if ($Push) {
  $dirty = git -C $Archive status --porcelain
  if ($LASTEXITCODE -or $dirty) { throw 'The block archive checkout must be clean before syncing.' }
}

$envelope = Get-Content -Raw -LiteralPath $Manifest | ConvertFrom-Json
$payload = [Convert]::FromBase64String($envelope.manifest)
$signature = [Convert]::FromBase64String($envelope.signature)
$rsa = [Security.Cryptography.RSA]::Create()
try {
  $rsa.ImportFromPem((Get-Content -Raw -LiteralPath $PublicKey))
  if (!$rsa.VerifyData($payload, $signature, [Security.Cryptography.HashAlgorithmName]::SHA256,
      [Security.Cryptography.RSASignaturePadding]::Pss)) { throw 'The game manifest signature is invalid.' }
} finally { $rsa.Dispose() }

$release = [Text.Encoding]::UTF8.GetString($payload) | ConvertFrom-Json
if ($release.schema -ne 1 -or $release.channel -cne 'stable' -or $release.number -notmatch '^\d+$' -or
    $release.number -lt 1 -or $release.notes.commit -cnotmatch '^[a-f0-9]{40}$' -or !$release.files) {
  throw 'Expected a signed stable game manifest.'
}
$tag = "game-stable-$($release.number)-$($release.notes.commit.Substring(0,12))"
$blocks = @{}
foreach ($file in $release.files) {
  foreach ($block in $file.blocks) {
    if ($block.sha256 -cnotmatch '^[a-f0-9]{64}$' -or $block.size -lt 1 -or $block.size -gt 4194304 -or
        $block.compressedSize -lt 1 -or $block.compressedSize -gt $block.size + 1024) {
      throw 'Invalid block in the signed game manifest.'
    }
    $name = "$($block.sha256)-$($block.compressedSize).br"
    $blocks[$name] = $block
  }
}
if (!$blocks.Count) { throw 'The signed game manifest has no blocks.' }

function Assert-Block([string]$Path, $Block) {
  if ((Get-Item -LiteralPath $Path).Length -ne $Block.compressedSize) { throw "Wrong block size at $Path." }
  $inputStream = [IO.File]::OpenRead($Path)
  $decoder = [IO.Compression.BrotliStream]::new($inputStream, [IO.Compression.CompressionMode]::Decompress)
  try {
    $bytes = [byte[]]::new($Block.size)
    $decoder.ReadExactly($bytes, 0, $bytes.Length)
    $sha = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)).ToLowerInvariant()
    if ($decoder.ReadByte() -ne -1 -or $sha -cne $Block.sha256) { throw "Wrong SHA-256 at $Path." }
  } finally { $decoder.Dispose(); $inputStream.Dispose() }
}

$added = 0
foreach ($name in $blocks.Keys) {
  $block = $blocks[$name]
  $target = Join-Path $Archive "blocks/$($block.sha256.Substring(0,2))/$name"
  if (Test-Path -LiteralPath $target -PathType Leaf) { Assert-Block $target $block; continue }

  $asset = "block-$($block.sha256).br"
  $source = if ($Published) { (New-TemporaryFile).FullName } else { Join-Path $Package $asset }
  try {
    if ($Published) {
      Invoke-WebRequest -Uri "https://github.com/Caetas123/game-the-last-teacher/releases/download/$tag/$asset" `
        -OutFile $source -TimeoutSec 60 -MaximumRetryCount 3
    }
    Assert-Block $source $block
    $null = New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force
    Copy-Item -LiteralPath $source -Destination $target
    $added++
  } finally { if ($Published) { Remove-Item -LiteralPath $source } }
}

if ($Push -and $added) {
  git -C $Archive add -- blocks
  if ($LASTEXITCODE) { throw 'Could not stage the verified game blocks.' }
  git -C $Archive -c 'user.name=github-actions[bot]' -c 'user.email=41898282+github-actions[bot]@users.noreply.github.com' `
    commit -m "chore: arquivar blocos do jogo $tag"
  if ($LASTEXITCODE) { throw 'Could not commit the verified game blocks.' }
  git -C $Archive push origin "HEAD:refs/heads/$ArchiveBranch"
  if ($LASTEXITCODE) { throw 'The archive push failed. The game release has not been published.' }
}
Write-Host "$tag verified in the archive: $($blocks.Count) blocks, $added newly added."
