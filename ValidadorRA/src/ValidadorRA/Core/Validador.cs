/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Core: orquestração (fila de hash + consultas paralelas ao RetroAchievements)
 * @author amaro-netto / Amaro Amarante da Silva Netto
 * @company CTRL+3 · ctrl3.com.br (desenvolvedor da empresa)
 * @contact contato@amaronetto.com.br
 * @date 01/12/2026
 * * SOBRE OS DIREITOS AUTORAIS:
 * A arquitetura, design estrutural e desenvolvimento deste software foram
 * realizados pelo autor supracitado. Distribuído sob a GNU GPL v3.
 * * Ficam resguardados os direitos morais do autor original, sendo vedada a
 * remoção deste aviso de autoria do código-fonte (Lei 9.609/1998).
 */

namespace ValidadorRA.Core;

public sealed class Validador
{
    private readonly HashService _hasher;
    private readonly RetroAchievementsClient _ra;
    private readonly CacheStore _cache;

    /// <summary>Disparado (em thread de trabalho) sempre que um item muda de estado.</summary>
    public event Action<RomResult>? Atualizado;

    /// <summary>Disparado (em thread de trabalho) quando um item termina.</summary>
    public event Action<RomResult>? Concluido;

    /// <summary>
    /// Consulta opcional ao catálogo local da Biblioteca (título, conquistas e ícone sem ir à internet).
    /// </summary>
    public Func<int, InfoJogoRa?>? CatalogoLocal { get; set; }

    public Validador(HashService hasher, RetroAchievementsClient ra, CacheStore cache)
    {
        _hasher = hasher;
        _ra = ra;
        _cache = cache;
    }

    /// <summary>Gera os hashes (um arquivo por vez, o disco é o gargalo) e consulta o RA em paralelo.</summary>
    public async Task ProcessarArquivosAsync(IReadOnlyList<RomResult> itens, int consoleId, bool offline,
        Settings cfg, CancellationToken ct)
    {
        using var limite = new SemaphoreSlim(Math.Clamp(cfg.ConsultasSimultaneas, 1, 6));
        var consultas = new List<Task>();
        string chaveApi = offline ? "" : cfg.LerChaveApi();

        try
        {
            await Task.Run(() =>
            {
                foreach (var r in itens)
                {
                    ct.ThrowIfCancellationRequested();

                    r.Status = StatusRom.Processando;
                    Atualizado?.Invoke(r);

                    var resultado = _hasher.Gerar(r.Caminho, consoleId, cfg.UsarCache);
                    r.Hashes.Clear();
                    r.Hashes.AddRange(resultado.Hashes.Select(h => h.Hash));

                    if (!resultado.Ok)
                    {
                        r.Status = StatusRom.Erro;
                        r.Detalhe = string.IsNullOrWhiteSpace(resultado.Erro) ? "Formato não reconhecido" : resultado.Erro;
                        Finalizar(r);
                        continue;
                    }

                    r.Hash = resultado.Hashes[0].Hash;
                    r.ConsoleId = resultado.Hashes[0].ConsoleId;
                    r.Detalhe = resultado.Hashes.Count > 1
                        ? "Hashes possíveis: " + string.Join(", ", resultado.Hashes.Select(h => $"{Consoles.NomeCurto(h.ConsoleId)} {h.Hash}"))
                        : "";

                    if (offline)
                    {
                        r.Status = StatusRom.HashOffline;
                        Finalizar(r);
                        continue;
                    }

                    var consoles = resultado.Hashes.ToList();
                    consultas.Add(ConsultarComLimiteAsync(r, consoles, chaveApi, limite, ct));
                }
            }, ct).ConfigureAwait(false);
        }
        finally
        {
            try { await Task.WhenAll(consultas).ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            _cache.Salvar();
        }
        ct.ThrowIfCancellationRequested();
    }

    /// <summary>Consulta online hashes já conhecidos (ex.: CSV gerado em máquina sem rede).</summary>
    public async Task RevalidarAsync(IReadOnlyList<RomResult> itens, Settings cfg, CancellationToken ct)
    {
        using var limite = new SemaphoreSlim(Math.Clamp(cfg.ConsultasSimultaneas, 1, 6));
        string chaveApi = cfg.LerChaveApi();
        var tarefas = new List<Task>();

        try
        {
            foreach (var r in itens)
            {
                ct.ThrowIfCancellationRequested();
                if (!r.TemHashValido)
                {
                    r.Status = StatusRom.Erro;
                    if (string.IsNullOrEmpty(r.StatusOriginal))
                        r.StatusOriginal = "SEM HASH VÁLIDO";
                    Finalizar(r);
                    continue;
                }

                var hashes = r.Hashes.Count > 0 ? r.Hashes.ToList() : new List<string> { r.Hash };
                tarefas.Add(ConsultarComLimiteAsync(r, hashes.Select(h => new HashGerado(h, r.ConsoleId)).ToList(), chaveApi, limite, ct));
            }
        }
        finally
        {
            try { await Task.WhenAll(tarefas).ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            _cache.Salvar();
        }
        ct.ThrowIfCancellationRequested();
    }

    private async Task ConsultarComLimiteAsync(RomResult r, List<HashGerado> hashes, string chaveApi,
        SemaphoreSlim limite, CancellationToken ct)
    {
        await limite.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await ConsultarAsync(r, hashes, chaveApi, ct).ConfigureAwait(false);
        }
        finally
        {
            limite.Release();
        }
    }

    private async Task ConsultarAsync(RomResult r, List<HashGerado> hashes, string chaveApi, CancellationToken ct)
    {
        r.Status = StatusRom.Processando;
        r.StatusOriginal = "";
        Atualizado?.Invoke(r);

        string erroRede = "";
        bool algumaResposta = false;

        foreach (var h in hashes)
        {
            int gameId;
            InfoJogoRa? info;

            if (_cache.TentarConsulta(h.Hash, out var emCache))
            {
                gameId = emCache.GameId;
                info = new InfoJogoRa(emCache.Titulo, emCache.Conquistas, emCache.Icone);
                // cache de versões antigas não tinha conquistas/ícone: completa uma vez
                if (gameId > 0 && emCache.Conquistas < 0)
                {
                    var novo = await ObterInfoAsync(gameId, chaveApi, ct).ConfigureAwait(false);
                    if (novo != null)
                    {
                        info = novo;
                        _cache.GuardarConsulta(h.Hash, gameId, novo);
                    }
                }
            }
            else
            {
                var c = await _ra.ConsultarHashAsync(h.Hash, ct).ConfigureAwait(false);
                if (!c.Ok)
                {
                    erroRede = c.Erro;
                    continue;
                }
                gameId = c.GameId;
                info = gameId > 0 ? await ObterInfoAsync(gameId, chaveApi, ct).ConfigureAwait(false) : null;
                _cache.GuardarConsulta(h.Hash, gameId, info);
            }

            algumaResposta = true;
            if (gameId > 0)
            {
                r.Status = StatusRom.Compativel;
                r.GameId = gameId;
                r.Titulo = info?.Titulo ?? "";
                r.Conquistas = info?.Conquistas ?? -1;
                r.Icone = info?.Icone ?? "";
                r.Hash = h.Hash;
                if (h.ConsoleId > 0)
                    r.ConsoleId = h.ConsoleId;
                Finalizar(r);
                return;
            }
        }

        r.GameId = 0;
        if (algumaResposta)
        {
            r.Status = StatusRom.Incompativel;
        }
        else
        {
            r.Status = StatusRom.SemRede;
            r.Detalhe = erroRede;
        }
        Finalizar(r);
    }

    /// <summary>Catálogo local primeiro; sem ele, a Web API (se houver chave).</summary>
    private async Task<InfoJogoRa?> ObterInfoAsync(int gameId, string chaveApi, CancellationToken ct)
    {
        try
        {
            var local = CatalogoLocal?.Invoke(gameId);
            if (local != null)
                return local;
        }
        catch
        {
            // catálogo é opcional
        }
        return await _ra.ConsultarJogoAsync(gameId, chaveApi, ct).ConfigureAwait(false);
    }

    private void Finalizar(RomResult r)
    {
        Atualizado?.Invoke(r);
        Concluido?.Invoke(r);
    }
}
