/// <summary>
/// Observações limitadas ao adversário da partida atual. O histórico sobrevive à
/// troca de round, mas é descartado quando uma nova partida começa.
/// Não guarda referências a GameObjects nem grava dados em disco.
/// </summary>
public sealed class MemoriaCombateIA
{
    private struct Observacao
    {
        public int tipo;
        public float distancia;
    }

    private const int Capacidade = 6;
    private readonly Observacao[] observacoes = new Observacao[Capacidade];
    private int primeira;
    private int quantidade;

    public int Quantidade => quantidade;

    public void LimparParaNovaPartida()
    {
        primeira = 0;
        quantidade = 0;
    }

    public void Registrar(int tipo, float distancia)
    {
        if (float.IsNaN(distancia) || float.IsInfinity(distancia) || distancia < 0f)
            return;

        int indice = (primeira + quantidade) % Capacidade;
        if (quantidade == Capacidade)
        {
            indice = primeira;
            primeira = (primeira + 1) % Capacidade;
        }
        else
        {
            quantidade++;
        }

        observacoes[indice].tipo = tipo;
        observacoes[indice].distancia = distancia;
    }

    public float EstimarChanceRepeticao()
    {
        if (quantidade < 3) return 0f;

        int repeticoes = 0;
        for (int i = 1; i < quantidade; i++)
        {
            if (observacoes[(primeira + i) % Capacidade].tipo ==
                observacoes[(primeira + i - 1) % Capacidade].tipo)
                repeticoes++;
        }
        return (float)repeticoes / (quantidade - 1);
    }

    public float DistanciaTipicaDeAtaque(int tipoAtaque, int tipoEspecial)
    {
        float soma = 0f;
        int total = 0;
        for (int i = 0; i < quantidade; i++)
        {
            Observacao observacao = observacoes[(primeira + i) % Capacidade];
            if (observacao.tipo != tipoAtaque && observacao.tipo != tipoEspecial)
                continue;

            soma += observacao.distancia;
            total++;
        }
        return total > 0 ? soma / total : -1f;
    }
}
