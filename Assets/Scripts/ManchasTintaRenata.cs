using System.Collections.Generic;
using UnityEngine;

/// <summary>Respingos pequenos recortados nos pixels visíveis de cada frame.</summary>
public class ManchasTintaRenata : MonoBehaviour
{
    private const int MaximoManchas = 4;
    private const float DuracaoMancha = 6f;
    private static readonly List<ManchasTintaRenata> ativas = new List<ManchasTintaRenata>();
    private static readonly List<GameObject> manchasChao = new List<GameObject>();
    private static Sprite spriteManchaChao;
    private static readonly Dictionary<Sprite, byte[]> opacidadePorSprite = new Dictionary<Sprite, byte[]>();
    private static readonly Vector2[] Posicoes =
    {
        new Vector2(0.50f, 0.54f), new Vector2(0.65f, 0.61f),
        new Vector2(0.35f, 0.61f), new Vector2(0.53f, 0.40f)
    };

    private readonly List<Marca> marcas = new List<Marca>();
    private readonly Dictionary<Sprite, Sprite> sobreposicoes = new Dictionary<Sprite, Sprite>();
    private SpriteRenderer personagem;
    private SpriteRenderer tinta;
    private GameObject raiz;
    private Sprite ultimoSprite;
    private int proximoIndice;

    private struct Marca
    {
        public Color32 cor;
        public int posicao;
        public float expiraEm;
    }

    public static void Aplicar(LutadorController2D lutador, Vector3 impacto, Color cor)
    {
        if (lutador == null || lutador.spriteRenderer == null)
            return;
        ManchasTintaRenata efeito = lutador.GetComponent<ManchasTintaRenata>();
        if (efeito == null)
        {
            efeito = lutador.gameObject.AddComponent<ManchasTintaRenata>();
            efeito.Inicializar(lutador.spriteRenderer);
        }
        efeito.Adicionar(cor);
    }

    public static void LimparTodas()
    {
        for (int i = ativas.Count - 1; i >= 0; i--)
            if (ativas[i] != null)
            {
                if (ativas[i].tinta != null)
                    ativas[i].tinta.enabled = false;
                Destroy(ativas[i]);
            }
        ativas.Clear();
        for (int i = manchasChao.Count - 1; i >= 0; i--)
            if (manchasChao[i] != null) Destroy(manchasChao[i]);
        manchasChao.Clear();
        opacidadePorSprite.Clear();
    }

    public static void AplicarNoChao(Vector3 posicao, Color cor, SpriteRenderer referencia)
    {
        manchasChao.RemoveAll(item => item == null);
        // Respingos curtos no plano do piso; não permanecem entre rounds.
        if (manchasChao.Count >= 12)
        {
            Destroy(manchasChao[0]);
            manchasChao.RemoveAt(0);
        }
        GameObject objeto = new GameObject("TintaNoChao_Renata");
        objeto.transform.position = posicao;
        SpriteRenderer visual = objeto.AddComponent<SpriteRenderer>();
        visual.sprite = ObterSpriteManchaChao();
        visual.color = new Color(cor.r * 0.40f, cor.g * 0.40f, cor.b * 0.40f, 0.90f);
        if (referencia != null)
        {
            visual.sortingLayerID = referencia.sortingLayerID;
            visual.sortingOrder = referencia.sortingOrder - 1;
        }
        manchasChao.Add(objeto);
        Destroy(objeto, DuracaoMancha);
    }

    private static Sprite ObterSpriteManchaChao()
    {
        if (spriteManchaChao != null) return spriteManchaChao;
        const int largura = 30, altura = 9;
        Texture2D textura = new Texture2D(largura, altura, TextureFormat.RGBA32, false);
        textura.filterMode = FilterMode.Point;
        Color32[] pixels = new Color32[largura * altura];
        for (int y = 0; y < altura; y++)
        for (int x = 0; x < largura; x++)
        {
            float dx = (x - 14.5f) / 14f, dy = (y - 4f) / 4f;
            if (dx * dx + dy * dy + ((x * 13 + y * 7) % 7 - 3) * 0.025f < 1f)
                pixels[y * largura + x] = Color.white;
        }
        textura.SetPixels32(pixels);
        textura.Apply(false, true);
        spriteManchaChao = Sprite.Create(textura, new Rect(0, 0, largura, altura),
            new Vector2(0.5f, 0.5f), 27f);
        return spriteManchaChao;
    }

    private void Inicializar(SpriteRenderer rendererPersonagem)
    {
        personagem = rendererPersonagem;
        raiz = new GameObject("TintaNoPersonagem_Renata");
        raiz.transform.SetParent(personagem.transform, false);
        tinta = raiz.AddComponent<SpriteRenderer>();
        tinta.color = Color.white;
        ativas.Add(this);
    }

    private void Adicionar(Color cor)
    {
        if (marcas.Count == MaximoManchas)
            marcas.RemoveAt(0);
        marcas.Add(new Marca
        {
            cor = cor,
            posicao = proximoIndice++ % Posicoes.Length,
            expiraEm = Time.time + DuracaoMancha
        });
        InvalidarSobreposicoes();
        AtualizarVisual();
    }

    private void LateUpdate()
    {
        if (personagem == null || tinta == null)
        {
            Destroy(this);
            return;
        }
        bool mudou = false;
        for (int i = marcas.Count - 1; i >= 0; i--)
            if (Time.time >= marcas[i].expiraEm)
            {
                marcas.RemoveAt(i);
                mudou = true;
            }
        if (mudou)
            InvalidarSobreposicoes();
        // Mantém o componente vivo para aceitar o próximo disparo no mesmo frame.
        if (mudou || ultimoSprite != personagem.sprite)
            AtualizarVisual();
        tinta.sortingLayerID = personagem.sortingLayerID;
        tinta.sortingOrder = personagem.sortingOrder + 1;
        tinta.flipX = personagem.flipX;
        tinta.flipY = personagem.flipY;
        tinta.enabled = personagem.enabled && marcas.Count > 0;
    }

    private void AtualizarVisual()
    {
        ultimoSprite = personagem.sprite;
        if (ultimoSprite == null || marcas.Count == 0)
        {
            tinta.sprite = null;
            return;
        }
        if (!sobreposicoes.TryGetValue(ultimoSprite, out Sprite sobreposicao))
        {
            sobreposicao = CriarSobreposicao(ultimoSprite);
            sobreposicoes.Add(ultimoSprite, sobreposicao);
        }
        tinta.sprite = sobreposicao;
    }

    private Sprite CriarSobreposicao(Sprite sprite)
    {
        int largura = Mathf.RoundToInt(sprite.rect.width);
        int altura = Mathf.RoundToInt(sprite.rect.height);
        byte[] alpha = ObterOpacidade(sprite, largura, altura);
        Color32[] pixels = new Color32[largura * altura];
        int minX = largura, minY = altura, maxX = 0, maxY = 0;
        for (int y = 0; y < altura; y++)
        for (int x = 0; x < largura; x++)
            if (alpha[y * largura + x] > 80)
            {
                minX = Mathf.Min(minX, x);
                minY = Mathf.Min(minY, y);
                maxX = Mathf.Max(maxX, x);
                maxY = Mathf.Max(maxY, y);
            }

        if (minX <= maxX)
        {
            int raio = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(maxX - minX, maxY - minY) * 0.08f), 2, 5);
            foreach (Marca marca in marcas)
            {
                Vector2 ponto = Posicoes[marca.posicao];
                int cx = Mathf.RoundToInt(Mathf.Lerp(minX, maxX, ponto.x));
                int cy = Mathf.RoundToInt(Mathf.Lerp(minY, maxY, ponto.y));
                // Busca um pixel sólido próximo: cada bola deixa tinta mesmo
                // quando a pose atual desloca o torso alguns pixels.
                int melhor = -1, distancia = int.MaxValue;
                for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    int indice = y * largura + x;
                    int d = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                    if (alpha[indice] > 80 && d < distancia)
                    {
                        melhor = indice;
                        distancia = d;
                    }
                }
                if (melhor < 0)
                    continue;
                cx = melhor % largura;
                cy = melhor / largura;
                for (int y = Mathf.Max(0, cy - raio - 1); y <= Mathf.Min(altura - 1, cy + raio + 1); y++)
                for (int x = Mathf.Max(0, cx - raio - 1); x <= Mathf.Min(largura - 1, cx + raio + 1); x++)
                {
                    int dx = x - cx, dy = y - cy;
                    float forma = dx * dx + dy * dy * 0.82f + ((x * 7 + y * 11) % 5) - 2;
                    int indice = y * largura + x;
                    if (forma > raio * raio || alpha[indice] < 40)
                        continue;
                    byte opacidade = (byte)Mathf.Min(alpha[indice], forma > (raio - 1) * (raio - 1) ? 215 : 255);
                    pixels[indice] = new Color32((byte)(marca.cor.r * 0.40f),
                        (byte)(marca.cor.g * 0.40f), (byte)(marca.cor.b * 0.40f), opacidade);
                }
            }
        }
        Texture2D textura = new Texture2D(largura, altura, TextureFormat.RGBA32, false);
        textura.filterMode = FilterMode.Point;
        textura.wrapMode = TextureWrapMode.Clamp;
        textura.SetPixels32(pixels);
        textura.Apply(false, true);
        Sprite resultado = Sprite.Create(textura, new Rect(0, 0, largura, altura),
            new Vector2(sprite.pivot.x / largura, sprite.pivot.y / altura),
            sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        resultado.name = "Respingos_Renata_" + sprite.name;
        return resultado;
    }

    private static byte[] ObterOpacidade(Sprite sprite, int largura, int altura)
    {
        if (opacidadePorSprite.TryGetValue(sprite, out byte[] alpha))
            return alpha;
        Texture2D origem = sprite.texture;
        RenderTexture temporaria = RenderTexture.GetTemporary(origem.width, origem.height, 0,
            RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
        RenderTexture anterior = RenderTexture.active;
        Texture2D leitura = new Texture2D(largura, altura, TextureFormat.RGBA32, false);
        try
        {
            Graphics.Blit(origem, temporaria);
            RenderTexture.active = temporaria;
            Rect recorte = sprite.textureRect;
            leitura.ReadPixels(new Rect(recorte.x, recorte.y, largura, altura), 0, 0, false);
            Color32[] cores = leitura.GetPixels32();
            alpha = new byte[cores.Length];
            for (int i = 0; i < cores.Length; i++)
                alpha[i] = cores[i].a;
            opacidadePorSprite.Add(sprite, alpha);
            return alpha;
        }
        finally
        {
            RenderTexture.active = anterior;
            RenderTexture.ReleaseTemporary(temporaria);
            Destroy(leitura);
        }
    }

    private void InvalidarSobreposicoes()
    {
        if (tinta != null)
            tinta.sprite = null;
        foreach (Sprite sprite in sobreposicoes.Values)
            if (sprite != null)
            {
                Destroy(sprite.texture);
                Destroy(sprite);
            }
        sobreposicoes.Clear();
        ultimoSprite = null;
    }

    private void OnDestroy()
    {
        ativas.Remove(this);
        InvalidarSobreposicoes();
        if (raiz != null)
            Destroy(raiz);
    }
}
