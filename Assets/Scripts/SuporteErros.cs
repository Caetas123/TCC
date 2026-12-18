using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public sealed class SuporteErros : MonoBehaviour
{
    private const string Endpoint = "https://the-last-teacher.vercel.app/api/support/diagnostics";
    private const string CodigoErro = "GAME_RUNTIME_EXCEPTION";
    private static readonly Color Fundo = new(0.06f, 0.1f, 0.16f);
    private static readonly Color Borda = new(0.23f, 0.35f, 0.49f);
    private static readonly Color Texto = new(0.89f, 0.93f, 0.98f);
    private static readonly Color Destaque = new(0.52f, 0.88f, 0.94f);

    private Diagnostico diagnostico;
    private bool enviando;
    private bool enviado;
    private float ultimoAviso = -30f;
    private string resposta;
    private GUIStyle titulo;
    private GUIStyle paragrafo;
    private GUIStyle botao;
    private GUIStyle primario;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Instalar()
    {
        if (Application.isEditor || Application.isBatchMode)
            return;
        var objeto = new GameObject(nameof(SuporteErros));
        DontDestroyOnLoad(objeto);
        objeto.AddComponent<SuporteErros>();
    }

    private void OnEnable() => Application.logMessageReceived += AoRegistrar;
    private void OnDisable() => Application.logMessageReceived -= AoRegistrar;

    private void AoRegistrar(string mensagem, string pilha, LogType tipo)
    {
        if (tipo != LogType.Exception || diagnostico != null || Time.unscaledTime - ultimoAviso < 25f)
            return;
        bool ingles = LanguageManager.Instance != null
            ? LanguageManager.Instance.CurrentLanguage == LanguageManager.Language.English
            : PlayerPrefs.GetInt("IdiomaSelecionado", 0) == 1;
        diagnostico = new Diagnostico
        {
            eventId = Guid.NewGuid().ToString(),
            locale = ingles ? "en" : "pt-br",
            gameVersion = Versao(Environment.GetEnvironmentVariable("TLT_GAME_VERSION") ?? Application.version),
            launcherVersion = Versao(Environment.GetEnvironmentVariable("TLT_LAUNCHER_VERSION"))
        };
        ultimoAviso = Time.unscaledTime;
    }

    private static string Versao(string valor)
    {
        if (!Version.TryParse(valor, out Version versao))
            return "";
        return versao.ToString();
    }

    private string T(string pt, string en) => diagnostico.locale == "en" ? en : pt;

    private void OnGUI()
    {
        if (diagnostico == null)
            return;
        PrepararTema();
        int profundidade = GUI.depth;
        Color cor = GUI.color;
        GUI.depth = -1000;
        Desenhar(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.7f));
        float largura = Mathf.Min(640, Screen.width - 24);
        var janela = new Rect((Screen.width - largura) / 2, (Screen.height - 315) / 2, largura, 315);
        Desenhar(janela, Borda);
        Desenhar(new Rect(janela.x + 2, janela.y + 2, janela.width - 4, janela.height - 4), Fundo);
        GUILayout.BeginArea(new Rect(janela.x + 18, janela.y + 18, janela.width - 36, janela.height - 36));
        GUILayout.Label(T("O jogo encontrou um problema", "The game encountered a problem"), titulo);
        GUILayout.Space(14);
        GUILayout.Label(T("Se quiser, envie o código do erro e as versões do jogo e do launcher à equipe.",
            "You can send the error code and the game and launcher versions to the team."), paragrafo);
        GUILayout.Space(10);
        GUILayout.Label(resposta ?? T("Código: " + CodigoErro, "Code: " + CodigoErro), paragrafo);
        GUILayout.FlexibleSpace();
        bool habilitado = GUI.enabled;
        GUI.enabled = habilitado && !enviando && !enviado;
        if (GUILayout.Button(T("Enviar à equipe", "Send to the team"), primario, GUILayout.Height(45)))
            StartCoroutine(Enviar(diagnostico));
        GUI.enabled = habilitado;
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(T("Copiar detalhes", "Copy error details"), botao, GUILayout.Height(40)))
        {
            GUIUtility.systemCopyBuffer = $"The Last Teacher\n{CodigoErro}\nGame: {diagnostico.gameVersion}\nLauncher: {diagnostico.launcherVersion}";
            resposta = T("Detalhes copiados.", "Error details copied.");
        }
        if (GUILayout.Button(T("Fechar", "Close"), botao, GUILayout.Height(40)))
        {
            diagnostico = null;
            resposta = null;
            enviado = false;
        }
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
        GUI.color = cor;
        GUI.depth = profundidade;
    }

    private IEnumerator Enviar(Diagnostico dados)
    {
        enviando = true;
        resposta = T("Enviando…", "Sending…");
        using var requisicao = new UnityWebRequest(Endpoint, UnityWebRequest.kHttpVerbPOST)
        {
            uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(dados))),
            downloadHandler = new DownloadHandlerBuffer(),
            timeout = 10,
            redirectLimit = 0
        };
        requisicao.SetRequestHeader("Content-Type", "application/json");
        yield return requisicao.SendWebRequest();
        enviando = false;
        if (diagnostico != dados)
            yield break;
        enviado = requisicao.result == UnityWebRequest.Result.Success;
        resposta = enviado
            ? T($"Erro enviado. Protocolo: {dados.eventId}", $"Report sent. Reference: {dados.eventId}")
            : T("Não foi possível enviar. Tente novamente ou copie os detalhes.",
                "We could not send the report. Try again or copy the details.");
    }

    private void PrepararTema()
    {
        if (titulo != null)
            return;
        titulo = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = Destaque } };
        paragrafo = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true, normal = { textColor = Texto } };
        botao = new GUIStyle(GUI.skin.button) { fontSize = 14, wordWrap = true };
        primario = new GUIStyle(botao) { fontStyle = FontStyle.Bold, normal = { textColor = Destaque } };
    }

    private static void Desenhar(Rect area, Color cor)
    {
        GUI.color = cor;
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    [Serializable]
    private sealed class Diagnostico
    {
        public string eventId;
        public string component = "game";
        public string locale;
        public string code = CodigoErro;
        public string gameVersion;
        public string launcherVersion;
    }
}
