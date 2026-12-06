using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Confere a mesma preferência na seleção e no controlador, restaurando PlayerPrefs.</summary>
public static class VerificarConfiguracaoIAEditor
{
    private static readonly string[] Chaves =
    {
        "PersonagemP1", "PersonagemP2",
        "IA_P1_Estilo_0", "IA_P1_Dificuldade_0",
        "IA_P2_Estilo_0", "IA_P2_Dificuldade_0"
    };

    [MenuItem("Tools/IA/Verificar configurações P1 e P2")]
    public static void Executar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Execute fora do Play Mode.");

        bool[] existia = new bool[Chaves.Length];
        int[] anterior = new int[Chaves.Length];
        for (int i = 0; i < Chaves.Length; i++)
        {
            existia[i] = PlayerPrefs.HasKey(Chaves[i]);
            if (existia[i]) anterior[i] = PlayerPrefs.GetInt(Chaves[i]);
        }

        GameObject selecaoObjeto = null, p1Objeto = null, p2Objeto = null;
        string resultado;
        try
        {
            selecaoObjeto = new GameObject("TesteSelecaoIA_Descartavel");
            p1Objeto = new GameObject("TesteIAP1_Descartavel");
            p2Objeto = new GameObject("TesteIAP2_Descartavel");
            TelaSelecaoPlayer selecao = selecaoObjeto.AddComponent<TelaSelecaoPlayer>();
            selecao.botoesPlayer1 = new Button[1];
            selecao.botoesPlayer2 = new Button[1];
            LutadorController2D lutadorP1 = p1Objeto.AddComponent<LutadorController2D>();
            LutadorController2D lutadorP2 = p2Objeto.AddComponent<LutadorController2D>();
            lutadorP1.numeroJogador = 1;
            lutadorP2.numeroJogador = 2;
            AIControllerLuta iaP1 = p1Objeto.AddComponent<AIControllerLuta>();
            AIControllerLuta iaP2 = p2Objeto.AddComponent<AIControllerLuta>();
            iaP1.lutador = lutadorP1;
            iaP2.lutador = lutadorP2;
            PlayerPrefs.SetInt("PersonagemP1", 0);
            PlayerPrefs.SetInt("PersonagemP2", 0);

            PlayerPrefs.SetInt("IA_P1_Estilo_0", 2);
            PlayerPrefs.SetInt("IA_P1_Dificuldade_0", 2);
            PlayerPrefs.SetInt("IA_P2_Estilo_0", 0);
            PlayerPrefs.SetInt("IA_P2_Dificuldade_0", 0);
            Conferir(selecao, iaP1, iaP2, 2, 2, 0, 0, "preferências distintas");

            for (int i = 2; i < Chaves.Length; i++) PlayerPrefs.DeleteKey(Chaves[i]);
            Conferir(selecao, iaP1, iaP2, 1, 0, 1, 0, "valores ausentes");

            PlayerPrefs.SetInt("IA_P1_Estilo_0", -7);
            PlayerPrefs.SetInt("IA_P1_Dificuldade_0", 999);
            PlayerPrefs.SetInt("IA_P2_Estilo_0", 8);
            PlayerPrefs.SetInt("IA_P2_Dificuldade_0", -2);
            Conferir(selecao, iaP1, iaP2, 0, 2, 2, 0, "valores fora do domínio");

            resultado = "APROVADO: P1/P2 isolados; seleção e controlador concordam com valores salvos, ausentes e inválidos.";
            Debug.Log("[Teste IA] " + resultado);
        }
        catch (Exception ex)
        {
            resultado = "REPROVADO: " + ex;
            Debug.LogError("[Teste IA] " + resultado);
        }
        finally
        {
            if (selecaoObjeto != null) UnityEngine.Object.DestroyImmediate(selecaoObjeto);
            if (p1Objeto != null) UnityEngine.Object.DestroyImmediate(p1Objeto);
            if (p2Objeto != null) UnityEngine.Object.DestroyImmediate(p2Objeto);
            for (int i = 0; i < Chaves.Length; i++)
            {
                if (existia[i]) PlayerPrefs.SetInt(Chaves[i], anterior[i]);
                else PlayerPrefs.DeleteKey(Chaves[i]);
            }
            PlayerPrefs.Save();
        }

        string caminho = Path.GetFullPath(Path.Combine(Application.dataPath,
            "../_CONTINUIDADE_IA/resultados/testes/unity-configuracoes-ia.txt"));
        File.WriteAllText(caminho, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz") + Environment.NewLine + resultado);
    }

    private static void Conferir(TelaSelecaoPlayer selecao, AIControllerLuta iaP1, AIControllerLuta iaP2,
        int estiloP1, int dificuldadeP1, int estiloP2, int dificuldadeP2, string cenario)
    {
        var metInit = typeof(TelaSelecaoPlayer).GetMethod("InicializarConfiguracoesIA", BindingFlags.Instance | BindingFlags.NonPublic);
        var metCarregar = typeof(AIControllerLuta).GetMethod("CarregarPerfilDoPlayerPrefs", BindingFlags.Instance | BindingFlags.NonPublic);
        if (metInit == null || metCarregar == null) throw new Exception("Método de configuração ausente.");
        metInit.Invoke(selecao, null);
        metCarregar.Invoke(iaP1, null);
        metCarregar.Invoke(iaP2, null);

        Exigir(Valor(selecao, "estilosP1") == estiloP1 && Valor(selecao, "dificuldadesP1") == dificuldadeP1,
            cenario + ": seleção P1 divergiu");
        Exigir(Valor(selecao, "estilosP2") == estiloP2 && Valor(selecao, "dificuldadesP2") == dificuldadeP2,
            cenario + ": seleção P2 divergiu");
        Exigir((int)iaP1.perfilIA == estiloP1 && (int)iaP1.dificuldadeIA == dificuldadeP1,
            cenario + ": controlador P1 divergiu");
        Exigir((int)iaP2.perfilIA == estiloP2 && (int)iaP2.dificuldadeIA == dificuldadeP2,
            cenario + ": controlador P2 divergiu");
    }

    private static int Valor(TelaSelecaoPlayer selecao, string nome)
    {
        var campo = typeof(TelaSelecaoPlayer).GetField(nome, BindingFlags.Instance | BindingFlags.NonPublic);
        if (campo == null) throw new Exception("Campo não encontrado: " + nome);
        return Convert.ToInt32(((Array)campo.GetValue(selecao)).GetValue(0));
    }

    private static void Exigir(bool condicao, string mensagem)
    {
        if (!condicao) throw new Exception(mensagem);
    }
}
