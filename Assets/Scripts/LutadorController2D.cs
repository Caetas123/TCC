using System.Collections;
using UnityEngine;
using TMPro;

public class LutadorController2D : MonoBehaviour
{
    // ── Estados de animação — ordem = prioridade (maior = mais prioritário) ──
    public enum EstadoAnim
    {
        Idle = 0,
        Move = 1,
        Jump = 2,
        Defend = 3,
        Attack = 4,
        Special = 5,
        Ultimate = 6,
        Hit = 7,
        Death = 8
    }

    [Header("Identificação")]
    [Range(1, 2)] public int numeroJogador = 1;
    public bool jogador1 => numeroJogador == 1;

    [Header("Dados do personagem")]
    public DadosPersonagem dadosPersonagem;

    [Header("Estado atual")]
    public int vidaAtual;
    public float energiaAtual;

    [Header("Referências")]
    public Rigidbody2D rb;
    public SpriteRenderer spriteRenderer;
    public LutadorController2D oponente;

    [Header("Empurrão entre lutadores")]
    [Tooltip("Distância mínima que os dois lutadores podem chegar um do outro — abaixo disso, o empurrão entra em ação")]
    public float distanciaMinimaEntreLutadores = 2.0f;
    [Tooltip("Intensidade do empurrão ao ficarem mais próximos que a distância mínima")]
    public float forcaEmpurraoLutadores = 12f;
    public GameManagerLuta gameManager;

    [Header("Teclas atuais")]
    [SerializeField] private KeyCode teclaEsquerda;
    [SerializeField] private KeyCode teclaDireita;
    [SerializeField] private KeyCode teclaAtaque;
    [SerializeField] private KeyCode teclaEspecial;
    [SerializeField] private KeyCode teclaUltimate;
    [SerializeField] private KeyCode teclaDefender;
    [SerializeField] private KeyCode teclaInteracao;

    [Header("Controle de videogame")]
    [Tooltip("Deixe vazio para evitar conflito com o teclado.")]
    [SerializeField] private string eixoHorizontalControle = "";
    [SerializeField] private KeyCode botaoAtaqueControle = KeyCode.None;
    [SerializeField] private KeyCode botaoEspecialControle = KeyCode.None;
    [SerializeField] private KeyCode botaoUltimateControle = KeyCode.None;
    [SerializeField] private KeyCode botaoDefenderControle = KeyCode.None;
    [SerializeField] private float deadZoneAnalogico = 0.35f;

    [Header("Controle por IA")]
    public bool controladoPorIA = false;

    [Header("Áudio")]
    [Tooltip("AudioSource deste lutador (ataque, hit, pulo, etc.) — se não atribuído, busca/cria automaticamente")]
    public AudioSource audioSource;
    [Tooltip("AudioSource dedicado ao som de passos (loop) — separado do audioSource principal para não ter conflito de pitch/volume. Se não atribuído, cria automaticamente")]
    public AudioSource audioSourcePassos;

    [Header("Feedback de combate")]
    [Tooltip("Mostra dano e bloqueio diretamente sobre o alvo. Deixe ativo para facilitar a leitura dos golpes.")]
    public bool mostrarFeedbackCombate = true;
    public Color corFeedbackAcerto = new Color(1f, 0.9f, 0.25f, 1f);
    public Color corFeedbackCura = new Color(0.35f, 0.95f, 0.5f, 1f);
    public Color corFeedbackBloqueado = new Color(0.35f, 0.8f, 1f, 1f);
    public Color corFeedbackErro = new Color(1f, 0.35f, 0.35f, 1f);

    // ── Estado de jogo ─────────────────────────────────────────────────────
    private bool estaNoChao;
    private bool defendendo;
    private float movimento;
    private bool morreu;

    // ── Inputs IA ─────────────────────────────────────────────────────────
    private float movimentoIA;
    private bool defesaIA;
    private bool ataqueIASolicitado;
    private bool especialIASolicitado;
    private bool ultimateIASolicitado;

    // ── Sistema de animação ────────────────────────────────────────────────
    private EstadoAnim estadoAtual = EstadoAnim.Idle;
    private EstadoAnim estadoAnterior = EstadoAnim.Idle;
    private int frameAtual = 0;
    private float cronometroFrame = 0f;
    private bool animacaoUmaVezAtiva = false;
    private bool projetilTintaDisparadoNesteEspecial = false;
    private bool somPincelTocadoNesteEspecial = false;
    private bool paletaCriadaNesteUltimate = false;
    private bool frascosCarrieroArremessadosNesteUltimate = false;
    private AudioClip somPincelCurto;
    private AudioClip origemSomPincelCurto;

    // ── Controle de dano do ataque por frame ──────────────────────────────
    private enum FaseAtaque { Windup, Hit, FollowThrough }

    // ── Controle de sons ──────────────────────────────────────────────────
    private bool estavaMovendoAntes = false;   // detecta início/fim do movimento
    private bool estavaNoChaoBefore = false;    // detecta pouso
    private FaseAtaque faseAtaqueAtual = FaseAtaque.Windup;
    private bool danoJaAplicado = false;

    // ── Habilidade especial única (ex: salto+rachadura do Jamanta) ─────────
    // Enquanto true: ignora todo input (humano e IA) e a Update() de animação
    // não mexe em nada — a própria coroutine da habilidade controla tudo
    // (estado, frame, física) do início ao fim, sem o resto do script interferir.
    private bool emHabilidadeUnica = false;
    // Invalida o salto e suas coroutines filhas quando a luta troca de round.
    private int geracaoHabilidadeUnica;

    // Interação de cenário: enquanto o círculo de uso é concluído, o lutador
    // fica parado e os frames de pegar/levantar/preparar/arremessar/retornar
    // assumem temporariamente o SpriteRenderer principal.
    private bool emInteracaoObjeto = false;
    private SpriteRenderer rendererInteracao;
    private Coroutine rotinaInteracaoObjeto;
    private bool rendererAtivoAntesInteracao;

    // Pedaços de rachadura ainda na tela — destruídos todos juntos e rápido
    // quando a habilidade termina, em vez de cada um sumir sozinho depois de
    // um tempo longo e escalonado (ver DestruirRachadurasAtivas).
    private readonly System.Collections.Generic.List<GameObject> pedacosRachaduraAtivos = new System.Collections.Generic.List<GameObject>();

    // Detecta a transição pra Time.timeScale == 0 (pausa/fim de round), pra
    // parar os sons só uma vez nesse instante, não em todo frame pausado.
    private bool estavaPausadoAntes = false;

    // ── Especial alternável — Espada em Chamas (ex: Diego) ──────────────────
    // true enquanto o especial estiver ligado: troca os sprites de
    // Idle/Move/Jump/Defend/Attack pela variante em chamas (se configurada) e faz
    // o ataque básico aplicar queimação, além de drenar energia por segundo.
    private bool espadaEmChamasAtiva = false;

    // Queimação ativa NESTE lutador (aplicada pelo ataque em chamas do oponente).
    // Guardada aqui pra poder reiniciar a contagem se levar outro golpe em chamas
    // antes da anterior acabar, em vez de empilhar múltiplas queimações somando dano.
    private Coroutine rotinaQueimacao;
    private float tempoRestanteQueimacao;
    private float acumuladorDanoQueimacao;
    private int danoAtivoQueimacao;
    private readonly System.Collections.Generic.List<GameObject> particulasFogoAtivas = new System.Collections.Generic.List<GameObject>();

    public enum EfeitoCarriero { Nenhum, Fogo, Lentidao, Fraqueza }
    private EfeitoCarriero efeitoPreparadoCarriero;
    private bool bebendoEspecialCarriero;
    private float lentidaoAte, fraquezaAte, velocidadeAte, forcaAte, recargaAte;
    private SpriteRenderer losangoCarriero;
    private SpriteRenderer overlayCarriero;
    private static readonly Sprite[] spritesIconesCarriero = new Sprite[4];

    // ── Ultimate único — Raio com Recuo (ex: Jamanta) ────────────────────────
    // Somado à velocidade normal em FixedUpdate; RotinaRecuoUltimate decai isso
    // suavemente até 0 sozinha — não é um único impulso instantâneo (rb.AddForce
    // seria sobrescrito no próximo FixedUpdate de qualquer forma, já que
    // velocidadeX é recalculada do zero a cada frame).
    private float velocidadeRecuoX = 0f;

    // true entre o instante do disparo e o raio sumir da tela — AtualizarAnimacao()
    // usa isso pra congelar no frame de lançamento em vez de deixar a animação de
    // Ultimate terminar sozinha (só 7 frames, bem mais rápido que o raio fica
    // visível) e voltar o personagem a andar enquanto o próprio golpe ainda está
    // acontecendo na tela.
    private bool travandoUltimateAteRaioSumir = false;

    // Permite cancelar corretamente um ultimate quando o lutador é atingido.
    // Sem guardar essas referências, a animação era interrompida pelo Hit, mas
    // a coroutine continuava criando dano/efeito em segundo plano.
    private Coroutine rotinaUltimateAtiva;
    private Coroutine rotinaRaioUltimate;
    private Coroutine rotinaRecuoUltimate;
    private GameObject efeitoUltimateAtivo;

    void Start()
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManagerLuta>();

        CarregarTeclas();
        ConfigurarControlePadraoSeNecessario();
        AplicarDadosPersonagem();

        // Busca AudioSource automaticamente se não configurado
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f; // som 2D

        // AudioSource dedicado aos passos — separado do principal para o pitch/volume
        // dos passos não ser alterado por outros efeitos tocados enquanto anda (ataque, etc.)
        if (audioSourcePassos == null)
            audioSourcePassos = gameObject.AddComponent<AudioSource>();

        audioSourcePassos.playOnAwake = false;
        audioSourcePassos.spatialBlend = 0f;
        audioSourcePassos.loop = true;

        // Inscreve para receber aviso quando o jogador mexer nos sliders do AudioManager,
        // assim o som de passos (que fica em loop) é atualizado em tempo real
        if (AudioManager.Instance != null)
            AudioManager.Instance.OnVolumeChanged += AtualizarVolumeSomEmLoop;

        estaNoChao = true;
        estavaNoChaoBefore = true;
        estadoAtual = EstadoAnim.Idle;
        estadoAnterior = EstadoAnim.Idle;
        animacaoUmaVezAtiva = false;
    }

    void OnDestroy()
    {
        CancelarUltimateAtivo();
        CancelarHabilidadeUnica();
        LimparQueimacao();
        LimparEfeitosCarriero();
        if (somPincelCurto != null)
            Destroy(somPincelCurto);

        if (AudioManager.Instance != null)
            AudioManager.Instance.OnVolumeChanged -= AtualizarVolumeSomEmLoop;
    }

    void Update()
    {
        // BUG 24 — bloqueia inputs quando pausado
        if (Time.timeScale == 0f)
        {
            // O jogo pausou (fim de rodada/partida) — para todo som ainda tocando
            // (passos em loop, ataque, etc.) só UMA vez, na transição pra pausado.
            // Sem isso o Update inteiro parava de rodar aqui embaixo, mas o som
            // que já estava tocando continuava pra sempre.
            if (!estavaPausadoAntes)
            {
                PararTodosOsSons();
                estavaPausadoAntes = true;
            }
            return;
        }
        estavaPausadoAntes = false;

        if (morreu) return;

        if (emInteracaoObjeto)
        {
            movimento = 0f;
            defendendo = false;
            if (rb != null)
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        if (controladoPorIA)
            LerInputsIA();
        else
            LerInputsHumano();

        RecarregarEnergiaParado();
        DrenarEspadaEmChamasSeAtiva();
        VirarParaOponente();
        AtualizarAnimacao();
        AtualizarSons();
    }

    void LateUpdate()
    {
        if (spriteRenderer == null || morreu) return;
        if (efeitoPreparadoCarriero != EfeitoCarriero.Nenhum)
        {
            if (losangoCarriero == null)
            {
                GameObject objeto = new GameObject("IconeEfeitoCarriero");
                losangoCarriero = objeto.AddComponent<SpriteRenderer>();
                objeto.transform.localScale = Vector3.one;
            }
            losangoCarriero.sprite = ObterSpriteIconeCarriero(efeitoPreparadoCarriero);
            losangoCarriero.transform.position = new Vector3(spriteRenderer.bounds.center.x,
                spriteRenderer.bounds.max.y + 0.36f, transform.position.z);
            losangoCarriero.sortingLayerID = spriteRenderer.sortingLayerID;
            losangoCarriero.sortingOrder = spriteRenderer.sortingOrder + 3;
            losangoCarriero.color = Color.white;
            losangoCarriero.enabled = spriteRenderer.enabled;
        }
        else if (losangoCarriero != null) losangoCarriero.enabled = false;

        bool lento = Time.time < lentidaoAte;
        bool fraco = Time.time < fraquezaAte;
        if (lento || fraco)
        {
            if (overlayCarriero == null)
            {
                GameObject objeto = new GameObject("OverlayStatusCarriero");
                objeto.transform.SetParent(spriteRenderer.transform, false);
                overlayCarriero = objeto.AddComponent<SpriteRenderer>();
            }
            overlayCarriero.sprite = spriteRenderer.sprite;
            overlayCarriero.flipX = spriteRenderer.flipX;
            overlayCarriero.flipY = spriteRenderer.flipY;
            overlayCarriero.sortingLayerID = spriteRenderer.sortingLayerID;
            overlayCarriero.sortingOrder = spriteRenderer.sortingOrder + 1;
            overlayCarriero.color = lento ? new Color(0.48f, 0.20f, 0.72f, 0.42f)
                : new Color(0.48f, 0.50f, 0.54f, 0.48f);
            overlayCarriero.enabled = spriteRenderer.enabled;
        }
        else if (overlayCarriero != null) overlayCarriero.enabled = false;
    }

    static Sprite ObterSpriteIconeCarriero(EfeitoCarriero efeito)
    {
        int indice = (int)efeito;
        if (indice < 1 || indice > 3) return null;
        if (spritesIconesCarriero[indice] != null) return spritesIconesCarriero[indice];
        // Ícones pixelados: chama, ampulheta e escudo rachado. O símbolo
        // identifica o efeito também quando a cor não é distinguível.
        string[] desenho = efeito == EfeitoCarriero.Fogo ? new[]
        {
            ".....#.....", "....##.....", "...###.#...", "...#####...",
            "..######...", ".########..", "..#######..", "...#####...",
            "....###....", ".....#.....", "..........."
        } : efeito == EfeitoCarriero.Lentidao ? new[]
        {
            ".#########.", "..#######..", "...#####...", "....###....",
            ".....#.....", "....###....", "...#####...", "..#######..",
            ".#########.", "...........", "..........."
        } : new[]
        {
            "...#####...", "..#######..", ".#########.", ".####.####.",
            ".###..####.", "..##.####..", "..###.###..", "...##.##...",
            "....###....", ".....#.....", "..........."
        };
        const int tamanho = 15;
        const int ladoSimbolo = 11;
        Texture2D textura = new Texture2D(tamanho, tamanho, TextureFormat.RGBA32, false);
        textura.filterMode = FilterMode.Point;
        Color32[] pixels = new Color32[tamanho * tamanho];
        Color32 principal = efeito == EfeitoCarriero.Fogo ? new Color32(235, 53, 20, 255) :
            efeito == EfeitoCarriero.Lentidao ? new Color32(145, 62, 224, 255) :
            new Color32(170, 176, 185, 255);
        Color32 brilho = efeito == EfeitoCarriero.Fogo ? new Color32(255, 191, 48, 255) :
            efeito == EfeitoCarriero.Lentidao ? new Color32(208, 151, 255, 255) :
            new Color32(231, 234, 237, 255);
        for (int y = 0; y < tamanho; y++)
        for (int x = 0; x < tamanho; x++)
        {
            int distancia = Mathf.Abs(x - 7) + Mathf.Abs(y - 7);
            if (distancia <= 9)
                pixels[y * tamanho + x] = distancia >= 8 ? principal :
                    new Color32(16, 17, 27, 235);
            int sx = x - 2, sy = y - 2;
            if (sx < 0 || sx >= ladoSimbolo || sy < 0 || sy >= ladoSimbolo)
                continue;
            bool cheio = desenho[ladoSimbolo - 1 - sy][sx] == '#';
            if (cheio)
                pixels[y * tamanho + x] = sy > 5 ? brilho : principal;
        }
        textura.SetPixels32(pixels);
        textura.Apply(false, true);
        spritesIconesCarriero[indice] = Sprite.Create(textura, new Rect(0, 0, tamanho, tamanho),
            new Vector2(0.5f, 0.5f), 32f);
        return spritesIconesCarriero[indice];
    }

    void LimparEfeitosCarriero()
    {
        efeitoPreparadoCarriero = EfeitoCarriero.Nenhum;
        bebendoEspecialCarriero = false;
        lentidaoAte = fraquezaAte = velocidadeAte = forcaAte = recargaAte = 0f;
        if (losangoCarriero != null) Destroy(losangoCarriero.gameObject);
        if (overlayCarriero != null) Destroy(overlayCarriero.gameObject);
        losangoCarriero = null;
        overlayCarriero = null;
    }

    // Para o som de passos (loop) e qualquer efeito ainda tocando neste lutador —
    // usado quando o round/partida acaba (pausa) e ao morrer.
    void PararTodosOsSons()
    {
        if (audioSourcePassos != null) audioSourcePassos.Stop();
        if (audioSource != null) audioSource.Stop();
    }

    // ── Movimento por animação ──────────────────────────────────────────────
    // Centraliza a decisão de "quanto o personagem pode andar" em cada animação,
    // toda configurável por personagem via DadosPersonagem (podeSeMoverDuranteX +
    // multiplicadorMovimentoX). "Pode Se Mover" desligado = 0 (trava completa),
    // ligado = usa o multiplicador correspondente.
    //
    // Defesa usa o campo "defendendo" direto (não o estadoAtual) porque é a fonte
    // de verdade mais confiável de "está defendendo agora" — não depende de qual
    // frame de animação está tocando no instante exato.
    float ObterMultiplicadorMovimentoAtual()
    {
        if (defendendo)
            return dadosPersonagem.podeSeMoverDuranteDefesa ? dadosPersonagem.multiplicadorMovimentoDefesa : 0f;

        if (animacaoUmaVezAtiva)
        {
            switch (estadoAtual)
            {
                case EstadoAnim.Attack:
                    return dadosPersonagem.podeSeMoverDuranteAtaque ? dadosPersonagem.multiplicadorMovimentoAtaque : 0f;
                case EstadoAnim.Special:
                    return dadosPersonagem.podeSeMoverDuranteEspecial ? dadosPersonagem.multiplicadorMovimentoEspecial : 0f;
                case EstadoAnim.Ultimate:
                    return dadosPersonagem.podeSeMoverDuranteUltimate ? dadosPersonagem.multiplicadorMovimentoUltimate : 0f;
                case EstadoAnim.Hit:
                    return dadosPersonagem.podeSeMoverDuranteHit ? dadosPersonagem.multiplicadorMovimentoHit : 0f;
            }
        }

        return 1f; // Idle/Move/Jump — velocidade normal
    }

    void FixedUpdate()
    {
        if (morreu) return;
        if (rb == null || dadosPersonagem == null) return;

        if (emInteracaoObjeto)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        float velocidadeX = movimento * dadosPersonagem.velocidade;
        velocidadeX *= ObterMultiplicadorMovimentoAtual();
        if (Time.time < lentidaoAte) velocidadeX *= 0.7f;
        if (Time.time < velocidadeAte) velocidadeX *= 1.3f;

        // Recuo do ultimate único (ex: Jamanta) — soma-se por cima do movimento
        // normal, decaindo sozinho até 0 (ver RotinaRecuoUltimate). Fica ANTES do
        // empurrão entre lutadores de propósito: se o recuo jogar alguém pra dentro
        // do oponente, o empurrão abaixo ainda impede a sobreposição.
        velocidadeX += velocidadeRecuoX;

        // ── Empurrão entre lutadores ────────────────────────────────────────
        // Antes isso só ZERAVA a velocidade de quem tentava se aproximar demais —
        // um bloqueio duro, não um empurrão: o personagem simplesmente travava no
        // lugar e o oponente não reagia nada, mesmo em PVP. Agora os dois são
        // afastados de verdade quando ficam colados — cada instância deste script
        // roda essa mesma conta independentemente, então o resultado é simétrico:
        // os dois deslizam pra trás, como se estivessem se empurrando.
        if (oponente != null)
        {
            float dx = transform.position.x - oponente.transform.position.x;
            float distanciaX = Mathf.Abs(dx);

            // No ar os lutadores podem passar um por cima do outro. O empurrão
            // horizontal só vale quando os dois estão no chão; antes ele criava
            // uma parede invisível e prendia o jogador no canto.
            if (estaNoChao && oponente.estaNoChao &&
                distanciaX < distanciaMinimaEntreLutadores && distanciaX > 0.0001f)
            {
                float direcaoAfastamento = Mathf.Sign(dx);
                float penetracao = distanciaMinimaEntreLutadores - distanciaX;

                // Não deixa o movimento do jogador empurrar AINDA MAIS pra dentro do
                // oponente (continua impossível atravessar), mas se afastar continua livre
                bool indoParaDentro = velocidadeX != 0f && Mathf.Sign(velocidadeX) == -direcaoAfastamento;
                if (indoParaDentro) velocidadeX = 0f;

                // O empurrão em si: proporcional à sobreposição, soma-se ao movimento —
                // é isso que efetivamente separa os dois, inclusive quando o overlap vem
                // de knockback/spawn, não só de andar um em direção ao outro
                velocidadeX += direcaoAfastamento * penetracao * forcaEmpurraoLutadores;
            }
        }

        rb.linearVelocity = new Vector2(velocidadeX, rb.linearVelocity.y);
    }
    // ── Setup ──────────────────────────────────────────────────────────────
    public void AplicarDadosPersonagem()
    {
        CancelarHabilidadeUnica();
        if (dadosPersonagem == null) return;

        ProjetilTintaEspecial.LimparTodos();
        PaletaUltimateRenata.LimparTodos();
        FrascoUltimateCarriero.LimparTodos();
        CancelarUltimateAtivo();
        CancelarInteracaoObjeto();
        // Uma recarga de scripts durante o Play Mode pode destruir o visual
        // temporário do arremesso e deixar o SpriteRenderer principal oculto.
        if (spriteRenderer != null) spriteRenderer.enabled = true;
        LimparQueimacao();
        LimparEfeitosCarriero();
        AIControllerLuta ia = GetComponent<AIControllerLuta>();
        if (ia != null) ia.ResetarParaNovaPartida();
        vidaAtual = dadosPersonagem.vidaMax;
        // Energia começa zerada: o ataque básico espera a primeira recarga curta;
        // Especial e Ultimate continuam exigindo mais energia.
        energiaAtual = 0f;
        morreu = false;
        espadaEmChamasAtiva = false;
        velocidadeRecuoX = 0f;
        travandoUltimateAteRaioSumir = false;
        estadoAtual = EstadoAnim.Idle;
        estadoAnterior = EstadoAnim.Idle;
        frameAtual = 0;
        cronometroFrame = 0f;
        animacaoUmaVezAtiva = false;
        // Aplica o primeiro frame do Idle imediatamente
        AplicarPrimeiroFrame(dadosPersonagem.framesIdle, dadosPersonagem.spriteCorpo);
    }

    void AplicarPrimeiroFrame(Sprite[] frames, Sprite fallback)
    {
        if (spriteRenderer == null) return;
        if (frames != null && frames.Length > 0 && frames[0] != null)
            spriteRenderer.sprite = frames[0];
        else if (fallback != null)
            spriteRenderer.sprite = fallback;
    }

    public void ResetarParaNovoRound()
    {
        CancelarHabilidadeUnica();
        if (dadosPersonagem == null) return;

        ProjetilTintaEspecial.LimparTodos();
        PaletaUltimateRenata.LimparTodos();
        FrascoUltimateCarriero.LimparTodos();
        CancelarUltimateAtivo();
        CancelarInteracaoObjeto();
        if (spriteRenderer != null) spriteRenderer.enabled = true;
        LimparQueimacao();
        LimparEfeitosCarriero();
        AIControllerLuta ia = GetComponent<AIControllerLuta>();
        if (ia != null) ia.ResetarParaNovoRound();
        vidaAtual = dadosPersonagem.vidaMax;
        // Mesma regra do início da luta: cada round novo também começa sem energia.
        energiaAtual = 0f;
        movimento = 0f;
        defendendo = false;
        morreu = false;
        // Os spawns da luta ficam no chão. Começar assim evita um frame de
        // animação aérea/stale sprite antes da primeira colisão do novo round;
        // se o spawn estiver no ar, OnCollisionExit2D corrige no frame seguinte.
        estaNoChao = true;
        espadaEmChamasAtiva = false;
        velocidadeRecuoX = 0f;
        travandoUltimateAteRaioSumir = false;
        movimentoIA = 0f;
        defesaIA = false;
        ataqueIASolicitado = false;
        especialIASolicitado = false;
        ultimateIASolicitado = false;

        // Reseta animação para Idle
        estadoAtual = EstadoAnim.Idle;
        estadoAnterior = EstadoAnim.Idle;
        frameAtual = 0;
        cronometroFrame = 0f;
        animacaoUmaVezAtiva = false;
        faseAtaqueAtual = FaseAtaque.Windup;
        danoJaAplicado = false;

        AplicarPrimeiroFrame(dadosPersonagem.framesIdle, dadosPersonagem.spriteCorpo);

        if (rb != null) rb.linearVelocity = Vector2.zero;
        enabled = true;
    }

    public void TravarLutador()
    {
        PaletaUltimateRenata.LimparTodos();
        ProjetilTintaEspecial.LimparTodos();
        FrascoUltimateCarriero.LimparTodos();
        CancelarUltimateAtivo();
        CancelarInteracaoObjeto();
        CancelarHabilidadeUnica();
        LimparEfeitosCarriero();
        movimento = 0f;
        defendendo = false;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        enabled = false;
    }

    public string ObterNomeExibicao()
    {
        string prefixo = numeroJogador == 1 ? "Player 1 - " : "Player 2 - ";
        string nome = dadosPersonagem != null ? dadosPersonagem.nomePersonagem : "Unknown";
        return prefixo + nome;
    }

    // ── Teclas ────────────────────────────────────────────────────────────
    // Chamado publicamente pelo ControleManager assim que uma tecla é remapeada
    // e salva no PlayerPrefs — sem isso, remapear controle NO MEIO DE UMA LUTA
    // (o ControleManager mora dentro de cena1/cena2, acessível pelo pause) salvava
    // certinho, mas o lutador já em cena continuava com a tecla antiga: CarregarTeclas
    // só rodava uma vez, no Start(), então nada recarregava o novo valor em memória.
    public void RecarregarTeclas() => CarregarTeclas();

    void CarregarTeclas()
    {
        if (numeroJogador == 1)
        {
            teclaEsquerda = StringParaKeyCodeSeguro("P1_Esquerda", KeyCode.A);
            teclaDireita = StringParaKeyCodeSeguro("P1_Direita", KeyCode.D);
            teclaAtaque = StringParaKeyCodeSeguro("P1_Ataque", KeyCode.F);
            teclaEspecial = StringParaKeyCodeSeguro("P1_Especial", KeyCode.G);
            teclaUltimate = StringParaKeyCodeSeguro("P1_Ultimate", KeyCode.H);
            teclaDefender = StringParaKeyCodeSeguro("P1_Defender", KeyCode.S);
            teclaInteracao = CarregarTeclaInteracao("P1_Interacao", KeyCode.Q);
        }
        else
        {
            teclaEsquerda = StringParaKeyCodeSeguro("P2_Esquerda", KeyCode.LeftArrow);
            teclaDireita = StringParaKeyCodeSeguro("P2_Direita", KeyCode.RightArrow);
            teclaAtaque = StringParaKeyCodeSeguro("P2_Ataque", KeyCode.K);
            teclaEspecial = StringParaKeyCodeSeguro("P2_Especial", KeyCode.L);
            teclaUltimate = StringParaKeyCodeSeguro("P2_Ultimate", KeyCode.M);
            teclaDefender = StringParaKeyCodeSeguro("P2_Defender", KeyCode.DownArrow);
            teclaInteracao = CarregarTeclaInteracao("P2_Interacao", KeyCode.O);
        }
    }

    void ConfigurarControlePadraoSeNecessario()
    {
        if (botaoDefenderControle == KeyCode.None) botaoDefenderControle = numeroJogador == 1 ? KeyCode.Joystick1Button1 : KeyCode.Joystick2Button1;
        if (botaoAtaqueControle == KeyCode.None) botaoAtaqueControle = numeroJogador == 1 ? KeyCode.Joystick1Button2 : KeyCode.Joystick2Button2;
        if (botaoEspecialControle == KeyCode.None) botaoEspecialControle = numeroJogador == 1 ? KeyCode.Joystick1Button3 : KeyCode.Joystick2Button3;
        if (botaoUltimateControle == KeyCode.None) botaoUltimateControle = numeroJogador == 1 ? KeyCode.Joystick1Button4 : KeyCode.Joystick2Button4;
    }

    KeyCode StringParaKeyCodeSeguro(string chave, KeyCode padrao)
    {
        string valor = PlayerPrefs.GetString(chave, padrao.ToString());
        if (string.IsNullOrWhiteSpace(valor)) return padrao;
        try { return (KeyCode)System.Enum.Parse(typeof(KeyCode), valor); }
        catch { Debug.LogWarning("Tecla inválida em " + chave + ": " + valor); return padrao; }
    }

    KeyCode CarregarTeclaInteracao(string chave, KeyCode padrao)
    {
        KeyCode tecla = StringParaKeyCodeSeguro(chave, padrao);

        // A interação usava E/CTRL em versões anteriores. Migra esses valores
        // para letras únicas, sem obrigar o jogador a combinar teclas.
        if (tecla == KeyCode.E || tecla == KeyCode.LeftControl ||
            tecla == KeyCode.RightControl || tecla == KeyCode.None)
        {
            PlayerPrefs.SetString(chave, padrao.ToString());
            PlayerPrefs.Save();
            return padrao;
        }

        return tecla;
    }

    // ── Inputs ────────────────────────────────────────────────────────────
    void LerInputsHumano()
    {
        if (emHabilidadeUnica)
        {
            movimento = 0f;
            defendendo = false;
            return;
        }

        // Bloqueia a LEITURA de movimento (trava e ignora novas teclas) durante
        // Special/Ultimate SÓ SE o personagem estiver configurado pra não se mover
        // nessas animações (dadosPersonagem.podeSeMoverDuranteEspecial/Ultimate).
        // O Attack (ataque básico) NUNCA entra aqui: ele sempre lê teclas novas
        // normalmente durante a animação (senão, se o ataque começasse parado, uma
        // tecla de andar pressionada DEPOIS nunca seria lida até o ataque acabar —
        // só funcionava se já estivesse andando ANTES do ataque começar). A redução
        // de velocidade durante o Attack é aplicada depois, no FixedUpdate.
        bool travaEspecial  = dadosPersonagem == null || !dadosPersonagem.podeSeMoverDuranteEspecial;
        bool travaUltimate  = dadosPersonagem == null || !dadosPersonagem.podeSeMoverDuranteUltimate;
        bool bloqueado = animacaoUmaVezAtiva &&
                         ((estadoAtual == EstadoAnim.Special  && travaEspecial) ||
                          (estadoAtual == EstadoAnim.Ultimate && travaUltimate));

        if (!bloqueado)
        {
            movimento = 0f;
            float movTeclado = 0f;
            float movControle = 0f;

            if (Input.GetKey(teclaEsquerda)) movTeclado = -1f;
            if (Input.GetKey(teclaDireita)) movTeclado = 1f;

            float valorAxis = LerAxisComSeguranca(eixoHorizontalControle);
            if (!string.IsNullOrWhiteSpace(eixoHorizontalControle) && Mathf.Abs(valorAxis) >= deadZoneAnalogico)
                movControle = Mathf.Sign(valorAxis);

            movimento = Mathf.Abs(movControle) > 0.01f ? movControle : movTeclado;
        }

        bool defTeclado = Input.GetKey(teclaDefender);
        bool defControle = botaoDefenderControle != KeyCode.None && Input.GetKey(botaoDefenderControle);
        defendendo = defTeclado || defControle;

        bool pressionouAtaque = Input.GetKeyDown(teclaAtaque) ||
                                (botaoAtaqueControle != KeyCode.None && Input.GetKeyDown(botaoAtaqueControle));
        if (pressionouAtaque) AtaqueNormal();

        bool pressionouEspecial = Input.GetKeyDown(teclaEspecial) ||
                                  (botaoEspecialControle != KeyCode.None && Input.GetKeyDown(botaoEspecialControle));
        if (pressionouEspecial) AtaqueEspecial();

        bool pressionouUltimate = Input.GetKeyDown(teclaUltimate) ||
                                  (botaoUltimateControle != KeyCode.None && Input.GetKeyDown(botaoUltimateControle));
        if (pressionouUltimate) AtaqueUltimate();
    }

    float LerAxisComSeguranca(string nomeAxis)
    {
        if (string.IsNullOrWhiteSpace(nomeAxis)) return 0f;
        try { return Input.GetAxisRaw(nomeAxis); }
        catch { return 0f; }
    }

    void LerInputsIA()
    {
        if (emHabilidadeUnica)
        {
            movimento = 0f;
            defendendo = false;
            IA_LimparComandos();
            return;
        }

        // Mesma trava do jogador humano — sem isso, a IA nunca era impedida de andar
        // durante Special/Ultimate genéricos (só travava no Especial Única tipo Jamanta).
        bool travaEspecialIA = dadosPersonagem == null || !dadosPersonagem.podeSeMoverDuranteEspecial;
        bool travaUltimateIA = dadosPersonagem == null || !dadosPersonagem.podeSeMoverDuranteUltimate;
        bool bloqueadoIA = animacaoUmaVezAtiva &&
                           ((estadoAtual == EstadoAnim.Special  && travaEspecialIA) ||
                            (estadoAtual == EstadoAnim.Ultimate && travaUltimateIA));

        movimento = bloqueadoIA ? 0f : Mathf.Clamp(movimentoIA, -1f, 1f);
        defendendo = defesaIA;

        if (ataqueIASolicitado) AtaqueNormal();
        if (especialIASolicitado) AtaqueEspecial();
        if (ultimateIASolicitado) AtaqueUltimate();

        ataqueIASolicitado = false;
        especialIASolicitado = false;
        ultimateIASolicitado = false;
    }

    // ── Ações de combate ──────────────────────────────────────────────────
    // Impede cancelar Ataque/Especial/Ultimate um no outro no meio da animação —
    // sem isso, dava pra encadear Ataque -> cancela pra Especial -> assim que
    // possível cancela de volta pra Ataque, batendo repetidamente sem nunca esperar
    // a recuperação normal de nenhum dos dois (dano sem delay, infinito). Levar um
    // Hit continua interrompendo normalmente — só não dá pra cancelar POR VONTADE
    // PRÓPRIA num golpe pra outro.
    //
    // Também bloqueia iniciar golpe durante o próprio Hit (EstaLevandoHit()): antes
    // só checava Attack/Special/Ultimate, então apertar ataque enquanto tomava dano
    // gastava energia à toa — a animação nem saía do lugar (Hit tem prioridade maior
    // e barra a troca de estado em IniciarAnimacaoUmaVez), mas o custo em energia já
    // tinha sido debitado antes dessa checagem.
    bool EmAcaoOfensiva()
    {
        return animacaoUmaVezAtiva &&
               (estadoAtual == EstadoAnim.Attack ||
                estadoAtual == EstadoAnim.Special ||
                estadoAtual == EstadoAnim.Ultimate ||
                estadoAtual == EstadoAnim.Hit);
    }

    void RecarregarEnergiaParado()
    {
        if (dadosPersonagem == null) return;
        // Parado recarrega na velocidade total. Andando continua recarregando,
        // mas pela metade, para não obrigar o jogador a ficar imóvel.
        // A espada em chamas continua sendo exceção porque já possui dreno.
        if (espadaEmChamasAtiva || defendendo || !estaNoChao)
            return;

        float multiplicador = Mathf.Abs(movimento) > 0.01f ? 0.5f : 1f;

        if (Time.time < recargaAte) multiplicador *= 1.3f;
        energiaAtual += dadosPersonagem.velocidadeRecargaEnergia * multiplicador * Time.deltaTime;
        energiaAtual = Mathf.Clamp(energiaAtual, 0f, dadosPersonagem.energiaMax);
    }

    void AtaqueNormal()
    {
        if (oponente == null || dadosPersonagem == null || morreu) return;
        // Não dá pra atacar segurando o bloqueio — sem isso, apertar ataque
        // enquanto defende trocava a pose de Defend por Attack de verdade (a
        // animação nem tinha prioridade sobre Defend, já que Defend não passa
        // por animacaoUmaVezAtiva), fazendo a defesa "sumir e voltar ao normal"
        // assim que o ataque acabasse. Tem que soltar o bloqueio antes de atacar.
        if (defendendo) return;
        if (EmAcaoOfensiva()) return;
        float custo = Mathf.Max(0f, dadosPersonagem.custoAtaque);
        if (energiaAtual < custo)
        {
            MostrarIndicadorEnergiaInsuficiente(custo);
            return;
        }
        energiaAtual = Mathf.Clamp(energiaAtual - custo, 0f, dadosPersonagem.energiaMax);
        faseAtaqueAtual = FaseAtaque.Windup;
        danoJaAplicado = false;
        TocarSom(
            dadosPersonagem.somAtaqueInicio,
            dadosPersonagem.volumeAtaqueInicio
        );
        IniciarAnimacaoUmaVez(EstadoAnim.Attack);
    }

    void AplicarDanoAtaquePorFrame()
    {
        if (oponente == null || dadosPersonagem == null) return;
        if (danoJaAplicado) return;

        switch (faseAtaqueAtual)
        {
            case FaseAtaque.Windup:
                // Sem hitbox — apenas animação de preparação
                break;

            case FaseAtaque.Hit:
                float distHit = Vector2.Distance(transform.position, oponente.transform.position);
                if (EstaDentroDoAlcance(dadosPersonagem.alcanceAtaque))
                {
                    oponente.ReceberDano(dadosPersonagem.danoAtaque, this);
                    AplicarQueimacaoSeEspadaEmChamas();
                    AplicarEfeitoPreparadoCarriero();
                    TocarSom(
                        dadosPersonagem.somAtaqueImpacto,
                        dadosPersonagem.volumeAtaqueImpacto
                    );
                }
                danoJaAplicado = true;
                break;

            case FaseAtaque.FollowThrough:
                float alcanceFollowThrough = dadosPersonagem.alcanceAtaqueFollowThrough > 0f
                    ? dadosPersonagem.alcanceAtaqueFollowThrough
                    : dadosPersonagem.alcanceAtaque;
                if (EstaDentroDoAlcance(alcanceFollowThrough))
                {
                    oponente.ReceberDano(Mathf.RoundToInt(dadosPersonagem.danoAtaque * 0.5f), this);
                    AplicarQueimacaoSeEspadaEmChamas();
                    AplicarEfeitoPreparadoCarriero();
                    TocarSom(
                        dadosPersonagem.somAtaqueImpacto,
                        dadosPersonagem.volumeAtaqueImpacto
                    );
                }
                danoJaAplicado = true;
                break;
        }
    }

    bool EstaDentroDoAlcance(float alcance)
    {
        if (oponente == null || oponente == this)
            return false;

        float distanciaHorizontal = Mathf.Abs(transform.position.x - oponente.transform.position.x);
        float distanciaVertical = Mathf.Abs(transform.position.y - oponente.transform.position.y);
        return distanciaHorizontal <= alcance && distanciaVertical <= 2.5f;
    }

    public void MostrarFeedbackCombate(string texto, Color cor)
    {
        if (!mostrarFeedbackCombate || string.IsNullOrEmpty(texto))
            return;

        GameObject objeto = new GameObject("FeedbackCombate");
        objeto.transform.position = transform.position + Vector3.up * 1.5f;

        TextMeshPro textoTMP = objeto.AddComponent<TextMeshPro>();
        textoTMP.text = texto;
        textoTMP.fontSize = 2.2f;
        textoTMP.alignment = TextAlignmentOptions.Center;
        textoTMP.color = cor;
        textoTMP.fontStyle = FontStyles.Bold;
        textoTMP.sortingLayerID = spriteRenderer != null ? spriteRenderer.sortingLayerID : 0;
        textoTMP.sortingOrder = (spriteRenderer != null ? spriteRenderer.sortingOrder : 0) + 50;

        // A rotina pode parar quando o lutador é desativado ao fim do round.
        Destroy(objeto, 0.7f);
        StartCoroutine(AnimarFeedbackCombate(objeto, textoTMP));
    }

    IEnumerator AnimarFeedbackCombate(GameObject objeto, TextMeshPro textoTMP)
    {
        const float duracao = 0.55f;
        float tempo = 0f;
        Vector3 origem = objeto.transform.position;
        Color cor = textoTMP.color;

        while (tempo < duracao && objeto != null)
        {
            tempo += Time.deltaTime;
            float progresso = Mathf.Clamp01(tempo / duracao);
            objeto.transform.position = origem + Vector3.up * (0.65f * progresso);
            textoTMP.color = new Color(cor.r, cor.g, cor.b, 1f - progresso);
            yield return null;
        }

        if (objeto != null)
            Destroy(objeto);
    }

    // Espada em chamas ativa (ver AlternarEspadaEmChamas) faz o ataque básico
    // também queimar quem levou o golpe. A queimação nunca é bloqueada — só a
    // duração encolhe se o alvo estava defendendo no instante do impacto.
    void AplicarQueimacaoSeEspadaEmChamas()
    {
        if (!espadaEmChamasAtiva || oponente == null || oponente.EstaMorto()) return;

        bool oponenteDefendendo = oponente.EstaDefendendo();
        float duracao = oponenteDefendendo
            ? dadosPersonagem.duracaoQueimacaoDefendendo
            : dadosPersonagem.duracaoQueimacao;

        oponente.AplicarQueimadura(dadosPersonagem.danoQueimacaoPorSegundo, duracao);
    }

    void AtaqueEspecial()
    {
        if (oponente == null || dadosPersonagem == null || morreu) return;

        if (dadosPersonagem.usaEspecialCarriero)
        {
            AtivarEspecialCarriero();
            return;
        }

        // Especial alternável (ex: espada em chamas do Diego): não é "toca uma vez e
        // acaba" como os outros — é liga/desliga. Sai ANTES do gate EmAcaoOfensiva()
        // de propósito: ligar/desligar não deve depender de estar no meio de outra
        // animação de golpe, é só uma troca de estado + sprite, não uma ação ofensiva
        // nova em si.
        if (dadosPersonagem.especialAlternavelComQueimadura)
        {
            AlternarEspadaEmChamas();
            return;
        }

        // Mesma regra do ataque básico: não dá pra soltar um golpe "toca uma vez"
        // (troca a pose de Defend por Special) enquanto segura o bloqueio.
        if (defendendo) return;
        if (EmAcaoOfensiva()) return;
        if (!PodeUsarEspecial())
        {
            MostrarIndicadorEnergiaInsuficiente(ObterCustoEspecial());
            return;
        }
        if (dadosPersonagem.spriteRachadura != null && emHabilidadeUnica) return;
        // O custo é da execução do golpe, mesmo quando o adversário está fora
        // do alcance e a animação termina sem acertar.
        GastarEnergiaEspecial();

        // Personagem com spriteRachadura configurado usa o golpe único (salto alto +
        // rachaduras no chão) em vez do especial padrão de dano à distância.
        if (dadosPersonagem.spriteRachadura != null)
        {
            StartCoroutine(EspecialSaltoRachadura());
            return;
        }

        if (dadosPersonagem.usaProjetilTintaEspecial)
        {
            IniciarAnimacaoUmaVez(EstadoAnim.Special);
            return;
        }

        float distancia = Vector2.Distance(transform.position, oponente.transform.position);
        if (distancia <= dadosPersonagem.alcanceEspecial)
            oponente.ReceberDano(dadosPersonagem.danoEspecial, this);

        TocarSom(
            dadosPersonagem.somEspecial,
            dadosPersonagem.volumeEspecial
        );
        IniciarAnimacaoUmaVez(EstadoAnim.Special);
    }

    void AtivarEspecialCarriero()
    {
        if (defendendo || EmAcaoOfensiva()) return;
        if (efeitoPreparadoCarriero == EfeitoCarriero.Nenhum)
        {
            if (!PodeUsarEspecial())
            {
                MostrarIndicadorEnergiaInsuficiente(ObterCustoEspecial());
                return;
            }
            GastarEnergiaEspecial();
            efeitoPreparadoCarriero = (EfeitoCarriero)Random.Range(1, 4);
            bebendoEspecialCarriero = false;
        }
        else
        {
            // O segundo toque consome o efeito sem cobrar energia novamente.
            EfeitoCarriero consumido = efeitoPreparadoCarriero;
            efeitoPreparadoCarriero = EfeitoCarriero.Nenhum;
            float ate = Time.time + 8f;
            if (consumido == EfeitoCarriero.Fogo) recargaAte = ate;
            else if (consumido == EfeitoCarriero.Lentidao) velocidadeAte = ate;
            else if (consumido == EfeitoCarriero.Fraqueza) forcaAte = ate;
            bebendoEspecialCarriero = true;
        }
        TocarSom(dadosPersonagem.somEspecial, dadosPersonagem.volumeEspecial);
        IniciarAnimacaoUmaVez(EstadoAnim.Special);
    }

    void AplicarEfeitoPreparadoCarriero()
    {
        if (efeitoPreparadoCarriero == EfeitoCarriero.Nenhum || oponente == null)
            return;
        EfeitoCarriero consumido = efeitoPreparadoCarriero;
        efeitoPreparadoCarriero = EfeitoCarriero.Nenhum;
        if (oponente.EstaMorto()) return;
        oponente.AplicarEfeitoFrascoCarriero(consumido, 8f,
            Mathf.Max(1, dadosPersonagem.danoQueimacaoPorSegundo));
    }

    public void AplicarEfeitoFrascoCarriero(EfeitoCarriero efeito, float duracao, int danoFogoPorSegundo)
    {
        if (morreu || efeito == EfeitoCarriero.Nenhum) return;
        float ate = Time.time + Mathf.Max(0f, duracao);
        if (efeito == EfeitoCarriero.Fogo)
            AplicarQueimadura(Mathf.Max(1, danoFogoPorSegundo), duracao);
        else if (efeito == EfeitoCarriero.Lentidao)
            lentidaoAte = Mathf.Max(lentidaoAte, ate);
        else if (efeito == EfeitoCarriero.Fraqueza)
            fraquezaAte = Mathf.Max(fraquezaAte, ate);
    }

    // ── Especial alternável — Espada em Chamas (ex: Diego) ──────────────────
    void AlternarEspadaEmChamas()
    {
        if (espadaEmChamasAtiva)
        {
            DesativarEspadaEmChamas();
            return;
        }

        float custoAtivacao = dadosPersonagem.custoAtivarEspecialAlternavel / 100f * dadosPersonagem.energiaMax;
        if (energiaAtual < custoAtivacao)
        {
            MostrarIndicadorEnergiaInsuficiente(custoAtivacao);
            return;
        }

        energiaAtual -= custoAtivacao;
        energiaAtual = Mathf.Clamp(energiaAtual, 0f, dadosPersonagem.energiaMax);
        espadaEmChamasAtiva = true;

        TocarSom(
            dadosPersonagem.somEspecial,
            dadosPersonagem.volumeEspecial
        );
    }

    void DesativarEspadaEmChamas()
    {
        espadaEmChamasAtiva = false;
    }

    // Drena energia por segundo enquanto o especial estiver ativo, chamado todo
    // Update() (independe de estado/animação — roda em paralelo a qualquer coisa
    // que o personagem esteja fazendo). Desativa sozinho ao zerar a energia.
    void DrenarEspadaEmChamasSeAtiva()
    {
        if (!espadaEmChamasAtiva || dadosPersonagem == null) return;

        float dreno = dadosPersonagem.drenoPorSegundoEspecialAlternavel / 100f * dadosPersonagem.energiaMax * Time.deltaTime;
        energiaAtual -= dreno;

        if (energiaAtual <= 0f)
        {
            energiaAtual = 0f;
            espadaEmChamasAtiva = false;
        }
    }

    // Cor de "pegando fogo" — tingimento alaranjado aplicado enquanto a
    // queimação estiver ativa, revertido pra branco (cor normal) ao terminar.
    private static readonly Color CorQueimando = new Color(1f, 0.55f, 0.25f);

    // Chamada pelo ATACANTE no oponente que acabou de ser acertado por um golpe com
    // a espada em chamas. A queimação em si nunca é reduzida pela defesa — só a
    // DURAÇÃO é mais curta se o alvo estava defendendo no instante do impacto (ver
    // AplicarDanoAtaquePorFrame). Reinicia a contagem em vez de empilhar se já
    // estiver queimando — assim golpes seguidos não somam dano por segundo.
    public void AplicarQueimadura(int danoPorSegundo, float duracao)
    {
        if (morreu || danoPorSegundo <= 0 || duracao <= 0f) return;
        // Golpes seguintes renovam a duração, mas preservam o relógio do dano.
        // Reiniciar a coroutine a cada ataque impedia o primeiro tick de 1 s.
        tempoRestanteQueimacao = duracao;
        danoAtivoQueimacao = danoPorSegundo;
        if (spriteRenderer != null) spriteRenderer.color = CorQueimando;
        if (rotinaQueimacao == null)
        {
            if (dadosPersonagem != null)
                TocarSom(dadosPersonagem.somAoPegarFogo, dadosPersonagem.volumeHit * 2.5f);
            rotinaQueimacao = StartCoroutine(RotinaQueimacao());
        }
    }

    // Cancela completamente o efeito antes de trocar de round, personagem ou
    // reiniciar a queimadura. As partículas são independentes do lutador e
    // podem ficar congeladas quando o round pausa, então também precisam sumir.
    void LimparQueimacao()
    {
        if (rotinaQueimacao != null)
        {
            StopCoroutine(rotinaQueimacao);
            rotinaQueimacao = null;
        }
        tempoRestanteQueimacao = 0f;
        acumuladorDanoQueimacao = 0f;
        danoAtivoQueimacao = 0;

        if (spriteRenderer != null)
            spriteRenderer.color = Color.white;

        for (int i = 0; i < particulasFogoAtivas.Count; i++)
        {
            if (particulasFogoAtivas[i] != null)
                Destroy(particulasFogoAtivas[i]);
        }
        particulasFogoAtivas.Clear();
    }

    // Enquanto durar: tingido de laranja + partículas de fogo saindo dele (pra
    // deixar claro que ele está realmente pegando fogo, não só perdendo vida
    // sem motivo visível), e ainda aplica o dano por segundo de sempre. Cor e
    // partículas somem juntas quando a queimação acaba.
    IEnumerator RotinaQueimacao()
    {
        const float intervaloParticula = 0.12f;
        float acumuladorParticula = 0f;

        while (tempoRestanteQueimacao > 0f && !morreu)
        {
            float dt = Time.deltaTime;
            tempoRestanteQueimacao -= dt;
            acumuladorDanoQueimacao += dt;
            acumuladorParticula += dt;

            if (acumuladorParticula >= intervaloParticula)
            {
                acumuladorParticula -= intervaloParticula;
                CriarParticulaFogo();
            }

            while (acumuladorDanoQueimacao >= 1f && !morreu)
            {
                acumuladorDanoQueimacao -= 1f;
                AplicarDanoQueimacaoTick(danoAtivoQueimacao);
            }

            yield return null;
        }

        rotinaQueimacao = null;
        LimparQueimacao();
    }

    // Partícula de fogo saindo do personagem queimando — mesma técnica da
    // partícula branca da rachadura (quadrado gerado na hora), só que tingida de
    // vermelho/laranja e subindo (fogo sobe) em vez de cair com gravidade.
    void CriarParticulaFogo()
    {
        Sprite spriteParticula = ObterSpriteParticulaBranca();
        string layerPersonagem = spriteRenderer != null ? spriteRenderer.sortingLayerName : "Default";
        int ordemPersonagem = spriteRenderer != null ? spriteRenderer.sortingOrder : 0;
        float alturaPersonagem = AlturaRealDoLutador();

        GameObject p = new GameObject("ParticulaFogo");
        p.transform.position = transform.position + new Vector3(
            Random.Range(-0.2f, 0.2f) * EscalaVisualDoLutador(),
            Random.Range(0.1f, alturaPersonagem),
            0f);

        SpriteRenderer sr = p.AddComponent<SpriteRenderer>();
        sr.sprite = spriteParticula;
        sr.color = Random.value < 0.5f
            ? new Color(1f, 0.35f, 0.1f)   // vermelho-alaranjado
            : new Color(1f, 0.65f, 0.15f); // laranja mais claro
        sr.sortingLayerName = layerPersonagem;
        sr.sortingOrder = ordemPersonagem + 10;
        p.transform.localScale = Vector3.one * Random.Range(0.15f, 0.3f) * EscalaVisualDoLutador();
        particulasFogoAtivas.Add(p);

        Vector2 velocidadeInicial = new Vector2(Random.Range(-0.5f, 0.5f), Random.Range(1.5f, 3f));
        StartCoroutine(AnimarParticulaFogo(p, sr, velocidadeInicial));
    }

    // Sobe e esmaece — diferente da partícula da rachadura (que cai com
    // gravidade, feito estilhaço), fogo sobe e vai sumindo aos poucos.
    IEnumerator AnimarParticulaFogo(GameObject obj, SpriteRenderer sr, Vector2 velocidade)
    {
        const float tempoVida = 0.5f;
        float t = 0f;
        Color corInicial = sr.color;

        while (t < tempoVida && obj != null)
        {
            obj.transform.position += (Vector3)(velocidade * Time.deltaTime);
            float progresso = t / tempoVida;
            sr.color = new Color(corInicial.r, corInicial.g, corInicial.b, corInicial.a * (1f - progresso));
            t += Time.deltaTime;
            yield return null;
        }

        if (obj != null) Destroy(obj);
        particulasFogoAtivas.Remove(obj);
    }

    // Dano de queimação é aplicado direto na vida, sem passar pela redução de
    // defesa de ReceberDano (a queimação "não pode ser defendida") e sem disparar
    // a animação de Hit a cada tick — senão o personagem ficaria travado em
    // stagger constante enquanto queimasse, em vez de continuar lutando normalmente.
    void AplicarDanoQueimacaoTick(int dano)
    {
        if (morreu) return;

        int vidaAntes = vidaAtual;
        vidaAtual = Mathf.Max(0, vidaAtual - Mathf.Max(0, dano));
        int danoAplicado = vidaAntes - vidaAtual;
        if (danoAplicado > 0)
            MostrarFeedbackCombate("-" + danoAplicado, new Color(1f, 0.55f, 0.18f, 1f));

        if (vidaAtual <= 0)
            Morrer();
    }

    // Dreno de energia "puro" — usado pelo raio do ultimate do Jamanta na fase em
    // que ele está enfraquecendo (perdendo força): nessa hora o resíduo do golpe
    // não tira mais vida, só energia. Não mexe em vida nem dispara Hit — bem mais
    // parecido com "custo" do que com dano de combate.
    public void DrenarEnergia(float quantidade)
    {
        if (morreu || dadosPersonagem == null) return;
        energiaAtual = Mathf.Clamp(energiaAtual - quantidade, 0f, dadosPersonagem.energiaMax);
    }

    // ── Golpe único: frames de Jump + rachaduras no chão (ex: Jamanta) ─────
    // 1) Windup (2 frames do Special) parado no chão
    // 2) Salta de verdade com os frames de Jump
    // 3) Cria as rachaduras quando pousar
    // 4) Volta aos frames finais do Special
    // 5) 0.5s depois do fim da animação: o movimento é liberado
    // 6) Rachaduras seguintes a cada 0.5s (até completar quantidadeRachaduras),
    //    cada uma crescendo a partir do pé dele, com partículas e hitbox de dano
    // O token é invalidado na troca de round para que nenhuma coroutine antiga
    // solte a trava, crie rachaduras ou aplique dano na rodada seguinte.
    void CancelarHabilidadeUnica()
    {
        geracaoHabilidadeUnica++;
        emHabilidadeUnica = false;
        DestruirRachadurasAtivas();
    }

    IEnumerator EspecialSaltoRachadura()
    {
        int geracao = geracaoHabilidadeUnica;
        emHabilidadeUnica = true;

        TocarSom(dadosPersonagem.somEspecial, dadosPersonagem.volumeEspecial);

        Sprite[] framesSpecial = dadosPersonagem.framesSpecial;
        float fpsSpecial = dadosPersonagem.fpsSpecial > 0f ? dadosPersonagem.fpsSpecial : 8f;
        float tempoPorFrameSpecial = 1f / fpsSpecial;

        // ── 1) Windup: frame 1 -> frame 2 ──
        estadoAtual = EstadoAnim.Special;
        frameAtual = 0;
        AplicarFrameAtual();
        yield return new WaitForSeconds(tempoPorFrameSpecial);
        if (morreu || !enabled || geracao != geracaoHabilidadeUnica)
        {
            if (geracao == geracaoHabilidadeUnica) emHabilidadeUnica = false;
            yield break;
        }

        if (framesSpecial != null && framesSpecial.Length > 1)
        {
            frameAtual = 1;
            AplicarFrameAtual();
        }
        yield return new WaitForSeconds(tempoPorFrameSpecial);
        if (morreu || !enabled || geracao != geracaoHabilidadeUnica)
        {
            if (geracao == geracaoHabilidadeUnica) emHabilidadeUnica = false;
            yield break;
        }

        // ── 2) Salto físico. O eixo Y não é sobrescrito em FixedUpdate. ──
        if (rb == null)
        {
            if (geracao == geracaoHabilidadeUnica) emHabilidadeUnica = false;
            yield break;
        }
        Sprite[] framesJumpEspecial = ObterFramesDoEstado(EstadoAnim.Jump);
        float fpsJumpEspecial = dadosPersonagem.fpsJump > 0f ? dadosPersonagem.fpsJump : 8f;
        float tempoPorFrameJump = 1f / fpsJumpEspecial;
        int quantidadeFramesJump = framesJumpEspecial != null
            ? Mathf.Min(framesJumpEspecial.Length, 2)
            : 0;
        float alturaInicial = rb.position.y;
        float tempoNoAr = 0f;
        bool saiuDoChao = false;
        estaNoChao = false;
        rb.linearVelocity = new Vector2(0f,
            dadosPersonagem.forcaPulo * Mathf.Max(1f, dadosPersonagem.multiplicadorAlturaSaltoRachadura));
        TocarSom(dadosPersonagem.somPulo, dadosPersonagem.volumePulo);

        while (tempoNoAr < 3f)
        {
            if (morreu || !enabled || geracao != geracaoHabilidadeUnica)
            {
                if (geracao == geracaoHabilidadeUnica) emHabilidadeUnica = false;
                yield break;
            }
            if (quantidadeFramesJump > 0)
                AplicarSpriteTemporario(framesJumpEspecial,
                    Mathf.FloorToInt(tempoNoAr / tempoPorFrameJump) % quantidadeFramesJump);
            saiuDoChao |= rb.position.y > alturaInicial + 0.15f ||
                (!estaNoChao && tempoNoAr > 0.1f);
            if (saiuDoChao && estaNoChao && rb.linearVelocity.y <= 0f)
                break;
            tempoNoAr += Time.deltaTime;
            yield return null;
        }

        // Sem pouso, não cria uma rachadura suspensa no ar.
        if (!estaNoChao || morreu || !enabled || geracao != geracaoHabilidadeUnica)
        {
            if (geracao == geracaoHabilidadeUnica) emHabilidadeUnica = false;
            yield break;
        }

        Vector3 posicaoImpacto = transform.position;

        // ── 4) Rachadura inicial + animação de pouso, em SIMULTÂNEO ──
        // A 1ª rachadura dispara no exato instante em que ele toca o chão, sem
        // esperar a animação de pouso terminar. O delay (intervaloRachaduras)
        // continua existindo só ENTRE uma rachadura e a próxima (dentro de
        // SequenciaRachaduras), não mais antes da primeira.
        // Direção pra onde a rachadura cresce = pra onde ele está virado no pouso
        // (transform.localScale.x > 0 = olhando pra direita, < 0 = olhando pra esquerda)
        float direcaoCrescimento = transform.localScale.x < 0f ? -1f : 1f;
        StartCoroutine(SequenciaRachaduras(posicaoImpacto, direcaoCrescimento, geracao));
        if (morreu || !enabled || geracao != geracaoHabilidadeUnica)
        {
            if (geracao == geracaoHabilidadeUnica) emHabilidadeUnica = false;
            yield break;
        }

        // ── 5) Landing: Special frame 2 -> 1 ──
        if (framesSpecial != null && framesSpecial.Length > 1)
        {
            estadoAtual = EstadoAnim.Special;
            frameAtual = 1;
            AplicarFrameAtual();
            yield return new WaitForSeconds(tempoPorFrameSpecial);
            if (morreu || !enabled || geracao != geracaoHabilidadeUnica)
            {
                if (geracao == geracaoHabilidadeUnica) emHabilidadeUnica = false;
                yield break;
            }

            frameAtual = 0;
            AplicarFrameAtual();
            yield return new WaitForSeconds(tempoPorFrameSpecial);
            if (morreu || !enabled || geracao != geracaoHabilidadeUnica)
            {
                if (geracao == geracaoHabilidadeUnica) emHabilidadeUnica = false;
                yield break;
            }
        }

        // Volta pro idle antes de liberar (evita 1 frame com pose errada)
        estadoAtual = EstadoAnim.Idle;
        frameAtual = 0;
        cronometroFrame = 0f;
        AplicarFrameAtual();

        // ── 6) 0.5s de espera — só pra liberar o movimento do jogador; as
        // rachaduras seguintes já estão rodando em paralelo desde o passo 4 ──
        yield return new WaitForSeconds(0.5f);

        if (geracao == geracaoHabilidadeUnica) emHabilidadeUnica = false;
    }

    IEnumerator SequenciaRachaduras(Vector3 posicaoBase, float direcao, int geracao)
    {
        int quantidade = 3; // a imagem é cortada em 3 pedaços fixos
        float intervalo = Mathf.Max(0.05f, dadosPersonagem.intervaloRachaduras);

        TocarSom(dadosPersonagem.somImpactoRachadura, dadosPersonagem.volumeEspecial);

        for (int i = 0; i < quantidade; i++)
        {
            if (geracao != geracaoHabilidadeUnica || morreu || !enabled) yield break;
            StartCoroutine(RachaduraComHitbox(posicaoBase, i, direcao, dadosPersonagem.raioRachadura, geracao));

            if (i < quantidade - 1)
                yield return new WaitForSeconds(intervalo);
        }

        // Espera só o tempo da janela de dano do último pedaço (não mais 4s fixos
        // por pedaço) e some com TODOS de uma vez, rápido — evita ficar arrastando
        // rachadura na tela depois do golpe já ter acabado.
        yield return new WaitForSeconds(Mathf.Max(0.05f, dadosPersonagem.duracaoHitboxRachadura));
        if (geracao == geracaoHabilidadeUnica) DestruirRachadurasAtivas();
    }

    void DestruirRachadurasAtivas()
    {
        for (int i = 0; i < pedacosRachaduraAtivos.Count; i++)
        {
            if (pedacosRachaduraAtivos[i] != null)
                Destroy(pedacosRachaduraAtivos[i]);
        }
        pedacosRachaduraAtivos.Clear();
    }

    // Um pedaço da rachadura: sprite cortado da imagem original + partículas + hitbox
    // de dano ativa por dadosPersonagem.duracaoHitboxRachadura (acerta se o oponente
    // entrar na área do pedaço durante essa janela, não só no instante em que aparece)
    IEnumerator RachaduraComHitbox(Vector3 posicaoBase, int indicePedaco, float direcao, float raio, int geracao)
    {
        if (geracao != geracaoHabilidadeUnica || morreu || !enabled) yield break;
        SpriteRenderer pedacoCriado = CriarPedacoRachadura(posicaoBase, indicePedaco, direcao);
        if (pedacoCriado == null) yield break;

        CriarParticulasRachadura(pedacoCriado.bounds.center, geracao);

        Vector3 centroPedaco = pedacoCriado.bounds.center;
        float duracao = Mathf.Max(0.05f, dadosPersonagem.duracaoHitboxRachadura);
        bool acertou = false;
        float t = 0f;

        while (t < duracao)
        {
            if (geracao != geracaoHabilidadeUnica || morreu || !enabled) yield break;
            if (!acertou && oponente != null && !oponente.EstaMorto())
            {
                float dist = Vector2.Distance(centroPedaco, oponente.transform.position);
                if (dist <= raio)
                {
                    int dano = Mathf.RoundToInt(dadosPersonagem.danoEspecial * dadosPersonagem.multiplicadorDanoRachadura);
                    oponente.ReceberDano(dano, this);
                    acertou = true;
                }
            }
            t += Time.deltaTime;
            yield return null;
        }
    }

    // Corta a imagem original da rachadura em 3 pedaços de verdade (recorte de
    // pixels, não é efeito de revelar/máscara) e posiciona o pedaço "indicePedaco"
    // encostado no anterior, formando a imagem completa aos poucos:
    //   - Pedaço 0 = a ponta DIREITA da imagem original — fica com essa ponta
    //     ancorada exatamente no pé do Jamanta (posicaoBase)
    //   - Pedaço 1 = o meio da imagem original — encosta no pedaço 0
    //   - Pedaço 2 = a ponta ESQUERDA da imagem original — encosta no pedaço 1
    // "direcao" (+1 ou -1) espelha pra que lado a sequência se estende no mundo,
    // conforme o Jamanta está virado — mas a ordem de qual pedaço da imagem
    // aparece primeiro (a ponta direita ORIGINAL) nunca muda.
    SpriteRenderer CriarPedacoRachadura(Vector3 posicaoBase, int indicePedaco, float direcao)
    {
        Sprite spriteOriginal = dadosPersonagem.spriteRachadura;
        if (spriteOriginal == null) return null;

        Rect rectOriginal = spriteOriginal.rect; // região usada na textura, em pixels
        float larguraFatiaPx = rectOriginal.width / 3f;

        // indicePedaco 0,1,2 (ordem de exibição) -> fatia 2,1,0 da imagem original
        // (fatia 2 = a mais à direita na textura = "ponta direita")
        int fatiaOrigem = 2 - indicePedaco;
        Rect rectFatia = new Rect(
            rectOriginal.x + fatiaOrigem * larguraFatiaPx,
            rectOriginal.y,
            larguraFatiaPx,
            rectOriginal.height
        );

        float pixelsPerUnit = spriteOriginal.pixelsPerUnit;
        // Mantém o mesmo alinhamento vertical (pivô Y) da imagem original — geralmente
        // 0 (embaixo, no chão), mas assim funciona com qualquer configuração.
        float pivotYNormalizado = rectOriginal.height > 0f ? spriteOriginal.pivot.y / rectOriginal.height : 0f;

        // A borda que fica "presa" no pedaço anterior (ou no pé, no caso do pedaço 0)
        // é sempre a de trás, na direção contrária ao crescimento: se cresce pra
        // direita (direcao > 0), a borda de encaixe é a ESQUERDA do pedaço (pivô x=0);
        // se cresce pra esquerda, é a DIREITA (pivô x=1).
        float pivotXNormalizado = direcao > 0f ? 0f : 1f;

        Sprite spriteFatia = Sprite.Create(
            spriteOriginal.texture,
            rectFatia,
            new Vector2(pivotXNormalizado, pivotYNormalizado),
            pixelsPerUnit
        );

        float larguraFatiaUnidades = larguraFatiaPx / pixelsPerUnit;
        Vector3 posicao = posicaoBase + Vector3.right * (direcao * indicePedaco * larguraFatiaUnidades);

        GameObject obj = new GameObject("Rachadura_Pedaco" + indicePedaco);
        obj.transform.position = posicao;
        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = spriteFatia;
        sr.sortingOrder = -1; // no chão, atrás dos personagens

        Destroy(obj, 4f); // rede de segurança — se por algum motivo DestruirRachadurasAtivas não rodar
        pedacosRachaduraAtivos.Add(obj);

        return sr;
    }

    // ── Sprites gerados na hora (sem depender de nenhum asset) ──────────────
    private static Sprite spriteParticulaBranca;

    Sprite ObterSpriteParticulaBranca()
    {
        if (spriteParticulaBranca == null)
        {
            // 16x16 em vez de 1x1 — um sprite de 1 pixel só, mesmo escalado no
            // transform, acaba renderizando microscópico (era por isso que as
            // partículas "sumiam"). Com pixelsPerUnit=64 (igual aos personagens),
            // 16px = 0.25 unidades de base, aí sim dá pra ver.
            Texture2D tex = new Texture2D(16, 16);
            Color[] pixels = new Color[16 * 16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            tex.Apply();
            spriteParticulaBranca = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 64f);
        }
        return spriteParticulaBranca;
    }

    void CriarParticulasRachadura(Vector3 posicao, int geracao)
    {
        const int quantidade = 8;
        Sprite spriteParticula = ObterSpriteParticulaBranca();
        string layerPersonagem = spriteRenderer != null ? spriteRenderer.sortingLayerName : "Default";
        int ordemPersonagem = spriteRenderer != null ? spriteRenderer.sortingOrder : 0;

        for (int i = 0; i < quantidade; i++)
        {
            GameObject p = new GameObject("ParticulaRachadura");
            p.transform.position = posicao + new Vector3(Random.Range(-0.3f, 0.3f), 0.1f, 0f);

            SpriteRenderer sr = p.AddComponent<SpriteRenderer>();
            sr.sprite = spriteParticula;
            // Marrom-acinzentado, imitando a cor da própria rachadura (pedaço de
            // chão se soltando) — antes era branco puro, destoava do resto do
            // efeito. Duas variações pra não ficar tudo idêntico.
            sr.color = Random.value < 0.5f
                ? new Color(0.45f, 0.4f, 0.35f)
                : new Color(0.58f, 0.52f, 0.46f);
            // Mesma sorting layer do personagem, mas sempre por cima dele — garante
            // que aparecem visíveis independente de como as layers do projeto estão
            // configuradas.
            sr.sortingLayerName = layerPersonagem;
            sr.sortingOrder = ordemPersonagem + 10;
            p.transform.localScale = Vector3.one * Random.Range(0.4f, 0.7f);

            Vector2 velocidadeInicial = new Vector2(Random.Range(-2f, 2f), Random.Range(4.5f, 6.5f));
            StartCoroutine(AnimarParticula(p, velocidadeInicial, geracao));
        }
    }

    IEnumerator AnimarParticula(GameObject obj, Vector2 velocidade, int geracao)
    {
        const float tempoVida = 0.6f;
        const float gravidade = 9f;
        float t = 0f;

        while (t < tempoVida && obj != null && geracao == geracaoHabilidadeUnica)
        {
            velocidade.y -= gravidade * Time.deltaTime;
            obj.transform.position += (Vector3)(velocidade * Time.deltaTime);
            t += Time.deltaTime;
            yield return null;
        }

        if (obj != null) Destroy(obj);
    }

    void AtaqueUltimate()
    {
        if (oponente == null || dadosPersonagem == null || morreu) return;
        // Mesma regra do ataque básico e do especial: não dá pra soltar o
        // ultimate enquanto segura o bloqueio.
        if (defendendo) return;
        if (EmAcaoOfensiva()) return;
        if (!PodeUsarUltimate())
        {
            MostrarIndicadorEnergiaInsuficiente(ObterCustoUltimate());
            return;
        }
        // Toda execução do ultimate gasta energia, inclusive se o golpe
        // genérico não alcançar o adversário.
        GastarEnergiaUltimate();

        if (dadosPersonagem.usaPaletaTintaUltimate)
        {
            TocarSom(dadosPersonagem.somUltimate, dadosPersonagem.volumeUltimate);
            IniciarAnimacaoUmaVez(EstadoAnim.Ultimate);
            return;
        }

        if (dadosPersonagem.usaUltimateFrascosCarriero)
        {
            TocarSom(dadosPersonagem.somUltimate, dadosPersonagem.volumeUltimate);
            IniciarAnimacaoUmaVez(EstadoAnim.Ultimate);
            return;
        }

        // Personagem com spriteRaioUltimate configurado usa o ultimate único (raio
        // com recuo) em vez do dano instantâneo padrão. Diferente do ultimate
        // genérico abaixo, esse NÃO checa alcanceUltimate — é um projétil que
        // atravessa a tela até o oponente, não um golpe corpo a corpo, então
        // sempre dispara independente da distância entre os dois.
        if (dadosPersonagem.spriteRaioUltimate != null)
        {
            rotinaUltimateAtiva = StartCoroutine(UltimateRaioComRecuo(oponente));

            TocarSom(dadosPersonagem.somUltimate, dadosPersonagem.volumeUltimate);
            IniciarAnimacaoUmaVez(EstadoAnim.Ultimate);
            return;
        }

        // Personagem com spriteLavaUltimate configurado (ex: Diego) crava a
        // espada em chamas no chão em vez do dano instantâneo padrão. A lava
        // nasce embaixo do OPONENTE (não onde o Diego está), então — mesmo
        // motivo do raio do Jamanta acima — NÃO checa alcanceUltimate: exigir
        // corpo a corpo fazia o golpe "errar" silenciosamente (só som+animação,
        // sem dano/lava) sempre que os dois não estivessem bem colados.
        if (dadosPersonagem.spriteLavaUltimate != null)
        {
            rotinaUltimateAtiva = StartCoroutine(UltimateLavaSobPes(oponente));

            TocarSom(dadosPersonagem.somUltimate, dadosPersonagem.volumeUltimate);
            IniciarAnimacaoUmaVez(EstadoAnim.Ultimate);
            return;
        }

        float distancia = Vector2.Distance(transform.position, oponente.transform.position);
        if (distancia <= dadosPersonagem.alcanceUltimate)
            oponente.ReceberDano(dadosPersonagem.danoUltimate, this);

        TocarSom(
            dadosPersonagem.somUltimate,
            dadosPersonagem.volumeUltimate
        );
        IniciarAnimacaoUmaVez(EstadoAnim.Ultimate);
    }

    // ── Ultimate único: raio com recuo (ex: Jamanta) ─────────────────────────
    // 1) A animação de Ultimate já está tocando por fora (IniciarAnimacaoUmaVez,
    //    frames de "se posicionar" configurados em framesUltimate).
    // 2) Espera até o frame configurado como lançamento — sincroniza o recuo e o
    //    raio com o momento exato em que ele solta o golpe, não com o instante em
    //    que o botão foi apertado.
    // 3) Nesse instante: CONGELA na pose de lançamento (travandoUltimateAteRaioSumir
    //    — sem isso a animação de Ultimate, com só 7 frames, terminava e voltava
    //    o personagem a andar bem antes do raio sumir da tela) e aplica o recuo
    //    (empurrão suave pra trás, decai sozinho).
    // 4) O raio propriamente dito tem 3 fases (RotinaCicloDeVidaDoRaio): CRESCE →
    //    CHEIO (dano aqui) → ENFRAQUECE (drena energia do alvo, não vida).
    // 5) Só libera o personagem quando o raio efetivamente sumir de vez.
    IEnumerator UltimateRaioComRecuo(LutadorController2D alvo)
    {
        float fps = dadosPersonagem.fpsUltimate > 0f ? dadosPersonagem.fpsUltimate : 10f;
        float tempoAteLancamento = Mathf.Max(0f, dadosPersonagem.frameLancamentoRaioUltimate) / fps;
        yield return new WaitForSeconds(tempoAteLancamento);

        frameAtual = Mathf.Max(0, dadosPersonagem.frameLancamentoRaioUltimate);
        AplicarFrameAtual();

        // O raio é um disparo: depois do lançamento o Jamanta pode terminar
        // a animação e voltar ao Idle, inclusive quando estava no ar. A física
        // continua atuando para ele retornar ao chão, sem deixar a mão presa
        // na pose de ataque até o fim do laser.

        // Recuo: empurra pra trás, na direção oposta a quem ele está olhando
        float direcaoRecuo = transform.localScale.x > 0f ? -1f : 1f;
        rotinaRecuoUltimate = StartCoroutine(RotinaRecuoUltimate(
            direcaoRecuo,
            dadosPersonagem.forcaRecuoUltimate,
            dadosPersonagem.duracaoRecuoUltimate));

        rotinaRaioUltimate = StartCoroutine(RotinaCicloDeVidaDoRaio(alvo));
        yield return rotinaRaioUltimate;
        rotinaRaioUltimate = null;

        travandoUltimateAteRaioSumir = false;
        FinalizarUltimateAtivo();

        // Só libera se ninguém mais mexeu no estado nesse meio tempo (ex: o
        // personagem levou um Hit, que tem prioridade maior e já assumiu sozinho
        // — nesse caso não é a gente que deve decidir pra onde a animação volta).
        if (estadoAtual == EstadoAnim.Ultimate)
        {
            animacaoUmaVezAtiva = false;
            estadoAtual = estadoAnterior;
            frameAtual = 0;
            cronometroFrame = 0f;
            AplicarFrameAtual();
        }
    }

    // Cria e anima o raio inteiro em 3 fases, na MESMA instância (sem recriar
    // objetos entre elas):
    //   1. CRESCE — sai da origem (comprimento 0) e alcança o alvo rapidamente,
    //      igual a rachadura "revela" em pedaços, só que aqui é por escala
    //      contínua em vez de pedaços fixos — mais natural pra um raio.
    //   2. CHEIO — aplica o dano (depois de um delay curtinho) e segura a força
    //      total por um tempo.
    //   3. ENFRAQUECE — esmaece (fade de alpha) até sumir, e no instante em que
    //      começa a enfraquecer drena ENERGIA do alvo (não vida) — o resíduo do
    //      golpe morrendo ainda entrega algo, só que mais fraco que o impacto.
    IEnumerator RotinaCicloDeVidaDoRaio(LutadorController2D alvo)
    {
        if (dadosPersonagem.spriteRaioUltimate == null || alvo == null) yield break;

        Vector3 origemJamanta = OrigemDoRaioUltimate();
        float direcao = alvo.transform.position.x >= origemJamanta.x ? 1f : -1f;
        float limiteCena = ObterLimiteHorizontalDoRaio(origemJamanta, direcao, alvo.transform.position.x);
        float destinoX = direcao > 0f
            ? Mathf.Max(limiteCena, alvo.transform.position.x + 1f)
            : Mathf.Min(limiteCena, alvo.transform.position.x - 1f);
        float distanciaTotal = Mathf.Abs(destinoX - origemJamanta.x);

        GameObject obj = new GameObject("RaioUltimate");
        efeitoUltimateAtivo = obj;
        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = dadosPersonagem.spriteRaioUltimate;
        sr.sortingLayerName = spriteRenderer != null ? spriteRenderer.sortingLayerName : "Default";
        sr.sortingOrder = (spriteRenderer != null ? spriteRenderer.sortingOrder : 0) + 6;
        float opacidadeRaio = Mathf.Clamp01(dadosPersonagem.opacidadeRaioUltimate);
        Color corRaio = sr.color;
        sr.color = new Color(corRaio.r, corRaio.g, corRaio.b, corRaio.a * opacidadeRaio);

        float larguraOriginal = sr.sprite.bounds.size.x;
        if (larguraOriginal <= 0.001f) { Destroy(obj); yield break; }

        // Sinal da direção — o sprite tem a ponta de origem desenhada sempre do
        // mesmo lado da imagem; sem espelhar, a ponta apareceria do lado errado
        // (junto do alvo em vez de junto do Jamanta) sempre que o alvo estivesse
        // à esquerda dele.
        float escalaEspessura = EscalaVisualDoLutador();
        AtualizarTransformRaio(obj, origemJamanta, direcao, 0f, larguraOriginal, escalaEspessura);

        // ── Fase 1: cresce ──
        float duracaoCrescimento = Mathf.Max(0.01f, dadosPersonagem.duracaoCrescimentoRaio);
        float t = 0f;
        while (t < duracaoCrescimento)
        {
            AtualizarTransformRaio(obj, origemJamanta, direcao, distanciaTotal * (t / duracaoCrescimento), larguraOriginal, escalaEspessura);
            t += Time.deltaTime;
            yield return null;
        }
        AtualizarTransformRaio(obj, origemJamanta, direcao, distanciaTotal, larguraOriginal, escalaEspessura);

        // ── Fase 2/3: pulsos de dano e enfraquecimento ──
        // O alvo recebe 5 pulsos de 12 (ou os valores configurados no asset).
        // O dano só existe até a metade do fade; a metade final é apenas
        // visual, evitando que o laser continue causando dano enquanto some.
        yield return new WaitForSeconds(Mathf.Max(0f, dadosPersonagem.delayRaioUltimate));

        int quantidadePulsos = Mathf.Max(1, dadosPersonagem.quantidadePulsosRaioUltimate);
        float duracaoCheio = Mathf.Max(0f, dadosPersonagem.duracaoVisualRaioUltimate);
        float duracaoEnfraquecimento = Mathf.Max(0.01f, dadosPersonagem.duracaoEnfraquecimentoRaio);
        float janelaDano = duracaoCheio + duracaoEnfraquecimento * 0.5f;
        float intervaloPulso = quantidadePulsos > 1
            ? janelaDano / quantidadePulsos
            : janelaDano;
        Color corCheia = sr.color;
        float tempo = 0f;
        float proximoPulso = 0f;
        int pulsoAtual = 0;
        bool drenouEnergia = false;

        while (tempo < duracaoCheio + duracaoEnfraquecimento)
        {
            if (pulsoAtual < quantidadePulsos && tempo >= proximoPulso)
            {
                if (!alvo.EstaMorto())
                    alvo.ReceberDano(dadosPersonagem.danoUltimate, this);

                pulsoAtual++;
                proximoPulso += intervaloPulso;
            }

            if (tempo >= duracaoCheio)
            {
                float progressoFade = (tempo - duracaoCheio) / duracaoEnfraquecimento;
                sr.color = new Color(
                    corCheia.r,
                    corCheia.g,
                    corCheia.b,
                    corCheia.a * (1f - Mathf.Clamp01(progressoFade)));

                if (!drenouEnergia)
                {
                    if (!alvo.EstaMorto())
                        alvo.DrenarEnergia(dadosPersonagem.energiaDrenoRaioEnfraquecendo);
                    drenouEnergia = true;
                }
            }

            tempo += Time.deltaTime;
            yield return null;
        }

        if (obj != null) Destroy(obj);
        if (efeitoUltimateAtivo == obj) efeitoUltimateAtivo = null;
    }

    // Reposiciona/reescala o raio pra que a PONTA DE ORIGEM fique sempre fixa em
    // "origem" e só a ponta oposta avance conforme "comprimento" cresce — funciona
    // com o sprite de pivô central (import padrão), sem precisar de nenhum pivô
    // especial. "direcao" espelha a escala X pra a ponta de origem do desenho
    // ficar sempre do lado do personagem, nunca do lado do alvo.
    void AtualizarTransformRaio(GameObject obj, Vector3 origem, float direcao, float comprimento, float larguraOriginal, float escalaEspessura)
    {
        obj.transform.position = origem + Vector3.right * (direcao * comprimento * 0.5f);
        obj.transform.localScale = new Vector3(direcao * comprimento / larguraOriginal, escalaEspessura, 1f);
    }

    float ObterLimiteHorizontalDoRaio(Vector3 origem, float direcao, float fallbackAlvo)
    {
        Camera cameraCena = Camera.main;
        if (cameraCena == null)
            cameraCena = FindFirstObjectByType<Camera>();

        if (cameraCena != null)
        {
            float distanciaCamera = Mathf.Abs(cameraCena.transform.position.z - origem.z);
            Vector3 pontoBorda = cameraCena.ViewportToWorldPoint(new Vector3(
                direcao > 0f ? 1f : 0f,
                0.5f,
                distanciaCamera));

            if (direcao > 0f && pontoBorda.x > origem.x)
                return pontoBorda.x;
            if (direcao < 0f && pontoBorda.x < origem.x)
                return pontoBorda.x;
        }

        // Fallback para cenas sem câmera principal configurada: ainda garante
        // que o raio passe pelo alvo e continue além dele.
        return fallbackAlvo + direcao * 10f;
    }

    // ── Ultimate único: espada cravada + lava sob os pés do oponente (ex: Diego) ──
    // A animação de Ultimate toca por fora (framesUltimate: de pé -> agachando ->
    // espada cravada). No frame configurado como "cravar" (a espada já firme no
    // chão), aplica o dano normal + a MESMA queimação do ataque com a espada em
    // chamas (duração reduzida se o alvo estiver defendendo no instante — igual
    // ao AplicarQueimacaoSeEspadaEmChamas) e faz a lava nascer embaixo dele.
    IEnumerator UltimateLavaSobPes(LutadorController2D alvo)
    {
        float fps = dadosPersonagem.fpsUltimate > 0f ? dadosPersonagem.fpsUltimate : 10f;
        float tempoAteCravar = Mathf.Max(0f, dadosPersonagem.frameCravarLavaUltimate) / fps;
        yield return new WaitForSeconds(tempoAteCravar);

        // Congela na pose de espada cravada (mesma trava usada no raio do
        // Jamanta) — sem isso a animação de só 3 frames terminava sozinha e o
        // Diego voltava a andar bem antes da lava sumir da tela.
        frameAtual = Mathf.Max(0, dadosPersonagem.frameCravarLavaUltimate);
        AplicarFrameAtual();
        travandoUltimateAteRaioSumir = true;

        if (alvo == null || alvo.EstaMorto())
        {
            travandoUltimateAteRaioSumir = false;
            FinalizarUltimateAtivo();
            yield break;
        }

        alvo.ReceberDano(dadosPersonagem.danoUltimate, this);

        bool alvoDefendendo = alvo.EstaDefendendo();
        float duracaoQueimacao = alvoDefendendo
            ? dadosPersonagem.duracaoQueimacaoDefendendo
            : dadosPersonagem.duracaoQueimacao;

        GameObject lava = CriarLavaUltimate(alvo);
        if (lava != null)
        {
            efeitoUltimateAtivo = lava;
            Destroy(lava, dadosPersonagem.duracaoVisualLavaUltimate);

            // Na ultimate do Diego, a queimação representa o fogo da lava.
            // Ela não pode sobreviver ao efeito visual: antes usava a duração
            // normal da espada (5s), enquanto a lava sumia após 3s.
            float duracaoLava = Mathf.Max(0f, dadosPersonagem.duracaoVisualLavaUltimate);
            duracaoQueimacao = Mathf.Min(duracaoQueimacao, duracaoLava);
            alvo.AplicarQueimadura(dadosPersonagem.danoQueimacaoPorSegundo, duracaoQueimacao);
        }

        // Segura a pose pelo mesmo tempo que a lava fica na tela, e só então
        // libera — igual ao que a animação faria sozinha ao chegar no último
        // frame, só que esticado até o efeito de verdade acabar.
        yield return new WaitForSeconds(dadosPersonagem.duracaoVisualLavaUltimate);

        travandoUltimateAteRaioSumir = false;
        FinalizarUltimateAtivo();

        // Só libera se ninguém mais mexeu no estado nesse meio tempo (ex: o
        // Diego levou um Hit, que tem prioridade maior e já assumiu sozinho).
        if (estadoAtual == EstadoAnim.Ultimate)
        {
            animacaoUmaVezAtiva = false;
            estadoAtual = estadoAnterior;
            frameAtual = 0;
            cronometroFrame = 0f;
            AplicarFrameAtual();
        }
    }

    // Lava nasce nos pés do OPONENTE (não do Diego). Diferente do raio do
    // Jamanta, NÃO escala pelo tamanho do personagem (EscalaVisualDoLutador é
    // ~5x nessa cena — multiplicar por isso é o que deixava a lava gigante,
    // cobrindo o personagem inteiro). O sprite da lava já tem seu próprio
    // tamanho desenhado; escalaLavaUltimate é só um multiplicador fino de ajuste.
    GameObject CriarLavaUltimate(LutadorController2D alvo)
    {
        if (dadosPersonagem.spriteLavaUltimate == null || alvo == null) return null;

        GameObject obj = new GameObject("LavaUltimate");
        obj.transform.position = alvo.transform.position + new Vector3(0f, dadosPersonagem.offsetVerticalLavaUltimate, 0f);
        obj.transform.localScale = Vector3.one * dadosPersonagem.escalaLavaUltimate;

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = dadosPersonagem.spriteLavaUltimate;
        sr.sortingLayerName = spriteRenderer != null ? spriteRenderer.sortingLayerName : "Default";
        sr.sortingOrder = -1; // no chão, atrás dos personagens — mesmo padrão da rachadura

        return obj;
    }

    // Decaimento suave (ease-out): forte no início, esvaindo até 0 — sensação de
    // onda de pressão empurrando e se dissipando, não um solavanco constante nem
    // um teleporte instantâneo.
    IEnumerator RotinaRecuoUltimate(float direcao, float forca, float duracao)
    {
        if (duracao <= 0f)
        {
            rotinaRecuoUltimate = null;
            yield break;
        }

        float t = 0f;
        while (t < duracao)
        {
            float progresso = t / duracao;
            velocidadeRecuoX = direcao * forca * (1f - progresso * progresso);
            t += Time.deltaTime;
            yield return null;
        }
        velocidadeRecuoX = 0f;
        rotinaRecuoUltimate = null;
    }

    void FinalizarUltimateAtivo()
    {
        // O raio roda em uma coroutine própria. Parar somente a rotina pai não
        // impede que ela acesse o efeito depois de sua destruição no reset.
        if (rotinaRaioUltimate != null)
            StopCoroutine(rotinaRaioUltimate);
        rotinaRaioUltimate = null;

        if (efeitoUltimateAtivo != null)
            Destroy(efeitoUltimateAtivo);
        efeitoUltimateAtivo = null;

        if (rotinaRecuoUltimate != null)
            StopCoroutine(rotinaRecuoUltimate);
        rotinaRecuoUltimate = null;
        velocidadeRecuoX = 0f;
        rotinaUltimateAtiva = null;
        travandoUltimateAteRaioSumir = false;
    }

    void CancelarUltimateAtivo()
    {
        if (rotinaUltimateAtiva != null)
            StopCoroutine(rotinaUltimateAtiva);

        FinalizarUltimateAtivo();
    }

    // A cena usa personagens com localScale bem maior que 1 (o sprite "cru" é
    // pequeno, e o GameObject escala ele pra cima) — um deslocamento fixo tipo
    // "0.6 unidades" é praticamente zero perto do tamanho real do lutador na tela,
    // por isso o raio aparecia baixo demais (quase no chão) e fino demais. Essas
    // duas funções dão a altura e a escala REAIS (já em unidades de mundo,
    // considerando o localScale), pra qualquer efeito gerado na hora acompanhar o
    // tamanho de verdade do personagem em vez de um número fixo que só funcionaria
    // numa cena sem escala nenhuma.
    float AlturaRealDoLutador() => spriteRenderer != null ? spriteRenderer.bounds.size.y : 1f;
    float EscalaVisualDoLutador() => Mathf.Abs(transform.localScale.y);

    // Ponto exato de onde o raio "nasce" — usado por RotinaCicloDeVidaDoRaio pra
    // ancorar tanto a origem em Jamanta quanto a origem "de chegada" no alvo.
    Vector3 OrigemDoRaioUltimate()
    {
        float alturaCorpo = AlturaRealDoLutador();
        float altura = alturaCorpo * dadosPersonagem.fracaoAlturaRaioUltimate;
        float direcao = transform.localScale.x >= 0f ? 1f : -1f;
        Vector2 ajuste = dadosPersonagem.ajusteOrigemRaioUltimate;
        return transform.position + new Vector3(
            alturaCorpo * ajuste.x * direcao,
            altura + alturaCorpo * ajuste.y,
            0f);
    }

    public int ReceberDano(int dano, LutadorController2D atacante = null)
    {
        if (morreu) return 0;

        float modificador = 1f;
        if (atacante != null)
        {
            if (Time.time < atacante.fraquezaAte) modificador *= 0.7f;
            if (Time.time < atacante.forcaAte) modificador *= 1.3f;
        }
        dano = Mathf.Max(0, Mathf.RoundToInt(dano * modificador));
        int danoFinal = dano;

        if (defendendo && dadosPersonagem != null)
        {
            float custoDefesa = Mathf.Max(0f, dadosPersonagem.custoDefesa);
            float bloqueioMaximo = Mathf.Clamp01(dadosPersonagem.porcentagemBloqueioDefesa);

            if (custoDefesa <= 0f)
            {
                danoFinal = Mathf.RoundToInt(dano * (1f - bloqueioMaximo));
            }
            else if (energiaAtual >= custoDefesa)
            {
                energiaAtual -= custoDefesa;
                danoFinal = Mathf.RoundToInt(dano * (1f - bloqueioMaximo));
            }
            else if (energiaAtual > 0f)
            {
                float proporcao = energiaAtual / custoDefesa;
                float bloqueioReal = bloqueioMaximo * proporcao;
                danoFinal = Mathf.RoundToInt(dano * (1f - bloqueioReal));
                energiaAtual = 0f;
            }
        }

        energiaAtual = Mathf.Clamp(energiaAtual, 0f,
            dadosPersonagem != null ? dadosPersonagem.energiaMax : 100f);

        int vidaAntes = vidaAtual;
        vidaAtual = Mathf.Max(0, vidaAtual - danoFinal);
        int danoAplicado = vidaAntes - vidaAtual;
        if (danoAplicado > 0 && controladoPorIA)
        {
            AIControllerLuta ia = GetComponent<AIControllerLuta>();
            if (ia != null) ia.NotificarDanoRecebido();
        }
        MostrarFeedbackCombate(
            danoAplicado > 0 ? "-" + danoAplicado : "BLOQUEADO",
            danoAplicado > 0 ? corFeedbackAcerto : corFeedbackBloqueado);

        if (vidaAtual <= 0)
        {
            Morrer();
        }
        else if (defendendo)
        {
            AudioClip somBloqueio = dadosPersonagem != null
                ? (dadosPersonagem.somHitBloqueado != null
                    ? dadosPersonagem.somHitBloqueado
                    : dadosPersonagem.somHit)
                : null;
            TocarSom(somBloqueio, dadosPersonagem != null ? dadosPersonagem.volumeHit : 1f);
        }
        else if (!EstaExecutandoUltimate())
        {
            CancelarInteracaoObjeto();
            // Só entra no stagger de Hit se NÃO estava defendendo. Antes disparava
            // sempre, mesmo com o bloqueio ativo — como Defend é um estado
            // contínuo (não passa por animacaoUmaVezAtiva), o Hit sempre conseguia
            // interromper, piscando pra Hit e voltando pra Defend a cada golpe
            // bloqueado. Visualmente parecia a pose de defesa "reiniciando toda
            // hora", e quem segurava o botão via a própria defesa sumir da tela
            // por um instante a cada golpe, mesmo sem nunca soltar o botão.
            AudioClip somRecebido = dadosPersonagem != null ? dadosPersonagem.somHit : null;
            if (atacante != null && atacante.espadaEmChamasAtiva &&
                atacante.dadosPersonagem != null && atacante.dadosPersonagem.somImpactoFogo != null)
            {
                somRecebido = atacante.dadosPersonagem.somImpactoFogo;
            }

            float volumeHitRecebido = dadosPersonagem != null ? dadosPersonagem.volumeHit : 1f;
            if (atacante != null && atacante.espadaEmChamasAtiva &&
                atacante.dadosPersonagem != null && atacante.dadosPersonagem.somImpactoFogo != null)
            {
                volumeHitRecebido *= 2f;
            }

            TocarSom(somRecebido, volumeHitRecebido);
            IniciarAnimacaoUmaVez(EstadoAnim.Hit);
        }

        return danoAplicado;
    }

    public int ReceberCura(int quantidade)
    {
        if (morreu || dadosPersonagem == null || quantidade <= 0)
            return 0;

        int vidaAntes = vidaAtual;
        vidaAtual = Mathf.Min(dadosPersonagem.vidaMax, vidaAtual + quantidade);
        int curaAplicada = vidaAtual - vidaAntes;
        if (curaAplicada > 0)
            MostrarFeedbackCombate("+" + curaAplicada, corFeedbackCura);
        return curaAplicada;
    }

    bool EstaExecutandoUltimate()
    {
        return rotinaUltimateAtiva != null ||
               (animacaoUmaVezAtiva && estadoAtual == EstadoAnim.Ultimate);
    }

    void Morrer()
    {
        morreu = true;
        LimparEfeitosCarriero();
        CancelarInteracaoObjeto();
        CancelarUltimateAtivo();
        if (audioSourcePassos != null) audioSourcePassos.Stop();
        if (rb != null) rb.linearVelocity = Vector2.zero;
        TocarSom(
            dadosPersonagem.somMorte,
            dadosPersonagem.volumeMorte
        );
        IniciarAnimacaoUmaVez(EstadoAnim.Death);
        if (gameManager != null) gameManager.FinalizarLuta(this);
    }

    // ── Energia ───────────────────────────────────────────────────────────
    bool PodeUsarEspecial()
    {
        if (dadosPersonagem == null) return false;
        if (dadosPersonagem.usaEspecialCarriero && efeitoPreparadoCarriero != EfeitoCarriero.Nenhum)
            return true;
        switch (dadosPersonagem.tipoGastoEspecial)
        {
            case TipoGastoEspecial.BarraCheia:
            case TipoGastoEspecial.ZeraTudo: return energiaAtual >= dadosPersonagem.energiaMax;
            case TipoGastoEspecial.GastoFixo:
            case TipoGastoEspecial.GastoGradual: return energiaAtual >= dadosPersonagem.custoEspecial;
            default: return false;
        }
    }

    float ObterCustoEspecial()
    {
        if (dadosPersonagem == null)
            return 0f;

        switch (dadosPersonagem.tipoGastoEspecial)
        {
            case TipoGastoEspecial.BarraCheia:
            case TipoGastoEspecial.ZeraTudo:
                return dadosPersonagem.energiaMax;
            case TipoGastoEspecial.GastoFixo:
            case TipoGastoEspecial.GastoGradual:
                return dadosPersonagem.custoEspecial;
            default:
                return 0f;
        }
    }

    void GastarEnergiaEspecial()
    {
        if (dadosPersonagem == null) return;
        switch (dadosPersonagem.tipoGastoEspecial)
        {
            case TipoGastoEspecial.BarraCheia:
            case TipoGastoEspecial.ZeraTudo: energiaAtual = 0f; break;
            case TipoGastoEspecial.GastoFixo:
            case TipoGastoEspecial.GastoGradual: energiaAtual -= dadosPersonagem.custoEspecial; break;
        }
        energiaAtual = Mathf.Clamp(energiaAtual, 0f, dadosPersonagem.energiaMax);
    }

    bool PodeUsarUltimate()
    {
        if (dadosPersonagem == null) return false;
        switch (dadosPersonagem.tipoUsoUltimate)
        {
            case TipoUsoUltimate.BarraCheia: return energiaAtual >= dadosPersonagem.energiaMax;
            case TipoUsoUltimate.GastoFixo: return energiaAtual >= dadosPersonagem.custoUltimate;
            default: return false;
        }
    }

    float ObterCustoUltimate()
    {
        if (dadosPersonagem == null)
            return 0f;

        return dadosPersonagem.tipoUsoUltimate == TipoUsoUltimate.BarraCheia
            ? dadosPersonagem.energiaMax
            : dadosPersonagem.custoUltimate;
    }

    void GastarEnergiaUltimate()
    {
        if (dadosPersonagem == null) return;
        switch (dadosPersonagem.tipoUsoUltimate)
        {
            case TipoUsoUltimate.BarraCheia: energiaAtual = 0f; break;
            case TipoUsoUltimate.GastoFixo: energiaAtual -= dadosPersonagem.custoUltimate; break;
        }
        energiaAtual = Mathf.Clamp(energiaAtual, 0f, dadosPersonagem.energiaMax);
    }

    // ── Utilidades ────────────────────────────────────────────────────────
    void VirarParaOponente()
    {
        if (oponente == null) return;
        Vector3 escala = transform.localScale;
        escala.x = transform.position.x < oponente.transform.position.x
            ? Mathf.Abs(escala.x)
            : -Mathf.Abs(escala.x);
        transform.localScale = escala;
    }

    public float ObterEnergiaNormalizada()
    {
        if (dadosPersonagem == null || dadosPersonagem.energiaMax <= 0f) return 0f;
        return energiaAtual / dadosPersonagem.energiaMax;
    }

    void MostrarIndicadorEnergiaInsuficiente(float custo)
    {
        if (gameManager != null)
            gameManager.MostrarIndicadorEnergiaInsuficiente(this, custo);
    }

    public bool EstaMorto() => morreu;
    public bool EstaDefendendo() => defendendo;
    public bool EstaNoChao() => estaNoChao;
    public bool EstaInteragindoComObjeto() => emInteracaoObjeto;
    public KeyCode ObterTeclaInteracao() => teclaInteracao;
    public bool PodeInteragirComObjeto()
    {
        return isActiveAndEnabled && Time.timeScale > 0f && !morreu && !emInteracaoObjeto &&
               !emHabilidadeUnica && estaNoChao && dadosPersonagem != null &&
               !EmAcaoOfensiva() && !EstaLevandoHit() && !defendendo;
    }

    public bool IniciarAnimacaoObjeto(Sprite[] frames, float fps)
    {
        return IniciarAnimacaoObjeto(frames, fps, null);
    }

    public bool IniciarAnimacaoObjeto(
        Sprite[] frames,
        float fps,
        System.Action aoArremessar)
    {
        if (!PodeInteragirComObjeto() || frames == null || frames.Length == 0)
            return false;

        emInteracaoObjeto = true;
        movimento = 0f;
        defendendo = false;
        if (rb != null)
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        IA_LimparComandos();
        if (audioSourcePassos != null) audioSourcePassos.Stop();
        PrepararEscalaEPivoAnimacaoObjeto(frames);
        rotinaInteracaoObjeto = StartCoroutine(RotinaAnimacaoObjeto(frames, fps, aoArremessar));
        return true;
    }

    public Vector3 ObterPosicaoCintura()
    {
        if (spriteRenderer == null) return transform.position + Vector3.up;
        Sprite neutro = dadosPersonagem != null && dadosPersonagem.framesIdle != null &&
            dadosPersonagem.framesIdle.Length > 0 ? dadosPersonagem.framesIdle[0] : spriteRenderer.sprite;
        if (neutro == null) return spriteRenderer.bounds.center;
        Bounds corpo = neutro.bounds;
        return spriteRenderer.transform.TransformPoint(new Vector3(corpo.center.x,
            Mathf.Lerp(corpo.min.y, corpo.max.y, 0.52f), corpo.center.z));
    }

    private void PrepararEscalaEPivoAnimacaoObjeto(Sprite[] frames)
    {
        if (spriteRenderer == null || frames[0] == null) return;
        rendererAtivoAntesInteracao = spriteRenderer.enabled;
        Sprite neutro = dadosPersonagem.framesIdle != null && dadosPersonagem.framesIdle.Length > 0
            ? dadosPersonagem.framesIdle[0] : spriteRenderer.sprite;
        float altura = 0f;
        foreach (Sprite frame in frames)
            if (frame != null) altura = Mathf.Max(altura, frame.bounds.size.y);
        float fator = neutro != null && altura > 0.01f ? neutro.bounds.size.y / altura : 1f;
        // Apenas o desenho muda de escala: o corpo físico e o pivô do lutador
        // continuam no lugar durante os cinco frames da interação.
        GameObject visual = new GameObject("AnimacaoInteracao");
        visual.transform.SetParent(spriteRenderer.transform, false);
        visual.transform.localScale = Vector3.one * fator;
        visual.transform.localPosition = Vector3.up * (neutro != null ? neutro.bounds.min.y : 0f);
        rendererInteracao = visual.AddComponent<SpriteRenderer>();
        rendererInteracao.sprite = frames[0];
        rendererInteracao.sharedMaterial = spriteRenderer.sharedMaterial;
        rendererInteracao.sortingLayerID = spriteRenderer.sortingLayerID;
        rendererInteracao.sortingOrder = spriteRenderer.sortingOrder;
        rendererInteracao.color = spriteRenderer.color;
        rendererInteracao.flipX = spriteRenderer.flipX;
        spriteRenderer.enabled = false;
    }

    private void RestaurarSpriteDepoisDaInteracao()
    {
        if (rendererInteracao == null) return;
        Destroy(rendererInteracao.gameObject);
        rendererInteracao = null;
        if (spriteRenderer != null) spriteRenderer.enabled = rendererAtivoAntesInteracao;
    }

    private void CancelarInteracaoObjeto()
    {
        if (rotinaInteracaoObjeto != null) StopCoroutine(rotinaInteracaoObjeto);
        rotinaInteracaoObjeto = null;
        RestaurarSpriteDepoisDaInteracao();
        emInteracaoObjeto = false;
    }

    private IEnumerator RotinaAnimacaoObjeto(
        Sprite[] frames,
        float fps,
        System.Action aoArremessar)
    {
        float intervalo = 1f / Mathf.Max(1f, fps);
        int frameArremesso = frames.Length == 2 ? 1 : Mathf.Clamp(frames.Length - 2, 0, frames.Length - 1);
        for (int i = 0; i < frames.Length; i++)
        {
            if (rendererInteracao != null && frames[i] != null)
                rendererInteracao.sprite = frames[i];

            if (i == frameArremesso)
                aoArremessar?.Invoke();

            yield return new WaitForSeconds(intervalo);
        }

        RestaurarSpriteDepoisDaInteracao();
        rotinaInteracaoObjeto = null;
        emInteracaoObjeto = false;
        estadoAtual = EstadoAnim.Idle;
        estadoAnterior = EstadoAnim.Idle;
        frameAtual = 0;
        cronometroFrame = 0f;
        animacaoUmaVezAtiva = false;
        AplicarFrameAtual();
    }

    public bool EstaAtacando() => animacaoUmaVezAtiva &&
        (estadoAtual == EstadoAnim.Attack ||
         estadoAtual == EstadoAnim.Special ||
         estadoAtual == EstadoAnim.Ultimate);
    public bool EstaLevandoHit() => animacaoUmaVezAtiva && estadoAtual == EstadoAnim.Hit;
    // O salto especial controla sua própria coroutine e não mantém
    // animacaoUmaVezAtiva; EstaAtacando() sozinho não cobre esse estado.
    public bool EstaExecutandoHabilidadeUnica() => emHabilidadeUnica;
    public EstadoAnim ObterEstadoAnim() => estadoAtual;

    // A IA consulta a mesma regra do jogador para não solicitar golpes que o
    // controlador recusará por falta de energia.
    public bool IA_PodeUsarAtaque() => dadosPersonagem != null &&
        energiaAtual >= Mathf.Max(0f, dadosPersonagem.custoAtaque);
    public bool IA_PodeUsarEspecial() => PodeUsarEspecial();
    public bool IA_PodeUsarUltimate() => PodeUsarUltimate();

    // Consultado pela IA pra saber se esse personagem usa o especial alternável
    // (liga/desliga) e se ele está ligado agora — sem isso ela trata a espada em
    // chamas como um especial "usar e esquecer" igual aos outros.
    public bool TemEspecialAlternavel() => dadosPersonagem != null && dadosPersonagem.especialAlternavelComQueimadura;
    public bool EstaComEspecialAlternavelAtivo() => espadaEmChamasAtiva;

    public float DistanciaDoOponente()
    {
        if (oponente == null) return Mathf.Infinity;
        return Vector2.Distance(transform.position, oponente.transform.position);
    }

    // ── IA ────────────────────────────────────────────────────────────────
    public void IA_DefinirMovimento(float valor) { if (!controladoPorIA) return; movimentoIA = Mathf.Clamp(valor, -1f, 1f); }
    public void IA_DefinirDefesa(bool valor) { if (!controladoPorIA) return; defesaIA = valor; }
    // O pulo normal foi removido. Mantém a API para não quebrar referências
    // antigas da IA, mas qualquer solicitação é deliberadamente ignorada.
    public void IA_SolicitarPulo() { }
    public void IA_SolicitarAtaque() { if (!controladoPorIA) return; ataqueIASolicitado = true; }
    public void IA_SolicitarEspecial() { if (!controladoPorIA) return; especialIASolicitado = true; }
    public void IA_SolicitarUltimate() { if (!controladoPorIA) return; ultimateIASolicitado = true; }
    public void IA_LimparComandos()
    {
        if (!controladoPorIA) return;
        movimentoIA = 0f; defesaIA = false;
        ataqueIASolicitado = false;
        especialIASolicitado = false; ultimateIASolicitado = false;
    }

    // ── Sistema de animação ────────────────────────────────────────────────
    // Inicia uma animação que toca uma vez (attack, hit, death, etc.)
    // Se a nova animação tem prioridade maior que a atual, interrompe
    void IniciarAnimacaoUmaVez(EstadoAnim novoEstado)
    {
        // Death nunca é interrompido
        if (estadoAtual == EstadoAnim.Death)
            return;

        // Só substitui se prioridade maior ou igual
        if (animacaoUmaVezAtiva && novoEstado <= estadoAtual)
            return;

        estadoAnterior = animacaoUmaVezAtiva ? estadoAnterior : estadoAtual;

        estadoAtual = novoEstado;
        cronometroFrame = 0f;
        animacaoUmaVezAtiva = true;
        frameAtual = 0;

        if (novoEstado == EstadoAnim.Special)
        {
            projetilTintaDisparadoNesteEspecial = false;
            somPincelTocadoNesteEspecial = false;
        }

        if (novoEstado == EstadoAnim.Ultimate)
        {
            paletaCriadaNesteUltimate = false;
            frascosCarrieroArremessadosNesteUltimate = false;
        }

        if (novoEstado == EstadoAnim.Attack)
        {
            faseAtaqueAtual = FaseAtaque.Windup;
            danoJaAplicado = false;
        }

        // Aplica primeiro frame imediatamente
        AplicarFrameAtual();

        // ✅ CORREÇÃO:
        // Evita travamento caso personagem não tenha sprites suficientes
        Sprite[] frames = ObterFramesDoEstado(novoEstado);

        if (frames == null || frames.Length <= 1)
        {
            animacaoUmaVezAtiva = false;

            // volta para estado normal
            if (morreu)
                estadoAtual = EstadoAnim.Death;
            else if (defendendo)
                estadoAtual = EstadoAnim.Defend;
            else if (Mathf.Abs(movimento) > 0.01f)
                estadoAtual = EstadoAnim.Move;
            else
                estadoAtual = EstadoAnim.Idle;

            frameAtual = 0;
            cronometroFrame = 0f;

            AplicarFrameAtual();
        }
    }

    void AtualizarAnimacao()
    {
        if (dadosPersonagem == null || spriteRenderer == null) return;
        if (emHabilidadeUnica) return; // a coroutine da habilidade única controla tudo sozinha

        // ── Decide estado contínuo (só quando não há animação de uma vez ativa) ──
        if (!animacaoUmaVezAtiva)
        {
            EstadoAnim novoEstado;

            if (morreu)
                novoEstado = EstadoAnim.Death;
            else if (defendendo)
                novoEstado = EstadoAnim.Defend;
            else if (Mathf.Abs(movimento) > 0.01f)
                novoEstado = EstadoAnim.Move;
            else
                novoEstado = EstadoAnim.Idle;

            if (novoEstado != estadoAtual)
            {
                estadoAtual = novoEstado;
                frameAtual = 0;
                cronometroFrame = 0f;
                AplicarFrameAtual();
            }
        }

        // ── Ultimate único: segura a pose de disparo enquanto o raio estiver na
        // tela ────────────────────────────────────────────────────────────────
        // Sem isso, a animação de Ultimate (só 7 frames, ~0.7s) terminava e
        // voltava pro Idle/Move MUITO antes do raio sumir (que pode durar vários
        // segundos, configurável) — o personagem já andando de novo enquanto o
        // próprio golpe dele ainda estava na tela. UltimateRaioComRecuo() controla
        // quando essa trava liga/desliga.
        if (travandoUltimateAteRaioSumir && estadoAtual == EstadoAnim.Ultimate)
            return;

        // ── Avança o frame ────────────────────────────────────────────────
        Sprite[] frames = ObterFramesDoEstado(estadoAtual);
        float fps = ObterFpsDoEstado(estadoAtual);

        if (frames == null || frames.Length == 0 || fps <= 0f)
        {
            // Personagem ainda sem os sprites desse estado prontos (produção em
            // andamento). Enquanto isso não existia, faltar frames numa animação
            // "toca uma vez" (Hit/Special/Ultimate) travava o lutador PRA SEMPRE
            // nesse estado — o único lugar que volta animacaoUmaVezAtiva pra false
            // fica adiante, dentro do bloco de cronômetro, que a gente nunca
            // alcançava sem frame nenhum pra avançar. Sem sprite pra tocar, trata
            // como se a animação já tivesse terminado na hora — volta pro estado
            // anterior igual quando ela chega no último frame normalmente. Death é
            // exceção: não tem "estado anterior" pra voltar, e a partida já é
            // encerrada por FinalizarLuta() independente da animação terminar.
            if (animacaoUmaVezAtiva && estadoAtual != EstadoAnim.Death)
            {
                animacaoUmaVezAtiva = false;
                estadoAtual = estadoAnterior;
                frameAtual = 0;
                cronometroFrame = 0f;
                AplicarFrameAtual();
            }
            return;
        }

        cronometroFrame += Time.deltaTime;
        float intervalo = 1f / fps;

        if (cronometroFrame >= intervalo)
        {
            cronometroFrame -= intervalo;

            if (animacaoUmaVezAtiva && estadoAtual == EstadoAnim.Attack)
            {
                bool ultimoFrameAtk = frameAtual >= frames.Length - 1;

                if (ultimoFrameAtk)
                {
                    // Animação terminou — volta ao estado anterior
                    animacaoUmaVezAtiva = false;
                    estadoAtual = estadoAnterior;
                    frameAtual = 0;
                    cronometroFrame = 0f;
                    AplicarFrameAtual();
                    return;
                }

                frameAtual++;

                // Atualiza fase com base no frame atual
                int inicioHit     = dadosPersonagem != null ? dadosPersonagem.frameInicioHitbox : 1;
                int followThrough = dadosPersonagem != null ? dadosPersonagem.frameFollowThrough : -1;

                FaseAtaque faseAnterior = faseAtaqueAtual;

                if (frameAtual < inicioHit)
                    faseAtaqueAtual = FaseAtaque.Windup;
                else if (followThrough >= 0 && frameAtual == followThrough)
                    faseAtaqueAtual = FaseAtaque.FollowThrough;
                else if (frameAtual >= inicioHit)
                    faseAtaqueAtual = FaseAtaque.Hit;

                // Só reseta o "já aplicou dano" quando a FASE muda de verdade (entrou
                // agora no Hit, ou entrou agora no FollowThrough) — nunca a cada frame.
                // Antes resetava sempre aqui, então se a fase Hit durasse mais de um
                // frame de animação, cada frame aplicava o dano (e o gasto de energia
                // de quem defendia) de novo — 2 ou 3 vezes no mesmo golpe.
                if (faseAtaqueAtual != faseAnterior)
                    danoJaAplicado = false;

                AplicarFrameAtual();
                AplicarDanoAtaquePorFrame();
                return;
            }

            bool ultimoFrame = frameAtual >= frames.Length - 1;

            if (ultimoFrame && animacaoUmaVezAtiva)
            {
                if (estadoAtual == EstadoAnim.Death)
                {
                    AplicarFrameAtual();
                    return;
                }

                animacaoUmaVezAtiva = false;
                estadoAtual = estadoAnterior;
                frameAtual = 0;
                cronometroFrame = 0f;
                AplicarFrameAtual();
                return;
            }

            frameAtual = ultimoFrame ? 0 : frameAtual + 1;
            AplicarFrameAtual();
        }
    }

    void AplicarFrameAtual()
    {
        Sprite[] frames = ObterFramesDoEstado(estadoAtual);
        if (frames == null || frames.Length == 0) return;
        int idx = Mathf.Clamp(frameAtual, 0, frames.Length - 1);
        if (frames[idx] != null)
            spriteRenderer.sprite = frames[idx];

        if (estadoAtual == EstadoAnim.Ultimate && animacaoUmaVezAtiva &&
            dadosPersonagem.usaPaletaTintaUltimate && !paletaCriadaNesteUltimate &&
            idx == dadosPersonagem.indiceCriacaoPaletaUltimate)
        {
            paletaCriadaNesteUltimate = true;
            PaletaUltimateRenata.Criar(this, oponente);
        }

        if (estadoAtual == EstadoAnim.Ultimate && animacaoUmaVezAtiva &&
            dadosPersonagem.usaUltimateFrascosCarriero &&
            !frascosCarrieroArremessadosNesteUltimate && idx == 1)
        {
            frascosCarrieroArremessadosNesteUltimate = true;
            FrascoUltimateCarriero.CriarTres(this, oponente);
        }

        if (estadoAtual == EstadoAnim.Special && animacaoUmaVezAtiva &&
            dadosPersonagem.usaProjetilTintaEspecial &&
            !somPincelTocadoNesteEspecial &&
            idx == Mathf.Max(0, dadosPersonagem.frameDisparoProjetilTinta - 1))
        {
            somPincelTocadoNesteEspecial = true;
            TocarSom(ObterTrechoPincel(), dadosPersonagem.volumeEspecial);
        }

        if (estadoAtual == EstadoAnim.Special && animacaoUmaVezAtiva &&
            dadosPersonagem.usaProjetilTintaEspecial &&
            !projetilTintaDisparadoNesteEspecial &&
            idx == dadosPersonagem.frameDisparoProjetilTinta)
        {
            projetilTintaDisparadoNesteEspecial = true;
            ProjetilTintaEspecial.Criar(this, oponente);
        }
    }

    AudioClip ObterTrechoPincel()
    {
        AudioClip fonte = dadosPersonagem.somEspecial;
        if (fonte == null) return null;
        if (origemSomPincelCurto == fonte && somPincelCurto != null) return somPincelCurto;

        if (somPincelCurto != null)
            Destroy(somPincelCurto);
        somPincelCurto = null;
        origemSomPincelCurto = fonte;

        int canais = fonte.channels;
        int amostrasPorCanal = fonte.samples;
        int comprimento = Mathf.Min(amostrasPorCanal, Mathf.RoundToInt(fonte.frequency * 0.36f));
        if (canais <= 0 || comprimento <= 0 || comprimento == amostrasPorCanal)
            return fonte;

        float[] original = new float[amostrasPorCanal * canais];
        if (!fonte.GetData(original, 0))
            return fonte;

        // O MP3 tem mais duração que o gesto. Mantém o trecho em torno do pico
        // da pincelada e suaviza as bordas para não produzir um estalo no corte.
        int pico = 0;
        float maiorAmplitude = 0f;
        for (int i = 0; i < amostrasPorCanal; i++)
        for (int canal = 0; canal < canais; canal++)
        {
            float amplitude = Mathf.Abs(original[i * canais + canal]);
            if (amplitude > maiorAmplitude)
            {
                maiorAmplitude = amplitude;
                pico = i;
            }
        }

        int inicio = Mathf.Clamp(pico - Mathf.RoundToInt(fonte.frequency * 0.12f),
            0, amostrasPorCanal - comprimento);
        float[] trecho = new float[comprimento * canais];
        System.Array.Copy(original, inicio * canais, trecho, 0, trecho.Length);
        int rampa = Mathf.Max(1, Mathf.RoundToInt(fonte.frequency * 0.025f));
        for (int i = 0; i < rampa && i < comprimento; i++)
        for (int canal = 0; canal < canais; canal++)
        {
            trecho[i * canais + canal] *= i / (float)rampa;
            trecho[(comprimento - 1 - i) * canais + canal] *= i / (float)rampa;
        }

        somPincelCurto = AudioClip.Create(fonte.name + "_RenataCurto", comprimento,
            canais, fonte.frequency, false);
        if (!somPincelCurto.SetData(trecho, 0))
        {
            Destroy(somPincelCurto);
            somPincelCurto = null;
            return fonte;
        }

        return somPincelCurto;
    }

    // Usa uma pose de outro conjunto de frames sem trocar o estado de combate.
    // O salto do Jamanta usa estes frames enquanto o Rigidbody2D sobe e cai.
    void AplicarSpriteTemporario(Sprite[] frames, int indice)
    {
        if (spriteRenderer == null || frames == null || frames.Length == 0) return;
        int idx = Mathf.Clamp(indice, 0, frames.Length - 1);
        if (frames[idx] != null)
            spriteRenderer.sprite = frames[idx];
    }

    Sprite[] ObterFramesDoEstado(EstadoAnim estado)
    {
        if (dadosPersonagem == null) return null;
        switch (estado)
        {
            case EstadoAnim.Idle: return ComVarianteFogo(dadosPersonagem.framesIdle, dadosPersonagem.framesIdleFogo);
            case EstadoAnim.Move: return ComVarianteFogo(dadosPersonagem.framesMove, dadosPersonagem.framesMoveFogo);
            case EstadoAnim.Jump: return ComVarianteFogo(dadosPersonagem.framesJump, dadosPersonagem.framesJumpFogo);
            case EstadoAnim.Defend: return ComVarianteFogo(dadosPersonagem.framesDefend, dadosPersonagem.framesDefendFogo);
            case EstadoAnim.Attack: return ComVarianteFogo(dadosPersonagem.framesAttack, dadosPersonagem.framesAttackFogo);
            case EstadoAnim.Special:
                return bebendoEspecialCarriero && dadosPersonagem.usaEspecialCarriero &&
                    dadosPersonagem.framesSpecialBeber != null && dadosPersonagem.framesSpecialBeber.Length > 0
                    ? dadosPersonagem.framesSpecialBeber : dadosPersonagem.framesSpecial;
            case EstadoAnim.Ultimate: return dadosPersonagem.framesUltimate;
            case EstadoAnim.Hit: return dadosPersonagem.framesHit;
            case EstadoAnim.Death: return dadosPersonagem.framesDeath;
            default: return dadosPersonagem.framesIdle;
        }
    }

    // Enquanto a espada em chamas estiver ativa, troca pela variante em chamas do
    // estado — mas só se ela estiver preenchida. Personagem sem a variante (ou sem
    // o especial alternável ligado) continua usando os frames normais de sempre.
    Sprite[] ComVarianteFogo(Sprite[] normal, Sprite[] fogo)
    {
        if (espadaEmChamasAtiva && fogo != null && fogo.Length > 0) return fogo;
        return normal;
    }

    float ObterFpsDoEstado(EstadoAnim estado)
    {
        if (dadosPersonagem == null) return 6f;
        switch (estado)
        {
            case EstadoAnim.Idle: return dadosPersonagem.fpsIdle;
            case EstadoAnim.Move: return dadosPersonagem.fpsMove;
            case EstadoAnim.Jump: return dadosPersonagem.fpsJump;
            case EstadoAnim.Defend: return dadosPersonagem.fpsDefend;
            case EstadoAnim.Attack: return dadosPersonagem.fpsAttack;
            case EstadoAnim.Special: return dadosPersonagem.fpsSpecial;
            case EstadoAnim.Ultimate: return dadosPersonagem.fpsUltimate;
            case EstadoAnim.Hit: return dadosPersonagem.fpsHit;
            case EstadoAnim.Death: return dadosPersonagem.fpsDeath;
            default: return 6f;
        }
    }

    // ── Sistema de sons ───────────────────────────────────────────────────

    // Toca um AudioClip uma vez (PlayOneShot — não interrompe outros sons)
   void TocarSom(AudioClip clip, float volumeIndividual = 1f)
    {
        if (clip == null || audioSource == null)
            return;

        float volumeFinal = volumeIndividual;

        if (AudioManager.Instance != null)
            volumeFinal = AudioManager.Instance.ObterVolumeFinalEfeitos(
                dadosPersonagem.volumeEfeitos * volumeIndividual);

        audioSource.pitch = dadosPersonagem.pitchEfeitos;

        audioSource.PlayOneShot(clip, volumeFinal);
    }

    public void TocarEfeitoSonoro(AudioClip clip, float volumeIndividual = 1f)
    {
        if (dadosPersonagem != null)
            TocarSom(clip, volumeIndividual);
    }

    // Chamado pelo AudioManager (evento OnVolumeChanged) sempre que os sliders de som
    // são alterados. Necessário porque o som de passos fica em loop — os demais sons
    // (PlayOneShot) já pegam o volume correto no momento em que são tocados.
    void AtualizarVolumeSomEmLoop()
    {
        if (dadosPersonagem == null || audioSourcePassos == null) return;
        if (!audioSourcePassos.isPlaying) return;

        audioSourcePassos.volume = AudioManager.Instance != null
            ? AudioManager.Instance.ObterVolumeFinalEfeitos(
                dadosPersonagem.volumeEfeitos * dadosPersonagem.volumePassos)
            : dadosPersonagem.volumePassos;
    }

    // Detecta início de movimento (passos) e pouso no chão
    void AtualizarSons()
    {
        if (dadosPersonagem == null || audioSource == null || audioSourcePassos == null) return;

        bool estaMovendoAgora = Mathf.Abs(movimento) > 0.05f && estaNoChao
                                && !animacaoUmaVezAtiva; // não toca passos durante ataque/hit

        // Passos: inicia loop ao começar a andar, para ao parar.
        // Usa audioSourcePassos (dedicado) — assim o pitch/volume dos passos não é
        // afetado por outros efeitos (ataque, hit, etc.) tocados no meio do loop.
        if (dadosPersonagem.somPassos != null)
        {
            if (estaMovendoAgora && !estavaMovendoAntes)
            {
                audioSourcePassos.clip = dadosPersonagem.somPassos;
                audioSourcePassos.volume =
                    AudioManager.Instance != null
                        ? AudioManager.Instance.ObterVolumeFinalEfeitos(
                            dadosPersonagem.volumeEfeitos *
                            dadosPersonagem.volumePassos)
                        : dadosPersonagem.volumePassos;
                audioSourcePassos.pitch = dadosPersonagem.pitchEfeitos;
                audioSourcePassos.Play();
            }
            else if (!estaMovendoAgora && estavaMovendoAntes)
            {
                audioSourcePassos.Stop();
            }
        }

        // Pouso: toca som ao tocar o chão vindo do ar
        if (!estavaNoChaoBefore && estaNoChao && dadosPersonagem.somPouso != null)
            TocarSom(
                dadosPersonagem.somPouso,
                dadosPersonagem.volumePouso
            );

        estavaMovendoAntes = estaMovendoAgora;
        estavaNoChaoBefore = estaNoChao;
    }

    // ── Colisão com chão ──────────────────────────────────────────────────
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.layer != LayerMask.NameToLayer("Chao")) return;
        estaNoChao = true;

    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (collision.gameObject.layer == LayerMask.NameToLayer("Chao"))
            estaNoChao = true;
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (collision.gameObject.layer == LayerMask.NameToLayer("Chao"))
            estaNoChao = false;
    }
}
