using UnityEngine;

/// <summary>
/// IA de luta com máquina de estados comportamental.
/// Lê perfil (Agressivo/Equilibrado/Defensivo) e dificuldade (Fácil/Médio/Difícil)
/// do PlayerPrefs salvos na tela de seleção — com padrão Equilibrado + Fácil.
///
/// ── Arquitetura (importante) ──────────────────────────────────────────────
/// O loop é dividido em camadas com frequências diferentes, que é o padrão usado
/// em jogos de luta comerciais:
///
///   PENSAR (baixa frequência, ~tempo de reação): escolhe QUAL estado
///     comportamental adotar (pressionar, recuar, defender...). Roda no ciclo
///     de decisão porque trocar de plano toda hora gera indecisão/tremelique.
///
///   MOVER (todo frame): traduz o estado atual em direção de movimento, usando a
///     distância REAL do momento. Isso é o que faz a IA parecer atenta — se o
///     movimento só fosse recalculado no ciclo de decisão, ela andaria numa
///     direção congelada por até meio segundo, ultrapassando o oponente e só
///     percebendo depois. Era a principal causa da sensação de "IA burra".
///
///   BOTÕES (limitado por relógio de reação próprio): atacar, especial, defender,
///     pular. Assim o movimento responde na hora sem que os botões sejam
///     apertados 60x por segundo.
///
/// ── Filosofia de dificuldade ──────────────────────────────────────────────
/// Todos os níveis continuam buscando combate. A dificuldade ajusta:
///   • tempo de reação (o quanto ela demora pra responder)
///   • imprecisão (ataca fora de alcance, atrasa o bloqueio) — ou seja, ela ERRA
///     AGINDO MAL, não ficando parada. Ausência de ação parece bug; ação ruim
///     parece humano e é punível pelo jogador.
///   • leitura tática (punir aberturas, ler padrão, guardar energia)
///   • uso de recursos avançados (combo, finta, esquiva)
/// </summary>
public class AIControllerLuta : MonoBehaviour
{
    // ── Enums públicos ────────────────────────────────────────────────────
    // A ordem precisa acompanhar os valores gravados pela tela de seleção:
    // 0 = Agressivo, 1 = Equilibrado, 2 = Defensivo.
    public enum PerfilIA    { Agressivo = 0, Equilibrado = 1, Defensivo = 2 }
    public enum DificuldadeIA { Facil, Medio, Dificil }

    // ── Estados comportamentais internos ──────────────────────────────────
    private enum EstadoComportamento
    {
        Aproximar,      // avança para entrar no alcance
        Pressionar,     // está no alcance, ataca e mantém pressão
        Recuar,         // abre espaço deliberadamente
        Defender,       // bloqueia e espera abertura
        Flanquear,      // movimenta lateralmente para confundir
        Espacamento,    // joga o NEUTRO: fica logo fora do alcance do oponente,
                        // provocando o erro dele pra punir a recuperação
        Finalizar,      // oponente com pouca vida — vai tudo
        Recuperar       // própria vida baixa — mais cauteloso
    }

    // ── Referências ───────────────────────────────────────────────────────
    [Header("Referências")]
    public LutadorController2D lutador;
    public LutadorController2D oponente;

    [Header("Ativação")]
    public bool ativarAutomaticamentePeloModo = true;

    [Header("Perfil — sobrescrito pelo PlayerPrefs")]
    public PerfilIA    perfilIA    = PerfilIA.Equilibrado;
    public DificuldadeIA dificuldadeIA = DificuldadeIA.Facil;

    [SerializeField] private bool registrarDiagnostico;

    // ── Distâncias (derivadas do alcance REAL do personagem) ──────────────
    // Multiplicadores vêm do perfil; as distâncias finais são calculadas em
    // CalcularDistancias() a partir de dadosPersonagem.alcanceAtaque. Antes eram
    // valores fixos (2.2f) que não batiam com o alcance real (2.0f), criando uma
    // zona morta: entre 2.0 e 2.2 a IA parava de andar mas o ataque era bloqueado
    // pelo gate de alcance — ela ficava parada olhando pro oponente.
    private float multEngajamento;
    private float multSegura;
    private float pesoEspacamento;      // o quanto o perfil gosta de jogar o neutro
                                        // (Defensivo zoneia muito, Agressivo quase nada)

    private float distanciaEngajamento;   // começa a pressionar
    private float distanciaAtaque;        // alcance efetivo de ataque
    private float distanciaSegura;        // mantém ao recuar
    private bool  distanciasCalculadas = false;

    // ── Parâmetros derivados do perfil ────────────────────────────────────
    private float chanceAtaqueBase;
    private float chanceEspecialBase;
    private float chanceUltimateBase;
    private float chanceDefesaBase;
    private float chanceFintaBase;
    private float chanceComboBase;        // encadear ataque + especial
    private float chanceRecuoBase;

    private float cooldownAtaque;
    private float cooldownEspecial;
    private float cooldownUltimate;
    private float cooldownFinta;

    // ── Parâmetros de dificuldade ─────────────────────────────────────────
    private float tempoReacaoMin;
    private float tempoReacaoMax;
    private float chanceAcaoImprecisa;    // 0..1 — chance de executar a ação MAL
                                          // (ataca cedo demais e passa raspando, atrasa
                                          // o bloqueio). Substituiu a antiga
                                          // chanceErrarAtaque, que só cancelava a ação e
                                          // fazia a IA congelar em vez de errar.
    private float multCooldownAcao;       // ritmo geral das ações
    private float multDefesa;             // o quanto ela bloqueia, por dificuldade
    private bool  usaCombo;
    private bool  usaFinta;
    private bool  usaEvasao;              // esquiva/bloqueia ataques visíveis
    private float capacidadeLeitura;      // 0..1 — leitura tática (padrão do jogador,
                                          // punição de abertura, gestão de energia)

    // ── Estado interno de tempo ───────────────────────────────────────────
    private float cronometroDecisao;      // camada PENSAR
    private float cronometroAcao;         // camada BOTÕES
    private float cronometroDefesa;
    private float cronometroAtaqueCooldown;
    private float cronometroEspecialCooldown;
    private float cronometroUltimateCooldown;
    private float cronometroFintaCooldown;
    private float cronometroEstado;       // quanto tempo fica nesse estado
    private float cronometroCombo;        // janela para segundo hit do combo
    private float cronometroEvasao;
    private float limiteEsperaCombo;
    private float cronometroRecuperacaoOfensiva;
    private bool lutadorEstavaAtacando;
    private const float FATOR_MOVIMENTO_IA = 0.68f;
    private float proximaAvaliacaoObjeto;
    private float prazoBuscaObjeto;
    private ObjetoInterativoLuta objetoPlanejado;

    // ── Estado comportamental ─────────────────────────────────────────────
    private EstadoComportamento estadoAtual = EstadoComportamento.Aproximar;
    private float movimentoAtual = 0f;
    private bool ajustandoEspaco;
    private bool emFinta = false;
    private float direcaoFinta = 0f;
    private float cronometroFintaAcao;
    // Direção do flanque é sorteada UMA vez, ao entrar no estado. Se fosse sorteada
    // a cada frame (agora que o movimento roda todo frame), ela tremeria no lugar.
    private float direcaoFlanque = 1f;

    // ── Memória de combate ─────────────────────────────────────────────────
    private int   danoRecebidoConsecutivo = 0;
    private float tempoUltimoDanoRecebido = -99f;
    private float tempoUltimoAtaqueBemSucedido = -99f;
    private bool  comboSegundoHitPendente = false;

    // Leitura de padrão: guarda as últimas ações do oponente pra detectar repetição
    private readonly MemoriaCombateIA memoriaOponente = new MemoriaCombateIA();
    private LutadorController2D.EstadoAnim ultimoEstadoOponenteObservado = LutadorController2D.EstadoAnim.Idle;
    private bool avisoDadosInvalidosEmitido;
    private bool avisoAlcanceInvalidoEmitido;

    // Janela de punição: fica "aberta" logo que o oponente termina uma animação de ataque
    private bool  oponenteEstavaAtacando = false;
    private float janelaPunicao = 0f;

    // ── Anti-aéreo ────────────────────────────────────────────────────────
    // Pulo é a ação mais punível de um jogo de luta: quem está no ar não pode
    // mudar de ideia. Uma IA que não castiga pulo parece burra na hora. Isso abre
    // uma janela no instante em que o oponente POUSA, que é quando ele está
    // vulnerável na recuperação.
    private bool  oponenteEstavaNoAr = false;
    private float janelaAntiAereo = 0f;

    // Combo: no Difícil a IA encadeia até 3 golpes; nos demais, no máximo 2
    private int   hitsDoComboAtual = 0;
    private int   maxHitsCombo = 2;

    // ── Anti-empate (essencial no modo CVC: IA contra IA) ─────────────────
    // Quando dois AIControllerLuta se enfrentam, eles podem entrar em espelho: ambos
    // recuam ao mesmo tempo, ambos avançam ao mesmo tempo, e a luta oscila sem
    // ninguém trocar golpe — especialmente com dois perfis Defensivos. Isso registra
    // quanto tempo passou sem NENHUM dano trocado; passando do limite, a IA força
    // aproximação e ignora o filtro de chance pra quebrar o impasse.
    private float tempoUltimaTrocaDeDano = 0f;
    private const float SEGUNDOS_ATE_FORCAR_ACAO = 3.5f;

    private bool EmImpasse()
    {
        return Time.time - tempoUltimaTrocaDeDano > SEGUNDOS_ATE_FORCAR_ACAO;
    }

    // ── Ativação ──────────────────────────────────────────────────────────
    private bool iaAtiva = false;
    private int  vidaAnteriorOponente;

    // ─────────────────────────────────────────────────────────────────────
    void Start()
    {
        if (lutador == null) lutador = GetComponent<LutadorController2D>();
        if (lutador != null && oponente == null) oponente = lutador.oponente;

        DefinirAtivacaoInicial();
        CarregarPerfilDoPlayerPrefs();
        AplicarPerfil();
        AplicarDificuldade();

        estadoAtual = EstadoComportamento.Aproximar;
        ReiniciarCronometroDecisao();
        cronometroAcao = Random.Range(tempoReacaoMin, tempoReacaoMax);

        // Desfasagem inicial aleatória — no modo CVC as duas IAs começam no mesmo frame
        // com os mesmos parâmetros; sem isso elas decidiriam em lockstep, sempre no mesmo
        // instante, o que amplifica o efeito espelho (as duas avançam/recuam juntas).
        cronometroDecisao += Random.Range(0f, 0.25f);

        tempoUltimaTrocaDeDano = Time.time;
        AgendarPrimeiraAvaliacaoObjeto();

        if (oponente != null)
            vidaAnteriorOponente = oponente.vidaAtual;
    }

    void Update()
    {
        // O GameManager pode ligar os oponentes depois do Start da IA. Uma troca
        // real de adversário inicia uma memória de partida nova.
        if (lutador == null) lutador = GetComponent<LutadorController2D>();
        if (lutador != null && lutador.oponente != null && oponente != lutador.oponente)
        {
            oponente = lutador.oponente;
            ResetarParaNovaPartida();
        }
        if (!iaAtiva || lutador == null || oponente == null) return;
        if (Time.timeScale == 0f) return;
        if (lutador.EstaMorto())  { lutador.IA_LimparComandos(); return; }
        if (oponente.EstaMorto()) { lutador.IA_LimparComandos(); return; }
        if (lutador.EstaInteragindoComObjeto()) { lutador.IA_LimparComandos(); return; }

        CalcularDistancias();
        if (!distanciasCalculadas) return; // dadosPersonagem ainda não disponível

        // Desconta cooldowns
        cronometroDecisao          -= Time.deltaTime;
        cronometroAcao             -= Time.deltaTime;
        cronometroDefesa           -= Time.deltaTime;
        cronometroAtaqueCooldown   -= Time.deltaTime;
        cronometroEspecialCooldown -= Time.deltaTime;
        cronometroUltimateCooldown -= Time.deltaTime;
        cronometroFintaCooldown    -= Time.deltaTime;
        cronometroEstado           -= Time.deltaTime;
        cronometroCombo            -= Time.deltaTime;
        cronometroEvasao           -= Time.deltaTime;
        cronometroRecuperacaoOfensiva -= Time.deltaTime;
        if (!PodeDefenderComEnergia()) cronometroDefesa = 0f;

        bool atacandoAgora = lutador.EstaAtacando();
        if (lutadorEstavaAtacando && !atacandoAgora)
        {
            float esperaMin = dificuldadeIA == DificuldadeIA.Dificil ? 0.25f :
                              dificuldadeIA == DificuldadeIA.Medio ? 0.35f : 0.45f;
            cronometroRecuperacaoOfensiva = Random.Range(esperaMin, esperaMin + 0.2f);
            if (comboSegundoHitPendente)
                cronometroCombo = Mathf.Max(cronometroCombo, 0.2f);
        }
        lutadorEstavaAtacando = atacandoAgora;

        AtualizarMemoria();

        // O especial de salto mantém o lutador ocupado fora da animação de ataque
        // comum. O controlador descarta inputs nesse estado; a IA também precisa
        // suspender decisões de botão para não gastar cooldowns sem executar ação.
        if (lutador.EstaExecutandoHabilidadeUnica())
        {
            comboSegundoHitPendente = false;
            emFinta = false;
            cronometroDefesa = 0f;
            lutador.IA_LimparComandos();
            return;
        }

        // ── CAMADA 1 — PENSAR: escolhe o estado (baixa frequência) ────────
        if (cronometroDecisao <= 0f)
        {
            AtualizarEstadoComportamental();
            ReiniciarCronometroDecisao();
        }

        // ── CAMADA 2 — MOVER: recalculado TODO frame ──────────────────────
        AtualizarMovimentoDoEstado();
        if (objetoPlanejado != null)
        {
            if (!PodeContinuarBuscaObjeto()) objetoPlanejado = null;
            else
            {
                float diferencaX = objetoPlanejado.transform.position.x - lutador.transform.position.x;
                movimentoAtual = Mathf.Abs(diferencaX) > 0.8f ? Mathf.Sign(diferencaX) : 0f;
            }
        }
        // Uma tentativa por intervalo de reação. Sortear a cada frame fazia
        // o bloqueio tender a 100% em monitores com FPS alto.
        if (usaEvasao && cronometroEvasao <= 0f)
        {
            TentarEsquivar();
            cronometroEvasao = Random.Range(tempoReacaoMin, tempoReacaoMax);
        }

        // ── CAMADA 3 — BOTÕES: limitada pelo relógio de reação ────────────
        bool acaoSolicitadaNesteCiclo = false;
        if (cronometroAcao <= 0f)
        {
            acaoSolicitadaNesteCiclo = TentarUsarObjetoComCriterio() || ExecutarAcoesDoEstado();
            cronometroAcao = Random.Range(tempoReacaoMin, tempoReacaoMax) * 1.15f;
        }

        if (lutador.EstaInteragindoComObjeto())
        {
            comboSegundoHitPendente = false;
            emFinta = false;
            lutador.IA_LimparComandos();
            return;
        }

        // Aplica movimento (finta tem prioridade)
        if (emFinta && cronometroFintaAcao > 0f)
        {
            cronometroFintaAcao -= Time.deltaTime;
            lutador.IA_DefinirMovimento(direcaoFinta * FATOR_MOVIMENTO_IA);
        }
        else
        {
            emFinta = false;
            lutador.IA_DefinirMovimento(movimentoAtual * FATOR_MOVIMENTO_IA);
        }

        // Defesa contínua
        lutador.IA_DefinirDefesa(cronometroDefesa > 0f);

        // Combo: segundo hit pendente dentro da janela
        if (comboSegundoHitPendente && Time.time > limiteEsperaCombo)
            comboSegundoHitPendente = false;
        if (!acaoSolicitadaNesteCiclo && comboSegundoHitPendente && cronometroCombo <= 0f &&
            !lutador.EstaAtacando() && !lutador.EstaLevandoHit())
            TentarSegundoHitCombo();
    }

    public void ResetarParaNovoRound()
    {
        estadoAtual = EstadoComportamento.Aproximar;
        movimentoAtual = 0f;
        ajustandoEspaco = false;
        emFinta = false;
        comboSegundoHitPendente = false;
        hitsDoComboAtual = 0;
        lutadorEstavaAtacando = false;
        cronometroRecuperacaoOfensiva = 0f;
        cronometroDefesa = cronometroAtaqueCooldown = cronometroEspecialCooldown = 0f;
        cronometroUltimateCooldown = cronometroFintaCooldown = cronometroFintaAcao = 0f;
        cronometroEstado = cronometroCombo = cronometroEvasao = 0f;
        cronometroAcao = Random.Range(0.15f, 0.45f);
        cronometroDecisao = Random.Range(0.05f, 0.25f);
        AgendarPrimeiraAvaliacaoObjeto();
        objetoPlanejado = null;
        prazoBuscaObjeto = 0f;
        distanciasCalculadas = false;
        // A leitura do padrão pertence à partida, não ao round.
        ultimoEstadoOponenteObservado = LutadorController2D.EstadoAnim.Idle;
        oponenteEstavaAtacando = oponenteEstavaNoAr = false;
        janelaPunicao = janelaAntiAereo = 0f;
        danoRecebidoConsecutivo = 0;
        tempoUltimoDanoRecebido = tempoUltimoAtaqueBemSucedido = -99f;
        tempoUltimaTrocaDeDano = Time.time;
        if (oponente != null) vidaAnteriorOponente = oponente.vidaAtual;
        if (lutador != null) lutador.IA_LimparComandos();
    }

    public void ResetarParaNovaPartida()
    {
        memoriaOponente.LimparParaNovaPartida();
        ResetarParaNovoRound();
    }

    void OnDisable()
    {
        if (lutador != null) lutador.IA_LimparComandos();
    }

    // ── Distâncias baseadas no alcance real do personagem ─────────────────
    void CalcularDistancias()
    {
        if (distanciasCalculadas) return;
        if (lutador == null || lutador.dadosPersonagem == null) return;

        float alcance = lutador.dadosPersonagem.alcanceAtaque;
        if (float.IsNaN(alcance) || float.IsInfinity(alcance) || alcance <= 0f)
        {
            if (!avisoAlcanceInvalidoEmitido)
            {
                Debug.LogWarning("[IA] Alcance de ataque inválido; decisão suspensa até corrigir os dados.", this);
                avisoAlcanceInvalidoEmitido = true;
            }
            return;
        }
        avisoAlcanceInvalidoEmitido = false;

        // A distância de ataque é levemente MENOR que o alcance real, pra que a IA
        // sempre esteja de fato dentro do alcance quando decidir bater — nunca no
        // limiar exato, onde o golpe passaria raspando.
        distanciaAtaque      = alcance * 0.92f;
        distanciaEngajamento = alcance * multEngajamento;
        distanciaSegura      = alcance * multSegura;

        distanciasCalculadas = true;
    }

    // ── Memória e contexto ────────────────────────────────────────────────
    void AtualizarMemoria()
    {
        if (oponente == null) return;

        if (oponente.vidaAtual < vidaAnteriorOponente)
        {
            tempoUltimoAtaqueBemSucedido = Time.time;
            tempoUltimaTrocaDeDano       = Time.time; // houve troca — sem impasse
        }

        vidaAnteriorOponente = oponente.vidaAtual;

        // Janela de punição: abre no instante em que o oponente SAI de uma animação
        // de ataque/especial/ultimate (recuperação — momento mais seguro pra revidar)
        bool oponenteAtacandoAgora = oponente.EstaAtacando();
        if (oponenteEstavaAtacando && !oponenteAtacandoAgora)
            janelaPunicao = 0.35f;
        oponenteEstavaAtacando = oponenteAtacandoAgora;

        if (janelaPunicao > 0f) janelaPunicao -= Time.deltaTime;

        // Anti-aéreo: abre a janela no instante em que o oponente POUSA
        bool oponenteNoArAgora = !oponente.EstaNoChao();
        if (oponenteEstavaNoAr && !oponenteNoArAgora)
            janelaAntiAereo = 0.30f;
        oponenteEstavaNoAr = oponenteNoArAgora;

        if (janelaAntiAereo > 0f) janelaAntiAereo -= Time.deltaTime;

        var estadoOponente = oponente.ObterEstadoAnim();
        if (estadoOponente != ultimoEstadoOponenteObservado)
        {
            if (estadoOponente == LutadorController2D.EstadoAnim.Attack   ||
                estadoOponente == LutadorController2D.EstadoAnim.Special  ||
                estadoOponente == LutadorController2D.EstadoAnim.Ultimate ||
                estadoOponente == LutadorController2D.EstadoAnim.Jump)
            {
                memoriaOponente.Registrar((int)estadoOponente, lutador.DistanciaDoOponente());
            }
            ultimoEstadoOponenteObservado = estadoOponente;
        }
    }

    // Fração das últimas ações do oponente que repetiram a ação anterior
    float EstimarChanceRepeticao()
    {
        return memoriaOponente.EstimarChanceRepeticao();
    }

    // Distância média em que o oponente costuma atacar/especializar
    float DistanciaTipicaDeAtaque()
    {
        return memoriaOponente.DistanciaTipicaDeAtaque(
            (int)LutadorController2D.EstadoAnim.Attack,
            (int)LutadorController2D.EstadoAnim.Special);
    }

    // Antecipa defesa quando o padrão do oponente é claro e a distância bate com o
    // "range favorito" dele — quanto maior a capacidadeLeitura, mais a IA confia nisso
    void AvaliarLeituraDePadrao(float distancia)
    {
        if (capacidadeLeitura <= 0f || cronometroDefesa > 0f) return;
        if (lutador.EstaAtacando() || lutador.EstaLevandoHit()) return;
        if (!PodeDefenderComEnergia()) return;

        float chanceRepeticao = EstimarChanceRepeticao();
        if (chanceRepeticao < 0.5f) return;

        float distanciaTipica = DistanciaTipicaDeAtaque();
        bool distanciaCompativel = distanciaTipica > 0f && Mathf.Abs(distancia - distanciaTipica) < 0.5f;
        if (!distanciaCompativel) return;
        float alcanceOponente = oponente.dadosPersonagem != null
            ? oponente.dadosPersonagem.alcanceAtaque : distanciaAtaque;
        if (distancia > alcanceOponente * 1.2f) return;

        if (Random.value < chanceRepeticao * capacidadeLeitura)
            cronometroDefesa = Random.Range(0.25f, 0.45f);
    }

    // Chamado por ReceberDano via evento — registra dano recebido
    public void NotificarDanoRecebido()
    {
        if (Time.time - tempoUltimoDanoRecebido < 2f)
            danoRecebidoConsecutivo++;
        else
            danoRecebidoConsecutivo = 1;

        tempoUltimoDanoRecebido = Time.time;
        tempoUltimaTrocaDeDano  = Time.time; // houve troca — sem impasse
    }

    // ── CAMADA 1: PENSAR — máquina de estados ─────────────────────────────
    void AtualizarEstadoComportamental()
    {
        if (lutador.dadosPersonagem == null) return;

        float distancia       = lutador.DistanciaDoOponente();
        float vidaPropria     = lutador.vidaAtual;
        float vidaOponente    = oponente.vidaAtual;
        float vidaMaxPropria  = lutador.dadosPersonagem.vidaMax;
        float vidaMaxOponente = oponente.dadosPersonagem != null ? oponente.dadosPersonagem.vidaMax : 0f;
        if (vidaMaxPropria <= 0f || vidaMaxOponente <= 0f)
        {
            if (!avisoDadosInvalidosEmitido)
            {
                Debug.LogWarning("[IA] Decisão suspensa: vida máxima ausente ou inválida.", this);
                avisoDadosInvalidosEmitido = true;
            }
            return;
        }
        avisoDadosInvalidosEmitido = false;
        float percVidaPropria = vidaPropria  / vidaMaxPropria;
        float percVidaOponente= vidaOponente / vidaMaxOponente;

        AvaliarLeituraDePadrao(distancia);

        bool mudarEstado = cronometroEstado <= 0f;

        // Prioridade 1: oponente está quase morto → finalizar
        if (percVidaOponente < 0.20f)
        {
            MudarEstado(EstadoComportamento.Finalizar, Random.Range(1.5f, 2.5f));
            return;
        }

        // Prioridade 2: própria vida muito baixa → recuperar/recuar
        if (percVidaPropria < 0.20f && lutador.ObterEnergiaNormalizada() < 0.45f &&
            !EmImpasse() && distancia <= distanciaEngajamento)
        {
            MudarEstado(EstadoComportamento.Recuperar, Random.Range(1.0f, 2.0f));
            return;
        }

        // Prioridade 3: levou dano consecutivo → muda tática
        if (danoRecebidoConsecutivo >= 3 && Time.time - tempoUltimoDanoRecebido < 3f)
        {
            danoRecebidoConsecutivo = 0;
            if (perfilIA == PerfilIA.Agressivo)
                MudarEstado(EstadoComportamento.Pressionar, Random.Range(1.0f, 2.0f));
            else
                MudarEstado(EstadoComportamento.Recuar, Random.Range(0.8f, 1.5f));
            return;
        }

        // Prioridade 4: impasse (ninguém trocou dano há muito tempo) → força aproximação.
        // Crítico no CVC, onde duas IAs podem se espelhar indefinidamente; no PVC também
        // evita a IA ficar dançando de longe contra um jogador que só espera.
        if (EmImpasse())
        {
            MudarEstado(distancia > distanciaAtaque
                ? EstadoComportamento.Aproximar
                : EstadoComportamento.Pressionar, Random.Range(0.8f, 1.4f));
            return;
        }

        if (!mudarEstado) return;

        float r = Random.value;

        // Espaçamento (jogar o neutro) é um comportamento de COMPETÊNCIA: só faz sentido
        // se a IA sabe ler o oponente pra punir o erro que ela mesma provocou. Por isso a
        // chance é o peso do perfil × a capacidade de leitura da dificuldade — no Fácil
        // praticamente não acontece, no Difícil vira a base do jogo neutro.
        if (distancia > distanciaAtaque * 0.8f && distancia <= distanciaEngajamento)
        {
            if (Random.value < pesoEspacamento * capacidadeLeitura)
            {
                MudarEstado(EstadoComportamento.Espacamento, Random.Range(0.9f, 1.8f));
                return;
            }
        }

        if (distancia > distanciaEngajamento)
        {
            MudarEstado(EstadoComportamento.Aproximar, Random.Range(0.6f, 1.2f));
        }
        else if (distancia <= distanciaAtaque)
        {
            switch (perfilIA)
            {
                case PerfilIA.Agressivo:
                    if (r < 0.70f) MudarEstado(EstadoComportamento.Pressionar, Random.Range(0.8f, 1.5f));
                    else if (r < 0.85f) MudarEstado(EstadoComportamento.Flanquear, Random.Range(0.5f, 1.0f));
                    else MudarEstado(EstadoComportamento.Recuar, Random.Range(0.4f, 0.8f));
                    break;

                case PerfilIA.Defensivo:
                    if (r < 0.38f) MudarEstado(EstadoComportamento.Defender, Random.Range(0.6f, 1.2f));
                    else if (r < 0.60f) MudarEstado(EstadoComportamento.Recuar, Random.Range(0.5f, 1.0f));
                    else if (r < 0.85f) MudarEstado(EstadoComportamento.Pressionar, Random.Range(0.5f, 1.0f));
                    else MudarEstado(EstadoComportamento.Flanquear, Random.Range(0.4f, 0.8f));
                    break;

                default: // Equilibrado
                    if (r < 0.50f) MudarEstado(EstadoComportamento.Pressionar, Random.Range(0.7f, 1.3f));
                    else if (r < 0.68f) MudarEstado(EstadoComportamento.Defender, Random.Range(0.5f, 1.0f));
                    else if (r < 0.84f) MudarEstado(EstadoComportamento.Flanquear, Random.Range(0.4f, 0.8f));
                    else MudarEstado(EstadoComportamento.Recuar, Random.Range(0.4f, 0.8f));
                    break;
            }
        }
        else
        {
            // Faixa intermediária — entre o alcance e a distância de engajamento
            if (r < 0.55f) MudarEstado(EstadoComportamento.Aproximar, Random.Range(0.5f, 1.0f));
            else if (r < 0.72f && usaFinta) MudarEstado(EstadoComportamento.Flanquear, Random.Range(0.4f, 0.7f));
            else MudarEstado(EstadoComportamento.Pressionar, Random.Range(0.6f, 1.2f));
        }
    }

    void MudarEstado(EstadoComportamento novo, float duracao)
    {
        if (novo != EstadoComportamento.Pressionar)
            ajustandoEspaco = false;
        // Sorteia a direção do flanque UMA vez, ao entrar no estado
        if (novo == EstadoComportamento.Flanquear && estadoAtual != EstadoComportamento.Flanquear)
            direcaoFlanque = Random.value > 0.5f ? 1f : -1f;

        estadoAtual      = novo;
        cronometroEstado = duracao;
    }

    // ── CAMADA 2: MOVER — recalculado todo frame ──────────────────────────
    // Só decide DIREÇÃO a partir do estado + distância real. Nada de aleatório
    // aqui: sorteio por frame a 60fps geraria tremelique. A aleatoriedade fica na
    // camada de botões, que é limitada pelo relógio de reação.
    void AtualizarMovimentoDoEstado()
    {
        if (lutador.dadosPersonagem == null) return;

        float distancia = lutador.DistanciaDoOponente();
        float dir       = DirecaoParaOponente();
        float recuo     = -dir;

        switch (estadoAtual)
        {
            case EstadoComportamento.Aproximar:
                movimentoAtual = distancia > distanciaAtaque ? dir : 0f;
                break;

            case EstadoComportamento.Pressionar:
                if (distancia < distanciaAtaque * 0.55f) ajustandoEspaco = true;
                else if (distancia > distanciaAtaque * 0.75f) ajustandoEspaco = false;
                if (distancia > distanciaAtaque)
                    movimentoAtual = dir;
                else if (ajustandoEspaco)
                    movimentoAtual = recuo;
                else
                    movimentoAtual = 0f;
                break;

            case EstadoComportamento.Recuar:
                movimentoAtual = distancia < distanciaSegura ? recuo : 0f;
                break;

            case EstadoComportamento.Defender:
                movimentoAtual = 0f;
                break;

            case EstadoComportamento.Flanquear:
                // Direção fixa durante o estado; recua se estiver colado demais
                movimentoAtual = distancia < distanciaAtaque * 0.6f ? recuo : direcaoFlanque;
                break;

            case EstadoComportamento.Espacamento:
            {
                // Se o oponente acabou de errar (ou de pousar), a espera acabou:
                // fecha a distância pra punir a recuperação dele.
                if (janelaPunicao > 0f || janelaAntiAereo > 0f)
                {
                    movimentoAtual = distancia > distanciaAtaque ? dir : 0f;
                    break;
                }

                // Caso contrário, fica pairando LOGO FORA do alcance dele — perto o
                // suficiente pra ameaçar e provocar o golpe, longe o suficiente pra
                // que o golpe passe no vazio. Usa o alcance observado do oponente
                // quando já há histórico; senão, uma margem em cima do próprio.
                float alcanceDoOponente = DistanciaTipicaDeAtaque();
                if (alcanceDoOponente <= 0f) alcanceDoOponente = distanciaAtaque;
                float alvo = alcanceDoOponente * 1.18f;

                if (distancia < alvo - 0.15f)      movimentoAtual = recuo;
                else if (distancia > alvo + 0.35f) movimentoAtual = dir;
                else                                movimentoAtual = 0f;
                break;
            }

            case EstadoComportamento.Finalizar:
                movimentoAtual = distancia > distanciaAtaque ? dir : 0f;
                break;

            case EstadoComportamento.Recuperar:
                movimentoAtual = distancia < distanciaSegura ? recuo : 0f;
                break;
        }
    }

    // ── CAMADA 3: BOTÕES — limitados pelo relógio de reação ───────────────
    bool ExecutarAcoesDoEstado()
    {
        if (lutador.dadosPersonagem == null) return false;
        if (lutador.EstaAtacando() || lutador.EstaLevandoHit()) return false;
        if (comboSegundoHitPendente) return false;

        float distancia = lutador.DistanciaDoOponente();
        float dir       = DirecaoParaOponente();
        float recuo     = -dir;

        // Em alcance de golpe, deixa o ataque do adversário terminar antes de
        // iniciar outro. Isso cria momentos claros de defesa e contra-ataque.
        float alcanceOponente = oponente.dadosPersonagem != null
            ? oponente.dadosPersonagem.alcanceAtaque : distanciaAtaque;
        if (oponente.EstaAtacando() && distancia <= alcanceOponente * 1.3f &&
            janelaPunicao <= 0f)
        {
            if (TentarIniciarDefesa(distancia, 0.25f, 0.5f, true)) return true;
            if (perfilIA != PerfilIA.Agressivo || Random.value < 0.7f) return false;
        }

        // Um único comando ofensivo por ciclo. Antes o bot podia enfileirar
        // ataque + especial + ultimate no mesmo Update; o LutadorController2D
        // processava o ataque primeiro e descartava os demais por já estar em
        // ação ofensiva, embora a IA consumisse os cooldowns dos três.
        // Durante um recuo ou bloqueio, reserva recursos para uma abertura real.
        bool abertura = janelaPunicao > 0f || janelaAntiAereo > 0f;
        bool ofensivaLivre = estadoAtual != EstadoComportamento.Recuar &&
            estadoAtual != EstadoComportamento.Defender &&
            estadoAtual != EstadoComportamento.Recuperar;
        if (GerenciarEspecialAlternavel()) return true;
        if ((ofensivaLivre || abertura) && TentarUltimateSeVale(distancia)) return true;
        if ((ofensivaLivre || abertura) && TentarEspecialSeVale(distancia)) return true;

        switch (estadoAtual)
        {
            case EstadoComportamento.Aproximar:
                return TentarAtacarSeNoAlcance(distancia);

            case EstadoComportamento.Pressionar:
                if (TentarAtacarSeNoAlcance(distancia)) return true;

                if (usaFinta && cronometroFintaCooldown <= 0f && Random.value < chanceFintaBase)
                {
                    IniciarFinta(dir, recuo);
                    return true;
                }
                return false;

            case EstadoComportamento.Recuar:
                // Ataca se o oponente entrar no alcance mesmo recuando
                if (distancia <= distanciaAtaque &&
                    TentarAtacarSeNoAlcance(distancia, 0.7f)) return true;
                return TentarIniciarDefesa(distancia, 0.2f, 0.5f, true);

            case EstadoComportamento.Defender:
                // Contra-ataca na abertura do oponente
                if (distancia <= distanciaAtaque && (abertura || !oponente.EstaAtacando()) &&
                    TentarAtacarSeNoAlcance(distancia, 0.85f)) return true;
                return TentarIniciarDefesa(distancia, 0.3f, 0.7f, false);

            case EstadoComportamento.Flanquear:
                if (usaFinta && cronometroFintaCooldown <= 0f && Random.value < chanceFintaBase * 1.5f)
                {
                    IniciarFinta(dir, recuo);
                    return true;
                }
                return TentarAtacarSeNoAlcance(distancia);

            case EstadoComportamento.Espacamento:
                // A punição em si é feita dentro de TentarAtacarSeNoAlcance, que já
                // trata janelaPunicao/janelaAntiAereo ignorando o filtro de chance.
                if (TentarAtacarSeNoAlcance(distancia)) return true;

                // Se o oponente está atacando e estamos no alcance dele, bloqueia —
                // o zoneador não come golpe de graça enquanto espera.
                if (TentarIniciarDefesa(distancia, 0.25f, 0.5f, true)) return true;

                // Poke ocasional pra não virar estátua e forçar reação do oponente
                if (usaFinta && cronometroFintaCooldown <= 0f && Random.value < chanceFintaBase)
                {
                    IniciarFinta(dir, recuo);
                    return true;
                }
                return false;

            case EstadoComportamento.Finalizar:
                if (TentarAtacarSeNoAlcance(distancia)) return true;
                return false;

            case EstadoComportamento.Recuperar:
                return TentarIniciarDefesa(distancia, 0.4f, 0.7f, true);
        }

        return false;
    }

    // ── Ações de combate ──────────────────────────────────────────────────
    // Guarda única e central: nenhum golpe (ataque/especial/ultimate) sai
    // enquanto a IA estiver comprometida com o bloqueio (cronometroDefesa > 0).
    // LutadorController2D recusa o golpe de qualquer forma quando defendendo
    // está ativo — sem essa checagem aqui, várias combinações de estado (ex:
    // Defender decidindo "talvez bloqueie + talvez contra-ataque" no mesmo
    // instante, ou TentarEsquivar segurando bloqueio no mesmo frame em que
    // Pressionar tenta atacar) gastavam o cooldown do golpe sem ele realmente
    // sair, porque o personagem ainda estava travado defendendo.
    bool ComprometidaComBloqueio() => cronometroDefesa > 0f;

    void AgendarPrimeiraAvaliacaoObjeto()
    {
        proximaAvaliacaoObjeto = Time.time + Random.Range(2f, 3.5f);
    }

    bool TentarUsarObjetoComCriterio()
    {
        if (objetoPlanejado != null)
        {
            if (!PodeContinuarBuscaObjeto()) { objetoPlanejado = null; return false; }
            if (!ObjetoInterativoLuta.TentarUsoPelaIA(lutador, objetoPlanejado)) return false;
            objetoPlanejado = null;
            cronometroRecuperacaoOfensiva = Mathf.Max(cronometroRecuperacaoOfensiva, 0.35f);
            return true;
        }

        if (comboSegundoHitPendente || cronometroRecuperacaoOfensiva > 0f)
            return false;
        if (Time.time < proximaAvaliacaoObjeto) return false;
        proximaAvaliacaoObjeto = Time.time + Random.Range(3f, 5f);

        if (ComprometidaComBloqueio() || lutador.EstaAtacando() ||
            lutador.EstaLevandoHit() || !lutador.PodeInteragirComObjeto()) return false;

        float distancia = lutador.DistanciaDoOponente();
        float alcanceOponente = oponente.dadosPersonagem != null
            ? oponente.dadosPersonagem.alcanceAtaque : distanciaAtaque;

        // O objeto continua disponível: a situação apenas muda a prioridade.
        // Distância e recuperação do oponente favorecem o arremesso; uma ameaça
        // corpo a corpo reduz a chance de iniciar a animação naquele momento.
        float prioridade = perfilIA == PerfilIA.Defensivo ? 0.48f :
                           perfilIA == PerfilIA.Agressivo ? 0.3f : 0.4f;
        if (distancia > distanciaAtaque * 1.3f) prioridade += 0.22f;
        if (oponente.EstaLevandoHit() || janelaPunicao > 0f) prioridade += 0.22f;
        if (oponente.EstaAtacando() && distancia <= alcanceOponente * 1.25f)
            prioridade -= 0.25f;
        if (distancia <= distanciaAtaque && !oponente.EstaLevandoHit())
            prioridade -= 0.12f;
        if (dificuldadeIA == DificuldadeIA.Dificil) prioridade += 0.08f;
        if (Random.value > Mathf.Clamp01(prioridade)) return false;

        objetoPlanejado = ObjetoInterativoLuta.EncontrarObjetoParaIA(lutador, 6f);
        if (objetoPlanejado == null) return false;
        prazoBuscaObjeto = Time.time + 1.8f;
        if (!ObjetoInterativoLuta.TentarUsoPelaIA(lutador, objetoPlanejado)) return false;
        objetoPlanejado = null;
        cronometroRecuperacaoOfensiva = Mathf.Max(cronometroRecuperacaoOfensiva, 0.35f);
        return true;
    }

    bool PodeContinuarBuscaObjeto()
    {
        if (objetoPlanejado == null || !objetoPlanejado.DisponivelParaIA(lutador) ||
            Time.time > prazoBuscaObjeto || !lutador.PodeInteragirComObjeto() ||
            ComprometidaComBloqueio()) return false;
        float distancia = lutador.DistanciaDoOponente();
        float alcanceOponente = oponente.dadosPersonagem != null
            ? oponente.dadosPersonagem.alcanceAtaque : distanciaAtaque;
        return !(oponente.EstaAtacando() && distancia <= alcanceOponente * 1.5f);
    }

    bool PodeDefenderComEnergia()
    {
        if (lutador.dadosPersonagem == null) return false;
        float custo = lutador.dadosPersonagem.custoDefesa;
        return custo <= 0f || lutador.energiaAtual >= custo * 0.5f;
    }

    bool TentarIniciarDefesa(float distancia, float minimo, float maximo, bool exigeAtaque)
    {
        if (ComprometidaComBloqueio()) return false;
        if (!PodeDefenderComEnergia() || (exigeAtaque && !oponente.EstaAtacando()))
            return false;
        float alcance = oponente.dadosPersonagem != null
            ? oponente.dadosPersonagem.alcanceAtaque : distanciaAtaque;
        if (distancia > alcance * 1.2f) return false;
        if (Random.value >= chanceDefesaBase * multDefesa) return false;
        cronometroDefesa = Random.Range(minimo, maximo);
        return true;
    }

    bool TentarAtacarSeNoAlcance(float distancia, float pesoChance = 1f)
    {
        if (lutador.dadosPersonagem == null) return false;
        if (lutador.EstaExecutandoHabilidadeUnica()) return false;
        if (ComprometidaComBloqueio()) return false;
        if (cronometroRecuperacaoOfensiva > 0f) return false;
        if (cronometroAtaqueCooldown > 0f) return false;
        if (lutador.EstaAtacando() || lutador.EstaLevandoHit()) return false;
        if (!lutador.IA_PodeUsarAtaque()) return false;

        float alcance = lutador.dadosPersonagem.alcanceAtaque;

        // Erro humano: às vezes ela puxa o golpe cedo demais e passa raspando.
        // Isso é um ERRO VISÍVEL e punível — muito melhor que a versão antiga, que
        // simplesmente cancelava o ataque e deixava a IA parada feito estátua.
        bool impreciso = Random.value < chanceAcaoImprecisa;
        float alcanceEfetivo = impreciso ? alcance * 1.40f : alcance;

        if (distancia > alcanceEfetivo) return false;

        // Oportunidades de punição: o oponente acabou de sair de um ataque (recuperação)
        // ou acabou de POUSAR de um pulo. Nos dois casos ele está vulnerável — a IA
        // aproveita direto, na proporção da capacidade de leitura da dificuldade.
        bool aproveitandoAbertura = (janelaPunicao > 0f || janelaAntiAereo > 0f)
                                    && Random.value < capacidadeLeitura;

        // Em impasse o filtro de chance é ignorado — se está no alcance, bate. É o que
        // destrava lutas CVC em que os dois lados ficam se olhando.
        bool forcandoPorImpasse = EmImpasse();

        if (!aproveitandoAbertura && !forcandoPorImpasse &&
            Random.value > chanceAtaqueBase * pesoChance) return false;

        lutador.IA_SolicitarAtaque();
        cronometroAtaqueCooldown = cooldownAtaque;
        if (aproveitandoAbertura) { janelaPunicao = 0f; janelaAntiAereo = 0f; }

        if (usaCombo && !impreciso && Random.value < chanceComboBase)
        {
            comboSegundoHitPendente = true;
            hitsDoComboAtual = 1;
            cronometroCombo = Random.Range(0.15f, 0.35f);
            limiteEsperaCombo = Time.time + 1.5f;
        }

        return true;
    }

    bool TentarSegundoHitCombo()
    {
        comboSegundoHitPendente = false;
        if (lutador.dadosPersonagem == null) return false;

        if (ComprometidaComBloqueio()) { hitsDoComboAtual = 0; return false; }
        if (lutador.EstaAtacando() || lutador.EstaLevandoHit())
            return false;

        float distancia = lutador.DistanciaDoOponente();
        bool encadeou = false;

        // Especial alternável não entra em combo como um golpe normal — é
        // liga/desliga, gerenciado à parte (ver GerenciarEspecialAlternavel).
        bool especialDispensaAlcance = EspecialDispensaAlcanceDoOponente();
        if (!lutador.TemEspecialAlternavel()
            && (especialDispensaAlcance || distancia <= lutador.dadosPersonagem.alcanceEspecial)
            && cronometroEspecialCooldown <= 0f
            && lutador.IA_PodeUsarEspecial()
            && !DevoGuardarEnergiaParaUltimate()
            && Random.value < chanceEspecialBase)
        {
            lutador.IA_SolicitarEspecial();
            cronometroEspecialCooldown = cooldownEspecial;
            encadeou = true;
        }
        else if (distancia <= lutador.dadosPersonagem.alcanceAtaque
                 && cronometroAtaqueCooldown <= 0f
                 && lutador.IA_PodeUsarAtaque())
        {
            lutador.IA_SolicitarAtaque();
            cronometroAtaqueCooldown = cooldownAtaque;
            encadeou = true;
        }

        if (!encadeou) { hitsDoComboAtual = 0; return false; }

        hitsDoComboAtual++;

        // Combo mais longo é privilégio do Difícil (maxHitsCombo = 3). Nos outros
        // níveis para no segundo hit, o que mantém a diferença de competência visível.
        if (hitsDoComboAtual < maxHitsCombo && Random.value < chanceComboBase * 0.7f)
        {
            comboSegundoHitPendente = true;
            cronometroCombo = Random.Range(0.15f, 0.30f);
            limiteEsperaCombo = Time.time + 1.5f;
        }
        else
        {
            hitsDoComboAtual = 0;
        }

        return true;
    }

    // ── Especial alternável (ex: espada em chamas do Diego) ─────────────────
    // Diferente do especial normal ("vale a pena castar agora?"), esse é
    // liga/desliga — a decisão certa é "devia estar ligado NESSE MOMENTO?", não
    // "vou usar agora". Sem essa gestão dedicada, a IA trataria como um golpe
    // de "usar e esquecer" (podendo ligar e desligar à toa a cada tentativa) e
    // nunca aproveitaria que atacar com ele ativo aplica queimação extra.
    bool GerenciarEspecialAlternavel()
    {
        if (!lutador.TemEspecialAlternavel()) return false;
        if (cronometroEspecialCooldown > 0f) return false; // evita ligar/desligar rápido demais
        if (lutador.EstaAtacando() || lutador.EstaLevandoHit()) return false;

        bool ativo = lutador.EstaComEspecialAlternavelAtivo();
        float energia = lutador.ObterEnergiaNormalizada();
        bool devesEstarAtiva;

        if (!ativo)
        {
            // Só ativa numa postura que vai realmente aproveitar (pressionando de
            // verdade, não zoneando/recuando) e com energia de sobra — o custo de
            // ativação já consome uma fatia, e ainda drena por segundo depois.
            bool posturaAgressiva = estadoAtual == EstadoComportamento.Pressionar
                || estadoAtual == EstadoComportamento.Finalizar
                || estadoAtual == EstadoComportamento.Aproximar;
            devesEstarAtiva = posturaAgressiva && energia > 0.5f && Random.value < chanceEspecialBase;
        }
        else
        {
            // Desliga se a postura virou defensiva (sem motivo pra continuar
            // drenando energia enquanto foge/segura bloqueio) ou se a energia já
            // ficou curta demais pra sustentar mais um pouco.
            bool posturaDefensiva = estadoAtual == EstadoComportamento.Defender
                || estadoAtual == EstadoComportamento.Recuar
                || estadoAtual == EstadoComportamento.Recuperar;
            devesEstarAtiva = !(posturaDefensiva || energia < 0.15f);
        }

        if (devesEstarAtiva != ativo)
        {
            if (ComprometidaComBloqueio()) return false;
            float custoAtivacao = lutador.dadosPersonagem.custoAtivarEspecialAlternavel *
                lutador.dadosPersonagem.energiaMax / 100f;
            if (!ativo && lutador.energiaAtual < custoAtivacao) return false;
            lutador.IA_SolicitarEspecial();
            // Cooldown mais curto que o de um especial normal — é só um toggle,
            // não uma animação de golpe — mas ainda evita ligar/desligar em ticks
            // consecutivos por causa de flutuação de estado/energia.
            cronometroEspecialCooldown = cooldownEspecial * 0.5f;
            return true;
        }

        return false;
    }

    // O salto cria rachaduras a partir do próprio lutador; o especial do Carriero
    // prepara/consome um efeito nele mesmo. Nenhum dos dois exige alvo próximo.
    bool EspecialDispensaAlcanceDoOponente()
    {
        return lutador.dadosPersonagem.spriteRachadura != null ||
               lutador.dadosPersonagem.usaEspecialCarriero;
    }

    bool TentarEspecialSeVale(float distancia)
    {
        if (lutador.dadosPersonagem == null) return false;
        if (cronometroRecuperacaoOfensiva > 0f) return false;
        // Especial alternável (ex: espada em chamas do Diego) é gerenciado à
        // parte, por postura (ver GerenciarEspecialAlternavel) — não por "vale a
        // pena castar agora", já que não é um golpe único, é um liga/desliga.
        if (lutador.TemEspecialAlternavel()) return false;
        if (ComprometidaComBloqueio()) return false;
        if (lutador.EstaAtacando() || lutador.EstaLevandoHit()) return false;

        if (!EspecialDispensaAlcanceDoOponente() &&
            distancia > lutador.dadosPersonagem.alcanceEspecial) return false;
        if (cronometroEspecialCooldown > 0f) return false;
        if (!lutador.IA_PodeUsarEspecial()) return false;
        if (DevoGuardarEnergiaParaUltimate()) return false;
        if (Random.value > chanceEspecialBase) return false;

        lutador.IA_SolicitarEspecial();
        cronometroEspecialCooldown = cooldownEspecial;
        return true;
    }

    // Gestão de energia: se o oponente já está perto de poder ser finalizado e a energia
    // própria está "a caminho" do ultimate, vale mais guardar do que gastar no especial.
    bool DevoGuardarEnergiaParaUltimate()
    {
        if (capacidadeLeitura <= 0f) return false;
        if (oponente == null || oponente.dadosPersonagem == null) return false;

        float percVidaOponente = (float)oponente.vidaAtual / oponente.dadosPersonagem.vidaMax;
        float energiaPropria   = lutador.ObterEnergiaNormalizada();

        bool oponentePertoDeFinalizar   = percVidaOponente < 0.30f;
        bool energiaEmRotaParaUltimate  = energiaPropria >= 0.55f && energiaPropria < 0.95f;

        if (oponentePertoDeFinalizar && energiaEmRotaParaUltimate)
            return Random.value < capacidadeLeitura;

        return false;
    }

    bool TentarUltimateSeVale(float distancia)
    {
        if (lutador.dadosPersonagem == null) return false;
        if (cronometroRecuperacaoOfensiva > 0f) return false;
        if (ComprometidaComBloqueio()) return false;
        if (lutador.EstaAtacando() || lutador.EstaLevandoHit()) return false;
        // O ultimate de raio único (ex: Jamanta) atravessa a tela inteira — não é
        // um golpe corpo a corpo, então não faz sentido travar pelo alcanceUltimate
        // "normal". Sem isso a IA praticamente nunca soltava o golpe mais vistoso
        // do personagem, só quando por acaso já estava perto.
        bool ultimateGlobal = lutador.dadosPersonagem.spriteRaioUltimate != null ||
                              lutador.dadosPersonagem.spriteLavaUltimate != null ||
                              lutador.dadosPersonagem.usaPaletaTintaUltimate ||
                              lutador.dadosPersonagem.usaUltimateFrascosCarriero;
        if (!ultimateGlobal && distancia > lutador.dadosPersonagem.alcanceUltimate) return false;
        if (cronometroUltimateCooldown > 0f) return false;
        if (!lutador.IA_PodeUsarUltimate()) return false;
        // Com energia cheia e no alcance, o ultimate DEVE sair — é o momento de
        // espetáculo do personagem. Antes era filtrado por chance * precisão e
        // praticamente nunca aparecia nas dificuldades baixas.
        if (Random.value > chanceUltimateBase) return false;

        lutador.IA_SolicitarUltimate();
        cronometroUltimateCooldown = cooldownUltimate;
        return true;
    }

    void TentarEsquivar()
    {
        if (oponente == null) return;
        if (!oponente.EstaAtacando()) return;
        if (cronometroDefesa > 0f) return;
        if (lutador.EstaAtacando() || lutador.EstaLevandoHit()) return;

        float distancia = lutador.DistanciaDoOponente();
        float alcanceOponente = oponente.dadosPersonagem != null
            ? oponente.dadosPersonagem.alcanceAtaque : distanciaAtaque;
        if (distancia > alcanceOponente * 1.3f) return;

        // A imprecisão atrasa/perde a reação defensiva em vez de anulá-la sempre —
        // nas dificuldades baixas ela tenta bloquear, só que tarde demais às vezes.
        if (Random.value < chanceAcaoImprecisa) return;

        float r = Random.value;

        // A defesa reativa escala com a LEITURA, não só com o perfil. Sem isso um
        // Agressivo Difícil (chanceDefesaBase 0.18) quase nunca bloquearia — competência
        // e personalidade são eixos separados: ele é agressivo, não cego.
        float chanceBloqueio = Mathf.Max(chanceDefesaBase * multDefesa, capacidadeLeitura * 0.7f);

        if (r < chanceBloqueio && PodeDefenderComEnergia())
            cronometroDefesa = Random.Range(0.25f, 0.55f);
        else if (r < chanceBloqueio + chanceRecuoBase)
        {
            emFinta = true;
            direcaoFinta = -DirecaoParaOponente();
            cronometroFintaAcao = 0.18f;
        }
    }

    void IniciarFinta(float dir, float recuo)
    {
        emFinta           = true;
        movimentoAtual    = dir;
        direcaoFinta      = recuo;
        cronometroFintaAcao = Random.Range(0.08f, 0.20f);
        cronometroFintaCooldown = cooldownFinta;
    }

    float DirecaoParaOponente()
    {
        if (oponente == null) return 1f;
        return oponente.transform.position.x > lutador.transform.position.x ? 1f : -1f;
    }

    void ReiniciarCronometroDecisao()
    {
        cronometroDecisao = Random.Range(tempoReacaoMin, tempoReacaoMax);
    }

    // ── Carregar perfil do PlayerPrefs ────────────────────────────────────
    void CarregarPerfilDoPlayerPrefs()
    {
        bool ehP1 = lutador != null && lutador.jogador1;
        int indice, estilo, dificuldade;

        if (ehP1)
        {
            indice      = PlayerPrefs.GetInt("PersonagemP1", 0);
            estilo      = PlayerPrefs.GetInt("IA_P1_Estilo_" + indice, 1);      // 1 = Equilibrado
            dificuldade = PlayerPrefs.GetInt("IA_P1_Dificuldade_" + indice, 0); // 0 = Fácil
        }
        else
        {
            indice      = PlayerPrefs.GetInt("PersonagemP2", 0);
            estilo      = PlayerPrefs.GetInt("IA_P2_Estilo_" + indice, 1);
            dificuldade = PlayerPrefs.GetInt("IA_P2_Dificuldade_" + indice, 0);
        }

        estilo      = Mathf.Clamp(estilo,      0, 2);
        dificuldade = Mathf.Clamp(dificuldade, 0, 2);

        // Não usar cast direto aqui: a tela e a IA são módulos independentes e
        // uma alteração futura na ordem de qualquer enum não pode trocar o
        // comportamento escolhido pelo jogador. Esta conversão vale para P1 e P2.
        switch (estilo)
        {
            case 0:
                perfilIA = PerfilIA.Agressivo;
                break;
            case 2:
                perfilIA = PerfilIA.Defensivo;
                break;
            default:
                perfilIA = PerfilIA.Equilibrado;
                break;
        }
        dificuldadeIA = (DificuldadeIA)dificuldade;

        if (registrarDiagnostico)
            Debug.Log($"[IA] {(ehP1 ? "P1" : "P2")} — Perfil: {perfilIA} | Dificuldade: {dificuldadeIA}", this);
    }

    // ── Aplicar parâmetros do perfil ──────────────────────────────────────
    // O perfil define a PERSONALIDADE (como ela luta). A dificuldade define a
    // COMPETÊNCIA (o quão bem ela executa). São eixos independentes — um Defensivo
    // Difícil e um Agressivo Fácil devem sentir-se completamente diferentes, e é
    // isso que dá identidade a cada configuração da tela de seleção.
    void AplicarPerfil()
    {
        switch (perfilIA)
        {
            case PerfilIA.Agressivo:
                multEngajamento      = 2.4f;
                multSegura           = 1.1f;
                pesoEspacamento      = 0.15f; // rushdown: quase não joga o neutro
                chanceAtaqueBase     = 0.85f;
                chanceEspecialBase   = 0.45f;
                chanceUltimateBase   = 0.85f;
                chanceDefesaBase     = 0.18f;
                chanceFintaBase      = 0.10f;
                chanceComboBase      = 0.60f;
                chanceRecuoBase      = 0.12f;
                cooldownAtaque       = 0.38f;
                cooldownEspecial     = 1.1f;
                cooldownUltimate     = 1.8f;
                cooldownFinta        = 0.8f;
                break;

            case PerfilIA.Defensivo:
                multEngajamento      = 1.9f;
                multSegura           = 1.5f;
                pesoEspacamento      = 0.75f; // zoneador: o neutro é o jogo dele
                chanceAtaqueBase     = 0.55f;
                chanceEspecialBase   = 0.28f;
                chanceUltimateBase   = 0.80f;
                chanceDefesaBase     = 0.65f;
                chanceFintaBase      = 0.25f;
                chanceComboBase      = 0.25f;
                chanceRecuoBase      = 0.55f;
                cooldownAtaque       = 0.62f;
                cooldownEspecial     = 1.5f;
                cooldownUltimate     = 2.0f;
                cooldownFinta        = 1.2f;
                break;

            default: // Equilibrado
                multEngajamento      = 2.1f;
                multSegura           = 1.3f;
                pesoEspacamento      = 0.40f; // mistura pressão e neutro
                chanceAtaqueBase     = 0.72f;
                chanceEspecialBase   = 0.35f;
                chanceUltimateBase   = 0.82f;
                chanceDefesaBase     = 0.38f;
                chanceFintaBase      = 0.15f;
                chanceComboBase      = 0.42f;
                chanceRecuoBase      = 0.28f;
                cooldownAtaque       = 0.48f;
                cooldownEspecial     = 1.3f;
                cooldownUltimate     = 1.9f;
                cooldownFinta        = 1.0f;
                break;
        }
    }

    // ── Aplicar parâmetros de dificuldade ─────────────────────────────────
    // Todos os níveis mantêm iniciativa. A dificuldade altera reação,
    // imprecisão, leitura tática e recursos avançados; a pequena pausa após
    // cada golpe também deixa o ritmo mais claro para quem acompanha a luta.
    void AplicarDificuldade()
    {
        switch (dificuldadeIA)
        {
            case DificuldadeIA.Facil:
                // Reage devagar e erra bastante — mas ERRA ATACANDO, mantendo o
                // combate vivo e dando aberturas claras pro jogador punir.
                tempoReacaoMin      = 0.32f;
                tempoReacaoMax      = 0.55f;
                chanceAcaoImprecisa = 0.38f;
                multCooldownAcao    = 1.30f;
                multDefesa          = 0.55f;
                usaCombo            = false;
                usaFinta            = false;
                usaEvasao           = true;  // tenta bloquear, mas com atraso e imprecisão
                capacidadeLeitura   = 0.12f;
                maxHitsCombo        = 1;     // não encadeia
                break;

            case DificuldadeIA.Medio:
                tempoReacaoMin      = 0.18f;
                tempoReacaoMax      = 0.32f;
                chanceAcaoImprecisa = 0.16f;
                multCooldownAcao    = 1.05f;
                multDefesa          = 0.85f;
                usaCombo            = true;
                usaFinta            = true;
                usaEvasao           = true;
                capacidadeLeitura   = 0.55f;
                maxHitsCombo        = 2;
                break;

            case DificuldadeIA.Dificil:
                // Reação quase imediata, erro raro, usa tudo: combo, finta, esquiva,
                // leitura de padrão, punição de abertura e gestão de energia.
                tempoReacaoMin      = 0.09f;
                tempoReacaoMax      = 0.17f;
                chanceAcaoImprecisa = 0.03f;
                multCooldownAcao    = 0.85f;
                multDefesa          = 1.15f;
                usaCombo            = true;
                usaFinta            = true;
                usaEvasao           = true;
                capacidadeLeitura   = 1.00f;
                maxHitsCombo        = 3;     // combo mais longo é privilégio do Difícil
                break;
        }

        // Ritmo das ações — único ajuste multiplicativo que sobrou, e é suave
        cooldownAtaque   *= multCooldownAcao;
        cooldownEspecial *= multCooldownAcao;
        cooldownUltimate *= multCooldownAcao;
    }

    // ── Ativação ──────────────────────────────────────────────────────────
    void DefinirAtivacaoInicial()
    {
        if (lutador == null) { iaAtiva = false; return; }

        if (!ativarAutomaticamentePeloModo)
        {
            iaAtiva = true;
            lutador.controladoPorIA = true;
            return;
        }

        string modoJogo = PlayerPrefs.GetString("ModoJogo", "PVP");

        if      (modoJogo == "PVC") iaAtiva = !lutador.jogador1;
        else if (modoJogo == "CVC") iaAtiva = true;
        else                         iaAtiva = false;

        lutador.controladoPorIA = iaAtiva;
    }
}
