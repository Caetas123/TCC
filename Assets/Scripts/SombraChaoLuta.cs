using UnityEngine;

/// <summary>Marca a posição dos pés no plano do chão das arenas em perspectiva.</summary>
public sealed class SombraChaoLuta : MonoBehaviour
{
    private Transform lutador;
    private SpriteRenderer corpo;
    private SpriteRenderer sombra;
    private float alturaChao;
    private Color corBase = new Color(0.02f, 0.025f, 0.04f, 0.42f);
    private static Sprite spriteSombra;

    public void Configurar(Transform alvo, SpriteRenderer spriteCorpo)
    {
        lutador = alvo;
        corpo = spriteCorpo;
        alturaChao = spriteCorpo.bounds.min.y + 0.03f;
        transform.position = new Vector3(alvo.position.x, alturaChao, alvo.position.z);
        sombra = gameObject.AddComponent<SpriteRenderer>();
        sombra.sprite = ObterSprite();
        sombra.color = corBase;
        sombra.sortingLayerID = spriteCorpo.sortingLayerID;
        sombra.sortingOrder = spriteCorpo.sortingOrder - 1;
        float largura = Mathf.Clamp(spriteCorpo.bounds.size.x * 0.78f, 0.7f, 1.5f);
        transform.localScale = new Vector3(largura / 0.32f, 1.4f, 1f);
    }

    private void LateUpdate()
    {
        if (lutador == null || corpo == null)
        {
            Destroy(gameObject);
            return;
        }
        transform.position = new Vector3(lutador.position.x, alturaChao, lutador.position.z);
        float alturaSalto = Mathf.Max(0f, corpo.bounds.min.y - alturaChao);
        Color cor = corBase;
        cor.a *= Mathf.Lerp(1f, 0.3f, Mathf.Clamp01(alturaSalto / 3f));
        sombra.color = cor;
        sombra.enabled = corpo.enabled;
    }

    private static Sprite ObterSprite()
    {
        if (spriteSombra != null) return spriteSombra;
        const int largura = 32;
        const int altura = 8;
        Texture2D textura = new Texture2D(largura, altura, TextureFormat.RGBA32, false);
        textura.filterMode = FilterMode.Point;
        textura.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[largura * altura];
        for (int y = 0; y < altura; y++)
            for (int x = 0; x < largura; x++)
            {
                float dx = (x + 0.5f - largura * 0.5f) / (largura * 0.5f);
                float dy = (y + 0.5f - altura * 0.5f) / (altura * 0.5f);
                if (dx * dx + dy * dy <= 1f)
                    pixels[y * largura + x] = new Color32(255, 255, 255, 255);
            }
        textura.SetPixels32(pixels);
        textura.Apply();
        spriteSombra = Sprite.Create(textura, new Rect(0, 0, largura, altura),
            new Vector2(0.5f, 0.5f), 100f);
        return spriteSombra;
    }
}
