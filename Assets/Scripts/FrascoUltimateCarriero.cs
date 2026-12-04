using System.Collections.Generic;
using UnityEngine;

/// <summary>Um dos três frascos do ultimate: acerto direto causa dano e efeito; queda só efeito.</summary>
public class FrascoUltimateCarriero : MonoBehaviour
{
    private const float DuracaoEfeito = 12f;
    private const float TempoVooPlanejado = 1.8f;
    private const float GravidadeFrasco = 1.6f;
    private const float FpsAnimacao = 12f;
    private static readonly List<FrascoUltimateCarriero> ativos = new List<FrascoUltimateCarriero>();

    private LutadorController2D origem;
    private LutadorController2D alvo;
    private LutadorController2D.EfeitoCarriero efeito;
    private Sprite[] frames;
    private SpriteRenderer visual;
    private CircleCollider2D colisor;
    private Rigidbody2D corpo;
    private float alturaChao;
    private float tempo;
    private bool atingiu;
    private bool pousado;

    public static void CriarTres(LutadorController2D lutador, LutadorController2D oponente)
    {
        if (lutador == null || oponente == null || lutador.dadosPersonagem == null ||
            lutador.spriteRenderer == null || lutador.EstaMorto())
            return;

        DadosPersonagem dados = lutador.dadosPersonagem;
        if (dados.framesFrascoUltimateCarriero == null ||
            dados.framesFrascoUltimateCarriero.Length != 4 ||
            dados.framesFrascoUltimateCarriero[0] == null ||
            dados.framesFrascoUltimateCarriero[1] == null ||
            dados.framesFrascoUltimateCarriero[2] == null ||
            dados.framesFrascoUltimateCarriero[3] == null)
        {
            Debug.LogWarning("Configure os quatro frames do frasco no asset do Carriero.");
            return;
        }

        Bounds lutadorBounds = lutador.spriteRenderer.bounds;
        Bounds alvoBounds = oponente.spriteRenderer != null
            ? oponente.spriteRenderer.bounds : new Bounds(oponente.transform.position, Vector3.one);
        float direcao = lutador.transform.localScale.x >= 0f ? 1f : -1f;
        Vector3 mao = new Vector3(
            lutadorBounds.center.x + direcao * lutadorBounds.extents.x * 0.75f,
            lutadorBounds.min.y + lutadorBounds.size.y * 0.63f,
            lutador.transform.position.z - 0.1f);

        float espacamento = Mathf.Max(1.5f, alvoBounds.size.x * 0.9f);
        float centro = alvoBounds.center.x;
        Camera cameraCena = Camera.main;
        if (cameraCena != null)
        {
            float distanciaCamera = Mathf.Abs(cameraCena.transform.position.z - mao.z);
            float minX = cameraCena.ViewportToWorldPoint(new Vector3(0.04f, 0.5f, distanciaCamera)).x;
            float maxX = cameraCena.ViewportToWorldPoint(new Vector3(0.96f, 0.5f, distanciaCamera)).x;
            if (maxX > minX)
            {
                espacamento = Mathf.Min(espacamento, (maxX - minX) * 0.3f);
                centro = Mathf.Clamp(centro, minX + espacamento, maxX - espacamento);
            }
        }

        for (int i = 0; i < 3; i++)
        {
            Vector3 saida = mao + new Vector3(direcao * (i - 1) * 0.13f, i * 0.08f, -i * 0.01f);
            float destinoX = centro + (i - 1) * espacamento;
            Criar(lutador, oponente, (LutadorController2D.EfeitoCarriero)(i + 1),
                saida, destinoX, dados.framesFrascoUltimateCarriero);
        }
    }

    private static void Criar(LutadorController2D lutador, LutadorController2D oponente,
        LutadorController2D.EfeitoCarriero tipo, Vector3 saida, float destinoX, Sprite[] sprites)
    {
        // O collider do piso é maior que a área visível em algumas arenas.
        // Os pés do alvo são a referência comum que coincide com o chão
        // desenhado em todas elas.
        float chaoY = oponente.spriteRenderer != null
            ? oponente.spriteRenderer.bounds.min.y : oponente.transform.position.y;

        GameObject objeto = new GameObject("FrascoUltimateCarriero_" + tipo);
        objeto.transform.position = saida;
        objeto.transform.localScale = Vector3.one *
            Mathf.Max(1f, Mathf.Abs(lutador.transform.localScale.y));

        SpriteRenderer sr = objeto.AddComponent<SpriteRenderer>();
        sr.sprite = sprites[0];
        sr.color = tipo == LutadorController2D.EfeitoCarriero.Fogo
            ? new Color(1f, 0.48f, 0.37f)
            : tipo == LutadorController2D.EfeitoCarriero.Lentidao
                ? new Color(0.72f, 0.52f, 1f)
                : new Color(0.75f, 0.85f, 0.87f);
        sr.sortingLayerID = lutador.spriteRenderer.sortingLayerID;
        sr.sortingOrder = lutador.spriteRenderer.sortingOrder + 5;

        CircleCollider2D col = objeto.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.075f;

        Rigidbody2D rb = objeto.AddComponent<Rigidbody2D>();
        rb.gravityScale = GravidadeFrasco;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        float gravidade = Physics2D.gravity.y * GravidadeFrasco;
        float velocidadeY = (chaoY + col.radius * objeto.transform.localScale.y -
            saida.y - 0.5f * gravidade * TempoVooPlanejado * TempoVooPlanejado) /
            TempoVooPlanejado;
        rb.linearVelocity = new Vector2((destinoX - saida.x) / TempoVooPlanejado,
            Mathf.Max(3f, velocidadeY));

        FrascoUltimateCarriero frasco = objeto.AddComponent<FrascoUltimateCarriero>();
        frasco.origem = lutador;
        frasco.alvo = oponente;
        frasco.efeito = tipo;
        frasco.frames = sprites;
        frasco.visual = sr;
        frasco.colisor = col;
        frasco.corpo = rb;
        frasco.alturaChao = chaoY;
        ativos.Add(frasco);
        // Tempo de segurança; frascos que pousam aguardam o fim do efeito.
        Destroy(objeto, 15f);
    }

    private void Update()
    {
        if (origem == null || alvo == null || origem.EstaMorto() || alvo.EstaMorto())
        {
            Destroy(gameObject);
            return;
        }
        // Acerto direto some no ato. Um frasco no chão precisa continuar
        // visível até terminar o mesmo efeito de 12 segundos que aplicou.
        if (atingiu && !pousado)
        {
            Destroy(gameObject);
            return;
        }
        // Ao tocar o chão, mantém exatamente o frame em que caiu.
        if (pousado)
            return;
        tempo += Time.deltaTime;
        int indice = Mathf.FloorToInt(tempo * FpsAnimacao) % frames.Length;
        if (frames[indice] != null)
            visual.sprite = frames[indice];
    }

    private void FixedUpdate()
    {
        if (atingiu || corpo == null || origem == null || alvo == null ||
            corpo.linearVelocity.y >= 0f)
            return;

        if (colisor == null) return;
        float proximaAltura = corpo.position.y + corpo.linearVelocity.y * Time.fixedDeltaTime;
        float raioVertical = colisor.bounds.extents.y;
        float baseAtual = corpo.position.y - raioVertical;
        float baseProxima = proximaAltura - raioVertical;
        if (baseAtual > alturaChao && baseProxima > alturaChao)
            return;

        // Se o frasco encontrar o pé do rival no mesmo passo em que toca o
        // chão, o contato direto tem prioridade sobre o efeito de área.
        if (TocandoAlvo())
            ImpactoDireto();
        else
            ImpactoNoChao();
    }

    private bool TocandoAlvo()
    {
        Collider2D colisorAlvo = alvo != null ? alvo.GetComponent<Collider2D>() : null;
        return colisorAlvo != null && colisor != null &&
            colisor.bounds.Intersects(colisorAlvo.bounds);
    }

    private void OnTriggerEnter2D(Collider2D outro)
    {
        if (atingiu || outro == null)
            return;
        LutadorController2D tocado = outro.GetComponentInParent<LutadorController2D>();
        if (tocado == origem)
            return;
        if (tocado == alvo)
        {
            ImpactoDireto();
            return;
        }
        if (outro.gameObject.layer == LayerMask.NameToLayer("Chao"))
            ImpactoNoChao();
    }

    private void ImpactoDireto()
    {
        if (atingiu) return;
        atingiu = true;
        TocarSomDeImpacto();
        if (origem != null && alvo != null && !alvo.EstaMorto())
        {
            alvo.ReceberDano(Mathf.Max(1, origem.dadosPersonagem.danoDiretoFrascoCarriero), origem);
            if (!alvo.EstaMorto())
                alvo.AplicarEfeitoFrascoCarriero(efeito, DuracaoEfeito,
                    origem.dadosPersonagem.danoQueimacaoPorSegundo);
        }
        Destroy(gameObject);
    }

    private void ImpactoNoChao()
    {
        if (atingiu) return;
        if (TocandoAlvo())
        {
            ImpactoDireto();
            return;
        }
        atingiu = true;
        pousado = true;
        TocarSomDeImpacto();
        // Os sprites dos frascos têm o pivô na própria base. A altura visual
        // do pé é, portanto, a posição exata de pouso; o raio do collider não
        // entra no cálculo para não deixar o frasco flutuando.
        float yPouso = alturaChao;
        if (corpo != null)
        {
            corpo.linearVelocity = Vector2.zero;
            corpo.gravityScale = 0f;
            corpo.bodyType = RigidbodyType2D.Kinematic;
            corpo.position = new Vector2(corpo.position.x, yPouso);
        }
        if (colisor != null) colisor.enabled = false;
        if (visual != null)
            transform.position = new Vector3(transform.position.x,
                yPouso, transform.position.z);
        if (origem != null && alvo != null && !alvo.EstaMorto() && alvo.spriteRenderer != null)
        {
            Vector2 pes = new Vector2(alvo.spriteRenderer.bounds.center.x,
                alvo.spriteRenderer.bounds.min.y);
            Vector2 impacto = new Vector2(transform.position.x, alturaChao);
            float raio = Mathf.Max(0.1f, origem.dadosPersonagem.raioEfeitoChaoFrascoCarriero);
            if (Vector2.Distance(pes, impacto) <= raio)
                alvo.AplicarEfeitoFrascoCarriero(efeito, DuracaoEfeito,
                    origem.dadosPersonagem.danoQueimacaoPorSegundo);
        }
        Destroy(gameObject, DuracaoEfeito);
    }

    private void TocarSomDeImpacto()
    {
        if (origem == null || origem.dadosPersonagem == null)
            return;

        origem.TocarEfeitoSonoro(
            origem.dadosPersonagem.somQuebraFrascoCarriero,
            origem.dadosPersonagem.volumeUltimate);
    }

    public static void LimparTodos()
    {
        for (int i = ativos.Count - 1; i >= 0; i--)
            if (ativos[i] != null)
                Destroy(ativos[i].gameObject);
        ativos.Clear();
    }

    private void OnDestroy()
    {
        ativos.Remove(this);
    }
}
