using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

public class PauseManager : MonoBehaviour
{
    [Header("Painel de Pause")]
    public GameObject painelPause;

    [Header("Primeiro botão do pause")]
    public GameObject primeiroBotaoPause;

    [Header("Trilha do menu de pause")]
    [SerializeField] private AudioClip musicaMenuPause;

    [Header("Bloqueio automático")]
    [Tooltip("Arraste aqui o GameManagerLuta da cena (opcional — só é usado na cena de luta). Se preenchido, o Esc é ignorado enquanto a luta já tiver terminado ou estiver mostrando a tela de round/vencedor.")]
    public GameManagerLuta gameManagerLuta;

    private bool pausado = false;
    private ConfiguracoesManager configuracoesManager;
    private CanvasGroup grupoPause;
    private readonly List<Renderer> renderizadoresLutadores = new List<Renderer>();
    private readonly List<bool> estadoRenderizadoresLutadores = new List<bool>();

    void Start()
    {
        if (painelPause != null)
            painelPause.SetActive(false);

        if (gameManagerLuta == null)
            gameManagerLuta = FindFirstObjectByType<GameManagerLuta>();

        configuracoesManager = FindFirstObjectByType<ConfiguracoesManager>();
    }

    void OnDestroy()
    {
        // Time.timeScale é global e não é reiniciado automaticamente quando a
        // cena muda. Se algum botão sair da luta enquanto ela estiver pausada
        // (inclusive depois de aplicar uma resolução), a próxima cena não pode
        // herdar a física e o cronômetro congelados.
        if (pausado)
        {
            Time.timeScale = 1f;
            DefinirMenuPauseAtivo(false);
        }
    }

    void Update()
    {
        if (UIInputUtility.WasCancelPressed())
        {
            // Dentro das configurações abertas a partir do pause, o ESC deve
            // voltar ao pause e manter a luta congelada.
            if (pausado && configuracoesManager != null &&
                configuracoesManager.EstaAberta())
            {
                configuracoesManager.FecharConfiguracoes();
                return;
            }

            // Não deixa abrir o pause em cima da tela de Round Win / Vencedor, nem depois
            // que a luta já terminou — era isso que abria o menu por cima do "WINNER".
            if (!pausado && gameManagerLuta != null && !gameManagerLuta.PodePausar())
                return;

            if (pausado)
                Continuar();
            else
                Pausar();
        }

        if (pausado && (configuracoesManager == null || !configuracoesManager.EstaAberta())
            && UIInputUtility.WasPlayerConfirmPressed())
        {
            UIInputUtility.SubmitSelected();
        }
    }

    public void Pausar()
    {
        if (pausado)
            return;

        if (painelPause != null)
        {
            painelPause.SetActive(true);
            SonsBotoesUI.RegistrarModal(painelPause);
            DefinirInteracaoPainelPause(true);
        }

        OcultarLutadores();
        DefinirMenuPauseAtivo(true);
        Time.timeScale = 0f;
        pausado = true;

        SelecionarBotaoComAtraso(primeiroBotaoPause);
    }

    public bool EstaPausado() => pausado;

    public void ReabrirPainelPause()
    {
        if (!pausado) return;

        if (painelPause != null)
            painelPause.SetActive(true);

        DefinirInteracaoPainelPause(true);

        OcultarLutadores();
        DefinirMenuPauseAtivo(true);
        Time.timeScale = 0f;
        SelecionarBotaoComAtraso(primeiroBotaoPause);
    }

    public void Continuar()
    {
        if (painelPause != null)
        {
            painelPause.SetActive(false);
            SonsBotoesUI.RemoverModal(painelPause);
        }

        RestaurarLutadores();
        DefinirMenuPauseAtivo(false);
        Time.timeScale = 1f;
        pausado = false;

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    public void DefinirInteracaoPainelPause(bool ativo)
    {
        if (painelPause == null)
            return;

        if (grupoPause == null)
        {
            grupoPause = painelPause.GetComponent<CanvasGroup>();
            if (grupoPause == null)
                grupoPause = painelPause.AddComponent<CanvasGroup>();
        }

        grupoPause.interactable = ativo;
        grupoPause.blocksRaycasts = ativo;
    }

    public void Reiniciar()
    {
        DefinirMenuPauseAtivo(false);
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void VoltarMenu()
    {
        DefinirMenuPauseAtivo(false);
        Time.timeScale = 1f;
        SceneManager.LoadScene("TelaInicial");
    }

    public void VoltarSelecaoPersonagem()
    {
        DefinirMenuPauseAtivo(false);
        Time.timeScale = 1f;
        SceneManager.LoadScene("SelecaoPlayer");
    }

    private void DefinirMenuPauseAtivo(bool ativo)
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.DefinirMenuPauseAtivo(ativo, musicaMenuPause);
    }

    public void AbrirConfiguracoes()
    {
        // A cena Configuracoes não existe; o fluxo atual usa o painel embutido.
        if (configuracoesManager == null)
            configuracoesManager = FindFirstObjectByType<ConfiguracoesManager>();

        if (configuracoesManager != null)
            configuracoesManager.AbrirPainelPrincipal();
    }

    // Pausar o tempo não remove os sprites já renderizados. Na luta, os
    // lutadores também precisam ficar invisíveis enquanto o pause ou as
    // configurações estiverem abertas, sem desativar os GameObjects e perder
    // o estado da partida.
    void OcultarLutadores()
    {
        RestaurarLutadores();

        LutadorController2D[] lutadores = FindObjectsByType<LutadorController2D>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (LutadorController2D lutador in lutadores)
        {
            Renderer[] renderizadores = lutador.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderizador in renderizadores)
            {
                if (renderizador == null)
                    continue;

                renderizadoresLutadores.Add(renderizador);
                estadoRenderizadoresLutadores.Add(renderizador.enabled);
                renderizador.enabled = false;
            }
        }
    }

    void RestaurarLutadores()
    {
        for (int i = 0; i < renderizadoresLutadores.Count; i++)
        {
            Renderer renderizador = renderizadoresLutadores[i];
            if (renderizador != null)
                renderizador.enabled = estadoRenderizadoresLutadores[i];
        }

        renderizadoresLutadores.Clear();
        estadoRenderizadoresLutadores.Clear();
    }

    void SelecionarBotaoComAtraso(GameObject botao)
    {
        if (botao == null)
            return;

        StartCoroutine(SelecionarNoProximoFrame(botao));
    }

    IEnumerator SelecionarNoProximoFrame(GameObject botao)
    {
        yield return null;

        if (configuracoesManager != null && configuracoesManager.EstaAberta())
            yield break;

        if (EventSystem.current == null || botao == null)
            yield break;

        Selectable selecionavel = botao.GetComponent<Selectable>();
        if (selecionavel == null || !selecionavel.IsActive() || !selecionavel.IsInteractable())
            yield break;

        EventSystem.current.SetSelectedGameObject(null);
        EventSystem.current.SetSelectedGameObject(botao);
    }
}
