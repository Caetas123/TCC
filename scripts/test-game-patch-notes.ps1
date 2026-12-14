$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'game-patch-notes.ps1')

$paths = @(
  'Assets/Personagens/Diego/Sprites/Basic Attack/diegão_attack_1.png',
  'Assets/Personagens/Diego/Sprites/Basic Attack/diegão_attack_1.png.meta',
  'Assets/Resources/AnimacoesObjeto/Renata/renata_objeto_01.png',
  'Assets/Scenes/cenaPatio.unity',
  'Assets/Sprites/arena_patio.png',
  'Assets/Scripts/TelaSelecaoPlayerLayout.cs',
  'Assets/Scripts/AIControllerLuta.cs',
  'Assets/Trilha Sonora/Nova Música.wav',
  'README.md'
)
$notes = Get-GamePatchNotes -ChangedPaths $paths
$expectedPortuguese = @(
  'Atualizações para Diego, Renata.',
  'A arena Entrada do Pátio recebeu ajustes.',
  'A tela de seleção de personagens recebeu ajustes.',
  'O comportamento dos lutadores controlados pela CPU recebeu ajustes.',
  'A trilha sonora recebeu ajustes.'
)
$expectedEnglish = @(
  'Fighter updates for Diego, Renata.',
  'The Courtyard Entrance arena received updates.',
  'The character selection screen received updates.',
  'The behavior of CPU-controlled fighters received updates.',
  'The soundtrack received updates.'
)
if (($notes['pt-BR'] -join '|') -cne ($expectedPortuguese -join '|') -or
    ($notes.en -join '|') -cne ($expectedEnglish -join '|')) {
  throw "Expected matched, deduplicated notes in both languages. Received: $($notes | ConvertTo-Json -Compress)"
}

$singleFighter = Get-GamePatchNotes -ChangedPaths 'Assets/Scripts/FrascoUltimateCarriero.cs'
if ($singleFighter.en.Count -ne 1 -or $singleFighter.en[0] -cne 'Fighter updates for Carriero.') {
  throw 'A single character change must produce one note naming that character.'
}

$unchanged = Get-GamePatchNotes -ChangedPaths @('README.md', 'patch-notes/current.json')
if ($unchanged.en.Count -ne 1 -or $unchanged.en[0] -cne 'This release keeps the existing game version.') {
  throw 'Documentation-only changes must be identified as using the existing game version.'
}

$unmatched = Get-GamePatchNotes -ChangedPaths @('Assets/Resources/SomeNewGameAsset.asset')
if ($unmatched.en.Count -ne 1 -or $unmatched.en[0] -cne 'Game files received updates.' -or
    $unmatched['pt-BR'].Count -ne 1) {
  throw 'An unrecognized Unity asset path must still have bilingual notes.'
}
$classroom = Get-GamePatchNotes -ChangedPaths 'Assets/Scenes/cena2.unity'
if ($classroom['pt-BR'].Count -ne 1 -or $classroom.en.Count -ne 1 -or
    $classroom['pt-BR'][0] -cne 'A arena Sala de Aula recebeu ajustes.' -or
    $classroom.en[0] -cne 'The Classroom arena received updates.') {
    throw 'The classroom change must have one note in each language.'
}
Write-Host 'PASS isolated workflow check for classroom notes.'
Write-Host 'Game patch notes tests passed.'
