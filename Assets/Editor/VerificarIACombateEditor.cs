using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>Verificações de ciclo de vida em Edit Mode, executadas pelo menu Tools/IA.</summary>
public static class VerificarIACombateEditor
{
    [MenuItem("Tools/IA/Verificar memória e ciclo de vida")]
    public static void Executar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Execute esta verificação fora do Play Mode.");

        GameObject objetoIA = null;
        GameObject objetoOponente = null;
        string resultado;
        try
        {
            objetoIA = new GameObject("TesteIA_Descartavel");
            objetoOponente = new GameObject("TesteOponente_Descartavel");
            LutadorController2D lutador = objetoIA.AddComponent<LutadorController2D>();
            LutadorController2D oponente = objetoOponente.AddComponent<LutadorController2D>();
            AIControllerLuta ia = objetoIA.AddComponent<AIControllerLuta>();
            ia.lutador = lutador;

            FieldInfo campoMemoria = typeof(AIControllerLuta).GetField("memoriaOponente", BindingFlags.Instance | BindingFlags.NonPublic);
            if (campoMemoria == null) throw new Exception("Campo de memória não encontrado.");
            var memoria = (MemoriaCombateIA)campoMemoria.GetValue(ia);
            memoria.Registrar(1, 2f);
            memoria.Registrar(1, 2.2f);
            memoria.Registrar(2, 3f);
            ia.ResetarParaNovoRound();
            Exigir(memoria.Quantidade == 3, "IA-01: reset de round apagou memória de partida");
            ia.ResetarParaNovaPartida();
            Exigir(memoria.Quantidade == 0, "IA-01: nova partida preservou memória antiga");

            lutador.oponente = oponente;
            memoria.Registrar(1, 2f);
            typeof(AIControllerLuta).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ia, null);
            Exigir(ia.oponente == oponente && memoria.Quantidade == 0,
                "IA-02: referência tardia não foi vinculada com memória nova");

            lutador.controladoPorIA = true;
            lutador.IA_DefinirMovimento(0.7f);
            lutador.IA_DefinirDefesa(true);
            lutador.IA_SolicitarAtaque();
            ia.enabled = false;
            bool eventoAutomatico = (float)Campo(lutador, "movimentoIA") == 0f &&
                !(bool)Campo(lutador, "defesaIA") && !(bool)Campo(lutador, "ataqueIASolicitado");
            // Componentes sem ExecuteAlways não recebem todas as mensagens de
            // ciclo de vida no Edit Mode. Valida o handler; o evento real exige Play Mode.
            if (!eventoAutomatico)
                typeof(AIControllerLuta).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ia, null);
            Exigir((float)Campo(lutador, "movimentoIA") == 0f &&
                   !(bool)Campo(lutador, "defesaIA") &&
                   !(bool)Campo(lutador, "ataqueIASolicitado"),
                "IA-03: desativação deixou comandos ativos");

            resultado = "APROVADO: IA-01 memória round/partida; IA-02 oponente tardio; " +
                "IA-03 handler OnDisable. Evento automático em Edit Mode: " + eventoAutomatico +
                "; evento em Play Mode pendente.";
            Debug.Log("[Teste IA] " + resultado);
        }
        catch (Exception ex)
        {
            resultado = "REPROVADO: " + ex;
            Debug.LogError("[Teste IA] " + resultado);
        }
        finally
        {
            if (objetoIA != null) UnityEngine.Object.DestroyImmediate(objetoIA);
            if (objetoOponente != null) UnityEngine.Object.DestroyImmediate(objetoOponente);
        }

        string caminho = Path.GetFullPath(Path.Combine(Application.dataPath,
            "../_CONTINUIDADE_IA/resultados/testes/unity-editmode-verificacoes.txt"));
        File.WriteAllText(caminho, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz") + Environment.NewLine + resultado);
    }

    private static object Campo(object alvo, string nome)
    {
        FieldInfo campo = alvo.GetType().GetField(nome, BindingFlags.Instance | BindingFlags.NonPublic);
        if (campo == null) throw new Exception("Campo não encontrado: " + nome);
        return campo.GetValue(alvo);
    }

    private static void Exigir(bool condicao, string mensagem)
    {
        if (!condicao) throw new Exception(mensagem);
    }
}
