using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LanguageManager : MonoBehaviour
{
    public static LanguageManager Instance;

    public enum Language { Portuguese, English }

    private const string CHAVE_IDIOMA = "IdiomaSelecionado";

    public Language CurrentLanguage = Language.Portuguese;

    public static event Action OnLanguageChanged;

    private Dictionary<string, string> pt;
    private Dictionary<string, string> en;

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        // DontDestroyOnLoad exige um objeto na raiz da hierarquia.
        transform.SetParent(null, true);
        DontDestroyOnLoad(gameObject);

        SetupDictionaries();
        CarregarIdioma();
        SceneManager.sceneLoaded += ReaplicarIdiomaNaCena;
        OnLanguageChanged?.Invoke();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= ReaplicarIdiomaNaCena;
            Instance = null;
        }
    }

    private void ReaplicarIdiomaNaCena(Scene cena, LoadSceneMode modo)
    {
        if (Instance != this)
            return;

        // Cada cena possui seus proprios textos e alguns prefabs tem valores
        // serializados diferentes. O idioma salvo e reaplicado depois que a
        // cena termina de carregar, garantindo consistencia no jogo inteiro.
        CarregarIdioma();
        OnLanguageChanged?.Invoke();
    }

    private void CarregarIdioma()
    {
        int salvo = PlayerPrefs.GetInt(CHAVE_IDIOMA, 0);
        CurrentLanguage = salvo == 1 ? Language.English : Language.Portuguese;
    }

    private void SalvarIdioma()
    {
        PlayerPrefs.SetInt(CHAVE_IDIOMA, CurrentLanguage == Language.English ? 1 : 0);
        PlayerPrefs.Save();
    }

    public string GetText(string key)
    {
        var dict = CurrentLanguage == Language.Portuguese ? pt : en;
        return dict.ContainsKey(key) ? dict[key] : key;
    }

    public void ToggleLanguage()
    {
        CurrentLanguage = CurrentLanguage == Language.Portuguese
            ? Language.English
            : Language.Portuguese;
        SalvarIdioma();
        OnLanguageChanged?.Invoke();
    }

    public void SetLanguage(Language idioma)
    {
        if (CurrentLanguage == idioma) return;
        CurrentLanguage = idioma;
        SalvarIdioma();
        OnLanguageChanged?.Invoke();
    }

    void SetupDictionaries()
    {
        pt = new Dictionary<string, string>()
        {
            // ── Menu principal ────────────────────────────────────────────
            { "MENU_GAME_MODE", "COMEÇAR" },
            { "MENU_CREDITS",   "CRÉDITOS" },
            { "MENU_EXIT",      "SAIR" },
            { "CONF_OP",        "CONFIGURAR" },

            // ── Confirmacao de saída ──────────────────────────────────────
            { "EXIT_CONFIRM", "Deseja realmente sair?" },
            { "EXIT_YES",     "SIM" },
            { "EXIT_NO",      "NÃO" },

            // ── Configuracoes ─────────────────────────────────────────────
            { "SETTINGS_TITLE",    "CONFIGURAÇÕES" },
            { "SETTINGS_AUDIO",    "ÁUDIO" },
            { "SETTINGS_VIDEO",    "VÍDEO" },
            { "SETTINGS_CONTROLS", "CONTROLE" },
            { "SETTINGS_BACK",     "VOLTAR" },

            // ── Áudio ─────────────────────────────────────────────────────
            { "AUDIO_MASTER", "Volume Geral" },
            { "AUDIO_MUSIC",  "Volume Música" },
            { "AUDIO_SFX",    "Volume Efeitos" },
            { "AUDIO_MUTE",   "Sem Áudio" },

            // ── Vídeo ─────────────────────────────────────────────────────
            { "VIDEO_RESOLUTION", "Resolução" },
            { "VIDEO_MODE",       "Modo de Tela" },
            { "VIDEO_APPLY",      "Aplicar" },
            { "VIDEO_RESTORE",    "Restaurar" },
            { "HZ",               "Taxa de Atualização (Hz):" },
            { "VIDEO_RECOMENDADO",   "(Recomendado)" },
            { "VIDEO_TELA_CHEIA",    "Tela cheia" },
            { "VIDEO_JANELA_SEM_BORDA", "Janela sem borda" },
            { "VIDEO_JANELA",        "Janela" },

            // ── Jogadores ─────────────────────────────────────────────────
            { "PLAYER1",  "Jogador 1" },
            { "PLAYER2",  "Jogador 2" },
            { "PLAYERS",  "JOGADORES" },

            // ── Controles (botões de tecla) ───────────────────────────────
            { "BTN_DIREITA",  "DIREITA" },
            { "BTN_ESQUERDA", "ESQUERDA" },
            { "BTN_PULO",     "PULAR" },
            { "BTN_ATAQUE",   "ATAQUE" },
            { "BTN_ESPECIAL", "ESPECIAL" },
            { "BTN_ULTIMATE", "ULTIMATE" },
            { "BTN_DEFESA",   "DEFESA" },

            // ── Controles (avisos de remapeamento) ────────────────────────
            { "CTRL_CANCELADO",  "Cancelado!" },
            { "CTRL_PROIBIDA",   "Tecla não permitida!" },
            { "CTRL_EM_USO",     "Tecla já está em uso!" },
            { "CTRL_SALVA",      "Tecla salva!" },
            { "CTRL_PRESSIONE",  "Pressione uma tecla" },
            { "CTRL_RESTAURADO", "Controles restaurados!" },

            // ── Modo de jogo ──────────────────────────────────────────────
            { "MODE_TITLE",   "MODO DE JOGO" },
            { "MODE_PVP",     "Jogador vs Jogador" },
            { "MODE_CPU",     "Jogador vs CPU" },
            { "MODE_CPU_CPU", "CPU vs CPU" },

            // ── Selecao de personagem ─────────────────────────────────────
            { "SELECT_PLAYER",    "SELECIONAR PLAYER" },
            { "SELECT_PRESS_ENTER", "PRESSIONE ENTER PARA CONTINUAR" },
            { "SELECT_CHOOSE_BOTH", "SELECIONE UM PERSONAGEM PARA CADA JOGADOR" },
            { "BOT_OPTIONS_HINT", "ESCOLHA O ESTILO E A DIFICULDADE DO SEU BOT." },
            { "SELECT_DIFFICULTY_BOT", "DIFICULDADE (BOT)" },
            { "SELECT_STYLE_BOT", "ESTILO DO BOT" },
            { "SELECT_CONFIRM", "CONFIRMAR" },
            { "SELECT_BACK", "VOLTAR" },
            { "SELECT_DETAILS", "DETALHES" },
            { "SELECT_NAVIGATE", "NAVEGAR" },
            { "START_GAME",       "INICIAR" },
            { "BTN_SALVAR",       "SALVAR" },
            { "BTN_DESELECIONAR", "DESELECIONAR" },
            { "AVISO_DESCP1",     "Tecla Deselecionar: X" },
            { "AVISO_DESCP2",     "Tecla Deselecionar: M" },
            { "RANDOM_CHARACTER", "ALEATÓRIO" },

            // ── Informações do personagem ───────────────────────────────
            { "CHAR_INFO",           "INFORMAÇÕES DO PERSONAGEM" },
            { "CHAR_INFO_CLOSE",     "FECHAR" },
            { "CHAR_INFO_HINT",      "Passe pelos ataques para ver os frames em ação" },
            { "CHAR_COMBAT_ANIMATION", "ANIMAÇÃO DE COMBATE" },
            { "CHAR_SELECT_ACTION",  "Selecione uma ação para ver os frames da animação." },
            { "CHAR_ATTACK",         "ATAQUE" },
            { "CHAR_SPECIAL",        "ESPECIAL" },
            { "CHAR_ULTIMATE",       "ULTIMATE" },
            { "CHAR_DEFENSE",        "DEFESA" },
            { "CHAR_STATS",          "ATRIBUTOS" },
            { "CHAR_STAT_FORCE",     "Força" },
            { "CHAR_STAT_ENERGY",    "Energia" },
            { "CHAR_DAMAGE",         "Dano" },
            { "CHAR_RANGE",          "Alcance" },
            { "CHAR_COST",           "Custo" },
            { "CHAR_SPEED",          "Velocidade" },
            { "CHAR_JUMP",           "Força do pulo" },
            { "CHAR_ENERGY",         "Recarga de energia" },
            { "CHAR_BLOCK",          "Bloqueio" },
            { "CHAR_STYLE",          "Estilo" },
            { "CHAR_MELEE_DESC",     "Golpe direto de curta distância." },
            { "CHAR_SPECIAL_DESC",   "Habilidade especial com efeito único." },
            { "CHAR_CARRIERO_SPECIAL_DESC", "Sorteia Fogo, Lentidão ou Fraqueza. Acerte um ataque básico para aplicar ao rival por 8 s: Fogo queima; Lentidão reduz velocidade em 30%; Fraqueza reduz dano em 30%. Ou aperte Especial novamente para beber sem gastar energia: por 8 s, Fogo acelera a recarga de energia; Lentidão vira +30% de velocidade; Fraqueza vira +30% de dano." },
            { "CHAR_CARRIERO_ULTIMATE_DESC", "Arremessa três frascos: Fogo, Lentidão e Fraqueza. Acerto direto causa dano e aplica o efeito por 12 s; perto da queda, apenas o efeito." },
            { "CHAR_ULTIMATE_DESC",  "Golpe máximo para virar a luta." },
            { "CHAR_DEFENSE_DESC",   "Reduz o dano recebido enquanto estiver ativa." },
            { "CHAR_BURNING_SWORD_DESC", "Espada em chamas: ativa queimação nos golpes." },
            { "CHAR_CRACK_DESC",     "Controle de área: salto + rachadura no chão." },
            { "CHAR_LAVA_DESC",      "Espada cravada: lava no ponto de impacto." },
            { "CHAR_RAY_DESC",       "Raio concentrado com impacto e recuo." },
            { "CHAR_PALETTE_DESC",   "Paleta acompanha o rival e derrama tinta por 30 segundos." },
            { "CHAR_SPEND",           "Gasto" },
            { "CHAR_USAGE",           "Uso" },
            { "CHAR_SPEND_FULL_BAR",  "Barra cheia" },
            { "CHAR_SPEND_EMPTY_ALL", "Zera tudo" },
            { "CHAR_SPEND_FIXED",     "Gasto fixo" },
            { "CHAR_SPEND_GRADUAL",   "Gasto gradual" },
            { "CHAR_USAGE_FULL_BAR",  "Barra cheia" },
            { "CHAR_USAGE_FIXED",     "Gasto fixo" },
            { "CHAR_AREA_CONTROL",   "Controle de área" },
            { "CHAR_MOBILE",         "Agressivo e móvel" },
            { "CHAR_BALANCED",        "Equilibrado" },
            { "CHAR_PRESS_INFO",      "INFO" },

            // ── Avisos de selecao ─────────────────────────────────────────
            { "AVISO_SELECIONE_AMBOS", "Selecione um personagem para cada jogador antes de iniciar!" },
            { "AVISO_SELECIONE_P1",    "Selecione um personagem para o Jogador 1 antes de iniciar!" },
            { "AVISO_SELECIONE_CPU",   "Selecione o personagem da CPU antes de iniciar!" },
            { "AVISO_SELECIONE_BOTS",  "Selecione personagens para os bots antes de iniciar!" },

            // ── Configuracao de IA ────────────────────────────────────────
            { "TXT_DIFICUL",           "DIFICULDADE" },
            { "TXT_ESTILO",            "ESTILO" },
            { "IA_ESTILO",             "Estilo" },
            { "IA_ESTILO_AGRESSIVO",   "AGRESSIVO" },
            { "IA_ESTILO_EQUILIBRADO", "EQUILIBRADO" },
            { "IA_ESTILO_DEFENSIVO",   "DEFENSIVO" },
            { "IA_DIFICIL",            "Dificuldade" },
            { "IA_DIFIC_FACIL",        "FÁCIL" },
            { "IA_DIFIC_MEDIO",        "MÉDIO" },
            { "IA_DIFIC_DIFICIL",      "DIFÍCIL" },

            // ── Arena ─────────────────────────────────────────────────────
            { "ARENA_TITLE",          "ARENA DO JOGO" },
            { "ARENA_1",              "Quadra da Escola" },
            { "ARENA_2",              "Sala de Aula" },
            { "ARENA_3",              "Corredor da Escola" },
            { "ARENA_4",              "Entrada do Pátio" },
            { "ARENA_SELECIONE_AVISO","Selecione uma arena" },

            // ── Tempo e rounds ────────────────────────────────────────────
            { "TIME_30",       "30 SEGUNDOS" },
            { "TIME_60",       "60 SEGUNDOS" },
            { "TIME_90",       "90 SEGUNDOS" },
            { "TIME_INFINITE", "INFINITO" },
            { "TIME_LABEL",    "TEMPO" },

            { "ROUNDS_LABEL", "ROUNDS" },
            { "ROUNDS_1",     "1 Round" },
            { "ROUNDS_3",     "Melhor de 3" },
            { "ROUNDS_5",     "Melhor de 5" },

            // ── Pausa ─────────────────────────────────────────────────────
            { "PAUSE_TITLE",     "MENU DE JOGO" },
            { "PAUSE_CONT",      "CONTINUAR" },
            { "PAUSE_REBOOT",    "REINICIAR" },
            { "PAUSE_SELECTION", "SELECIONAR PLAYER" },
            { "PAUSE_EXIT",      "SAIR" },
            { "PAUSE_WIN",       "VENCEU!" },

            // ── Fim de partida ────────────────────────────────────────────
            { "FIM_EXIT",       "SAIR" },
            { "FIM_REBOOT",     "REINICIAR" },
            { "FIM_EMPATE",     "EMPATE!" },
            { "FIM_VITORIA",    "VITÓRIA!" },

            // ── Round Win ─────────────────────────────────────────────────
            { "ROUND_LABEL",    "Rodada" },
            { "ROUND_WIN",      "ganhou" },
            { "ROUND_VENCEDOR", "VENCEDOR" },
            { "ROUND_DRAW",     "Empate" },
            { "ROUND_WON_TITLE", "VENCEU A RODADA" },
            { "ROUND_DRAW_TITLE", "RODADA EMPATADA" },
            { "HUD_MOVE", "MOVER" },
            { "HUD_DEFEND", "DEFENDER" },
            { "HUD_ATTACK", "ATAQUE" },
            { "HUD_SPECIAL", "ESPECIAL" },
            { "HUD_ULTIMATE", "ULTIMATE" },

            // ── Créditos ──────────────────────────────────────────────────
            { "CREDITOS_DEV", "DESENVOLVEDORES" },
            { "CREDITOS_DIS", "DESIGNER" },
            { "CREDITOS_CON", "CONCEITOS" },
            { "CREDITOS_QA", "CONTROLE DE QUALIDADE" },
        };

        en = new Dictionary<string, string>()
        {
            // ── Menu principal ────────────────────────────────────────────
            { "MENU_GAME_MODE", "PLAY" },
            { "MENU_CREDITS",   "CREDITS" },
            { "MENU_EXIT",      "EXIT" },
            { "CONF_OP",        "OPTIONS" },

            // ── Confirmacao de saída ──────────────────────────────────────
            { "EXIT_CONFIRM", "Do you really want to exit?" },
            { "EXIT_YES",     "YES" },
            { "EXIT_NO",      "NO" },

            // ── Configuracoes ─────────────────────────────────────────────
            { "SETTINGS_TITLE",    "SETTINGS" },
            { "SETTINGS_AUDIO",    "AUDIO" },
            { "SETTINGS_VIDEO",    "VIDEO" },
            { "SETTINGS_CONTROLS", "CONTROLS" },
            { "SETTINGS_BACK",     "BACK" },

            // ── Áudio ─────────────────────────────────────────────────────
            { "AUDIO_MASTER", "Master Volume" },
            { "AUDIO_MUSIC",  "Music Volume" },
            { "AUDIO_SFX",    "SFX Volume" },
            { "AUDIO_MUTE",   "Mute" },

            // ── Vídeo ─────────────────────────────────────────────────────
            { "VIDEO_RESOLUTION", "Resolution" },
            { "VIDEO_MODE",       "Screen Mode" },
            { "VIDEO_APPLY",      "Apply" },
            { "VIDEO_RESTORE",    "Restore" },
            { "HZ",               "Refresh Rate (Hz):" },
            { "VIDEO_RECOMENDADO",   "(Recommended)" },
            { "VIDEO_TELA_CHEIA",    "Fullscreen" },
            { "VIDEO_JANELA_SEM_BORDA", "Borderless Window" },
            { "VIDEO_JANELA",        "Window" },

            // ── Jogadores ─────────────────────────────────────────────────
            { "PLAYER1",  "Player 1" },
            { "PLAYER2",  "Player 2" },
            { "PLAYERS",  "PLAYERS" },

            // ── Controles (botões de tecla) ───────────────────────────────
            { "BTN_DIREITA",  "RIGHT" },
            { "BTN_ESQUERDA", "LEFT" },
            { "BTN_PULO",     "JUMP" },
            { "BTN_ATAQUE",   "ATTACK" },
            { "BTN_ESPECIAL", "SPECIAL" },
            { "BTN_ULTIMATE", "ULTIMATE" },
            { "BTN_DEFESA",   "DEFENSE" },

            // ── Controles (avisos de remapeamento) ────────────────────────
            { "CTRL_CANCELADO",  "Cancelled!" },
            { "CTRL_PROIBIDA",   "Key not allowed!" },
            { "CTRL_EM_USO",     "Key already in use!" },
            { "CTRL_SALVA",      "Key saved!" },
            { "CTRL_PRESSIONE",  "Press a key" },
            { "CTRL_RESTAURADO", "Controls restored!" },

            // ── Modo de jogo ──────────────────────────────────────────────
            { "MODE_TITLE",   "GAME MODE" },
            { "MODE_PVP",     "Player vs Player" },
            { "MODE_CPU",     "Player vs CPU" },
            { "MODE_CPU_CPU", "CPU vs CPU" },

            // ── Selecao de personagem ─────────────────────────────────────
            { "SELECT_PLAYER",    "PLAYER SELECT" },
            { "SELECT_PRESS_ENTER", "PRESS ENTER TO CONTINUE" },
            { "SELECT_CHOOSE_BOTH", "SELECT A CHARACTER FOR EACH PLAYER" },
            { "BOT_OPTIONS_HINT", "CHOOSE YOUR BOT'S STYLE AND DIFFICULTY." },
            { "SELECT_DIFFICULTY_BOT", "DIFFICULTY (BOT)" },
            { "SELECT_STYLE_BOT", "BOT STYLE" },
            { "SELECT_CONFIRM", "CONFIRM" },
            { "SELECT_BACK", "BACK" },
            { "SELECT_DETAILS", "DETAILS" },
            { "SELECT_NAVIGATE", "NAVIGATE" },
            { "START_GAME",       "START" },
            { "BTN_SALVAR",       "SAVE" },
            { "BTN_DESELECIONAR", "DESELECT" },
            { "AVISO_DESCP1",     "Deselect Key: X" },
            { "AVISO_DESCP2",     "Deselect Key: M" },
            { "RANDOM_CHARACTER", "RANDOM" },

            // ── Character information ───────────────────────────────────
            { "CHAR_INFO",           "CHARACTER INFORMATION" },
            { "CHAR_INFO_CLOSE",     "CLOSE" },
            { "CHAR_INFO_HINT",      "Move through the attacks to see the frames in action" },
            { "CHAR_COMBAT_ANIMATION", "COMBAT ANIMATION" },
            { "CHAR_SELECT_ACTION",  "Select an action to view the animation frames." },
            { "CHAR_ATTACK",         "ATTACK" },
            { "CHAR_SPECIAL",        "SPECIAL" },
            { "CHAR_ULTIMATE",       "ULTIMATE" },
            { "CHAR_DEFENSE",        "DEFENSE" },
            { "CHAR_STATS",          "ATTRIBUTES" },
            { "CHAR_STAT_FORCE",     "Strength" },
            { "CHAR_STAT_ENERGY",    "Energy" },
            { "CHAR_DAMAGE",         "Damage" },
            { "CHAR_RANGE",          "Range" },
            { "CHAR_COST",           "Cost" },
            { "CHAR_SPEED",          "Speed" },
            { "CHAR_JUMP",           "Jump force" },
            { "CHAR_ENERGY",         "Energy recharge" },
            { "CHAR_BLOCK",          "Block" },
            { "CHAR_STYLE",          "Style" },
            { "CHAR_MELEE_DESC",     "A direct short-range strike." },
            { "CHAR_SPECIAL_DESC",   "A special ability with a unique effect." },
            { "CHAR_CARRIERO_SPECIAL_DESC", "Rolls Fire, Slowness or Weakness. Land a basic attack to apply it to the opponent for 8 s: Fire burns; Slowness cuts movement speed by 30%; Weakness cuts attack damage by 30%. Or press Special again to drink at no extra energy cost: for 8 s, Fire boosts energy recovery; Slowness becomes +30% speed; Weakness becomes +30% attack damage." },
            { "CHAR_CARRIERO_ULTIMATE_DESC", "Throws three flasks: Fire, Slowness and Weakness. A direct hit deals damage and applies its effect for 12 s; landing nearby applies only the effect." },
            { "CHAR_ULTIMATE_DESC",  "A finishing move that can turn the fight." },
            { "CHAR_DEFENSE_DESC",   "Reduces received damage while active." },
            { "CHAR_BURNING_SWORD_DESC", "Flaming sword: applies burn with attacks." },
            { "CHAR_CRACK_DESC",     "Area control: jump and crack the ground." },
            { "CHAR_LAVA_DESC",      "Embedded sword: lava at the impact point." },
            { "CHAR_RAY_DESC",       "Focused beam with impact and recoil." },
            { "CHAR_PALETTE_DESC",   "A palette follows the opponent and drops paint for 30 seconds." },
            { "CHAR_SPEND",           "Spend" },
            { "CHAR_USAGE",           "Use" },
            { "CHAR_SPEND_FULL_BAR",  "Full bar" },
            { "CHAR_SPEND_EMPTY_ALL", "Empties all" },
            { "CHAR_SPEND_FIXED",     "Fixed cost" },
            { "CHAR_SPEND_GRADUAL",   "Gradual cost" },
            { "CHAR_USAGE_FULL_BAR",  "Full bar" },
            { "CHAR_USAGE_FIXED",     "Fixed cost" },
            { "CHAR_AREA_CONTROL",   "Area control" },
            { "CHAR_MOBILE",         "Aggressive and mobile" },
            { "CHAR_BALANCED",        "Balanced" },
            { "CHAR_PRESS_INFO",      "INFO" },

            // ── Avisos de selecao ─────────────────────────────────────────
            { "AVISO_SELECIONE_AMBOS", "Select a character for each player before starting!" },
            { "AVISO_SELECIONE_P1",    "Select a character for Player 1 before starting!" },
            { "AVISO_SELECIONE_CPU",   "Select the CPU character before starting!" },
            { "AVISO_SELECIONE_BOTS",  "Select characters for the bots before starting!" },

            // ── Configuracao de IA ────────────────────────────────────────
            { "TXT_DIFICUL",           "DIFFICULTY" },
            { "TXT_ESTILO",            "STYLE" },
            { "IA_ESTILO",             "Style" },
            { "IA_ESTILO_AGRESSIVO",   "AGGRESSIVE" },
            { "IA_ESTILO_EQUILIBRADO", "BALANCED" },
            { "IA_ESTILO_DEFENSIVO",   "DEFENSIVE" },
            { "IA_DIFICIL",            "Difficulty" },
            { "IA_DIFIC_FACIL",        "EASY" },
            { "IA_DIFIC_MEDIO",        "MEDIUM" },
            { "IA_DIFIC_DIFICIL",      "HARD" },

            // ── Arena ─────────────────────────────────────────────────────
            { "ARENA_TITLE",           "GAME ARENA" },
            { "ARENA_1",               "School Court" },
            { "ARENA_2",               "The Classroom" },
            { "ARENA_3",               "School Hallway" },
            { "ARENA_4",               "Courtyard Entrance" },
            { "ARENA_SELECIONE_AVISO", "Select an arena" },

            // ── Tempo e rounds ────────────────────────────────────────────
            { "TIME_30",       "30 SECONDS" },
            { "TIME_60",       "60 SECONDS" },
            { "TIME_90",       "90 SECONDS" },
            { "TIME_INFINITE", "INFINITY" },
            { "TIME_LABEL",    "TIME" },

            { "ROUNDS_LABEL", "ROUNDS" },
            { "ROUNDS_1",     "1 Round" },
            { "ROUNDS_3",     "Best of 3" },
            { "ROUNDS_5",     "Best of 5" },

            // ── Pausa ─────────────────────────────────────────────────────
            { "PAUSE_TITLE",     "GAME MENU" },
            { "PAUSE_CONT",      "CONTINUE" },
            { "PAUSE_REBOOT",    "RESTART" },
            { "PAUSE_SELECTION", "PLAYER SELECT" },
            { "PAUSE_EXIT",      "EXIT" },
            { "PAUSE_WIN",       "WINS!" },

            // ── Fim de partida ────────────────────────────────────────────
            { "FIM_EXIT",       "EXIT" },
            { "FIM_REBOOT",     "RESTART" },
            { "FIM_EMPATE",     "DRAW!" },
            { "FIM_VITORIA",    "VICTORY!" },

            // ── Round Win ─────────────────────────────────────────────────
            { "ROUND_LABEL",    "Round" },
            { "ROUND_WIN",      "won" },
            { "ROUND_VENCEDOR", "WINNER" },
            { "ROUND_DRAW",     "Draw" },
            { "ROUND_WON_TITLE", "WON ROUND" },
            { "ROUND_DRAW_TITLE", "ROUND DRAW" },
            { "HUD_MOVE", "MOVE" },
            { "HUD_DEFEND", "DEFEND" },
            { "HUD_ATTACK", "ATTACK" },
            { "HUD_SPECIAL", "SPECIAL" },
            { "HUD_ULTIMATE", "ULTIMATE" },

            // ── Créditos ──────────────────────────────────────────────────
            { "CREDITOS_DEV", "DEVELOPERS" },
            { "CREDITOS_DIS", "DESIGNER" },
            { "CREDITOS_CON", "CONCEPTS" },
            { "CREDITOS_QA", "QUALITY ASSURANCE" },
        };
    }
}
