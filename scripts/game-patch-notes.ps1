function Get-GamePatchNotes {
  param([string[]]$ChangedPaths)

  $remaining = @($ChangedPaths -match '^(Assets|Packages|ProjectSettings)/' |
    ForEach-Object { $_ -replace '\.meta$' } | Sort-Object -Unique)
  $notes = [ordered]@{ 'pt-BR' = @(); en = @() }
  if (-not $remaining.Count) {
    $notes['pt-BR'] = @('Esta publicação mantém a versão do jogo.')
    $notes.en = @('This release keeps the existing game version.')
    return $notes
  }

  $fighters = @(foreach ($fighter in 'Diego', 'Jamanta', 'Renata', 'Carriero') {
    $pattern = '^(?:Assets/(?:Personagens/(?:AnimacoesObjeto/)?|Resources/AnimacoesObjeto/|Sprites/Player_){0}(?:/|$)|Assets/Scripts/[^/]*{0}[^/]*\.cs$)' -f $fighter
    if ($remaining -match $pattern) {
      $remaining = @($remaining -notmatch $pattern)
      $fighter
    }
  })
  if ($fighters.Count) {
    $names = $fighters -join ', '
    $notes['pt-BR'] += "Atualizações para $names."
    $notes.en += "Fighter updates for $names."
  }

  $areas = @(
    @{
      Path = '^Assets/(Scenes/cena1\.unity|Sprites/arena1[^/]*)$'
      Portuguese = 'A arena Quadra da Escola recebeu ajustes.'
      English = 'The School Court arena received updates.'
    }
    @{
      Path = '^Assets/(Scenes/cena2\.unity|Sprites/arena2[^/]*)$'
      Portuguese = 'A arena Sala de Aula recebeu ajustes.'
      English = 'The Classroom arena received updates.'
    }
    @{
      Path = '^Assets/(Scenes/cenaCorredor\.unity|Sprites/arena_corredor[^/]*)$'
      Portuguese = 'A arena Corredor da Escola recebeu ajustes.'
      English = 'The School Hallway arena received updates.'
    }
    @{
      Path = '^Assets/(Scenes/cenaPatio\.unity|Sprites/arena_patio[^/]*)$'
      Portuguese = 'A arena Entrada do Pátio recebeu ajustes.'
      English = 'The Courtyard Entrance arena received updates.'
    }
    @{
      Path = '^Assets/(Scenes/SelecaoPlayer\.unity$|Scripts/[^/]*(SelecaoPlayer|InfoPersonagem)[^/]*\.cs$|Sprites/SelecaoPlayer(?:/|$))'
      Portuguese = 'A tela de seleção de personagens recebeu ajustes.'
      English = 'The character selection screen received updates.'
    }
    @{
      Path = '^Assets/(Scenes/SelecaoArena\.unity|Scripts/TelaSelecaoArena\.cs|Sprites/SelecArena\.[^/]+)$'
      Portuguese = 'A tela de seleção de arenas recebeu ajustes.'
      English = 'The arena selection screen received updates.'
    }
    @{
      Path = '^Assets/(Scenes/(TelaInicial|ModoJogador)\.unity|Scripts/Tela(Inicial|ModoJogador)\.cs|Sprites/(TelaInicial|ModoJogo)\.[^/]+)$'
      Portuguese = 'Os menus iniciais do jogo receberam ajustes.'
      English = 'The opening menus received updates.'
    }
    @{
      Path = '^Assets/Scripts/(AIControllerLuta|MemoriaCombateIA)\.cs$'
      Portuguese = 'O comportamento dos lutadores controlados pela CPU recebeu ajustes.'
      English = 'The behavior of CPU-controlled fighters received updates.'
    }
    @{
      Path = '^Assets/((Resources|Sprites)/Interativos(?:/|$)|Scripts/ObjetoInterativoLuta\.cs$)'
      Portuguese = 'Os objetos interativos das arenas receberam ajustes.'
      English = 'Interactive objects in the arenas received updates.'
    }
    @{
      Path = '^Assets/(Personagens(?:/|$)|Scripts/(GameManagerLuta|LutadorController2D|DadosPersonagem)\.cs$)'
      Portuguese = 'Os lutadores ou o funcionamento das lutas receberam ajustes.'
      English = 'The fighters or combat systems received updates.'
    }
    @{
      Path = '^Assets/(Resources/(HUD|RoundWin)(?:/|$)|Sprites/(hud_[^/]*|round_[^/]*|barra_P[12][^/]*|Winner_EN[^/]*|Vencedor_PT[^/]*|Draw_EN[^/]*|Empate_PT[^/]*))'
      Portuguese = 'Os indicadores que aparecem durante ou no fim da luta receberam ajustes.'
      English = 'The indicators shown during or at the end of a fight received updates.'
    }
    @{
      Path = '^Assets/Trilha Sonora(?:/|$)'
      Portuguese = 'A trilha sonora recebeu ajustes.'
      English = 'The soundtrack received updates.'
    }
    @{
      Path = '^Assets/(efeitos_sonoros|Audio)(?:/|$)|^Assets/(Scripts/(SonsBotoesUI|SomBotaoUI|ConfiguracaoSonsBotoes)\.cs|Resources/ConfiguracaoSonsBotoes\.asset)$'
      Portuguese = 'Os efeitos sonoros receberam ajustes.'
      English = 'Sound effects received updates.'
    }
    @{
      Path = '^Assets/Scripts/AudioManager\.cs$|^ProjectSettings/AudioManager\.asset$'
      Portuguese = 'O áudio do jogo recebeu ajustes.'
      English = 'Game audio received updates.'
    }
    @{
      Path = '^Assets/Scripts/(LanguageButton|LanguageManager|LocalizedText|LocalizedImage)\.cs$'
      Portuguese = 'A tradução da interface recebeu ajustes.'
      English = 'The interface translation received updates.'
    }
    @{
      Path = '^Assets/(Prefabs/PainelConfiguracoes\.prefab|Scripts/(ControleManager|ConfiguracoesManager|PainelConfiguracoesUI|UIConfiguracoesVideo|VideosSettingsManager|FPSManager)\.cs)$|^ProjectSettings/(InputManager|QualitySettings|GraphicsSettings)\.asset$'
      Portuguese = 'Os controles ou as configurações do jogo receberam ajustes.'
      English = 'Game controls or settings received updates.'
    }
    @{
      Path = '^Assets/(Images|Sprites|Fonts|Press_Start_2P|TextMesh Pro|Thaleah_PixelFont)(?:/|$)'
      Portuguese = 'Elementos visuais do jogo receberam ajustes.'
      English = 'Visual elements in the game received updates.'
    }
    @{
      Path = '^(Assets/Editor|ProjectSettings|Packages)(?:/|$)'
      Portuguese = 'A configuração técnica do jogo para Windows recebeu ajustes.'
      English = 'Technical settings for the Windows version received updates.'
    }
  )

  foreach ($area in $areas) {
    if ($remaining -match $area.Path) {
      $notes['pt-BR'] += $area.Portuguese
      $notes.en += $area.English
      $remaining = @($remaining -notmatch $area.Path)
    }
  }
  if (-not $notes.en.Count) {
    $notes['pt-BR'] = @('Arquivos do jogo receberam ajustes.')
    $notes.en = @('Game files received updates.')
  }
  return $notes
}
