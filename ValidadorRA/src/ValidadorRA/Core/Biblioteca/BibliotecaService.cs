/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Biblioteca: varredura incremental, atualização do catálogo e histórico de mudanças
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

namespace ValidadorRA.Core.Biblioteca;

public sealed record ProgressoBiblioteca(string Fase, int Atual, int Total, string Item);

public sealed class ResumoVarredura
{
    public Dictionary<Situacao, int> Contagem { get; } = new();
    public int Total { get; set; }
    public int Reaproveitados { get; set; }
    public int Calculados { get; set; }
    public int Novos { get; set; }
    public int Removidos { get; set; }
    public List<Mudanca> Mudancas { get; } = new();
    public List<string> ConsolesAtualizados { get; } = new();
    public List<JogoInfo> GanharamConquistas { get; } = new();
    public List<string> Avisos { get; } = new();
}

public sealed class BibliotecaService
{
    public static readonly TimeSpan ValidadeHashesInfo = TimeSpan.FromDays(30);

    private readonly BancoDados _db;
    private readonly HashService _hasher;
    private readonly RetroAchievementsClient _ra;
    private readonly Classificador _classificador;

    public BibliotecaService(BancoDados db, HashService hasher, RetroAchievementsClient ra)
    {
        _db = db;
        _hasher = hasher;
        _ra = ra;
        _classificador = new Classificador(db);
    }

    public BancoDados Banco => _db;

    /// <summary>Baixa o catálogo dos consoles informados quando ele não existe ou passou da validade.</summary>
    public async Task AtualizarCatalogosAsync(IEnumerable<int> consoles, int diasValidade, bool forcar, string chaveApi,
        ResumoVarredura resumo, IProgress<ProgressoBiblioteca>? progresso, CancellationToken ct)
    {
        var existentes = _db.Catalogos();
        var precisam = consoles.Distinct().Where(c => c > 0)
            .Where(c => forcar || !existentes.TryGetValue(c, out var info) || DateTime.UtcNow - info.BaixadoEm > TimeSpan.FromDays(diasValidade))
            .ToList();
        if (precisam.Count == 0)
            return;

        if (string.IsNullOrWhiteSpace(chaveApi))
        {
            resumo.Avisos.Add("Sem a chave da Web API o catálogo não pode ser baixado. Configure a chave em Configurações.");
            return;
        }

        for (int i = 0; i < precisam.Count; i++)
        {
            int c = precisam[i];
            progresso?.Report(new ProgressoBiblioteca("Baixando catálogo do RetroAchievements", i + 1, precisam.Count, Consoles.NomeCompleto(c)));
            try
            {
                var jogos = await _ra.BaixarListaDeJogosAsync(c, chaveApi, ct).ConfigureAwait(false);
                var novos = _db.SalvarCatalogo(c, jogos);
                resumo.ConsolesAtualizados.Add(Consoles.NomeCompleto(c));
                resumo.GanharamConquistas.AddRange(novos.Select(_db.Jogo).OfType<JogoInfo>());
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                resumo.Avisos.Add($"{Consoles.NomeCompleto(c)}: {ex.Message}");
                if (ex is RaApiException && ex.Message.Contains("Chave", StringComparison.Ordinal))
                    break;
            }
        }
        _classificador.Limpar();
    }

    /// <summary>
    /// Varre a pasta (com subpastas), recalcula o hash só de arquivos novos ou alterados,
    /// classifica tudo pelo catálogo e registra o que mudou desde a última varredura.
    /// </summary>
    public async Task<ResumoVarredura> VarrerAsync(string raiz, Settings cfg, bool forcarCatalogo,
        IProgress<ProgressoBiblioteca>? progresso, CancellationToken ct)
    {
        var resumo = new ResumoVarredura();
        raiz = Path.GetFullPath(raiz);

        progresso?.Report(new ProgressoBiblioteca("Procurando ROMs", 0, 0, raiz));
        var arquivos = await Task.Run(() => RomScanner.Coletar(new[] { raiz }, true, ct), ct).ConfigureAwait(false);
        var anteriores = _db.ArquivosSob(raiz);

        var consolesPorArquivo = new Dictionary<string, (int Console, string Pasta)>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in arquivos)
        {
            int c = PastasBatocera.ConsoleDoArquivo(f, raiz, out var pasta);
            consolesPorArquivo[f] = (c, pasta);
        }

        await AtualizarCatalogosAsync(consolesPorArquivo.Values.Select(v => v.Console), cfg.CatalogoDias, forcarCatalogo,
            cfg.LerChaveApi(), resumo, progresso, ct).ConfigureAwait(false);

        var atualizados = new List<ArquivoRegistro>(arquivos.Count);
        var agora = DateTime.UtcNow;

        await Task.Run(() =>
        {
            for (int i = 0; i < arquivos.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                string f = arquivos[i];
                progresso?.Report(new ProgressoBiblioteca("Verificando ROMs", i + 1, arquivos.Count, Path.GetFileName(f)));

                FileInfo fi;
                try { fi = new FileInfo(f); }
                catch { continue; }

                var (consolePasta, pasta) = consolesPorArquivo[f];
                anteriores.TryGetValue(f, out var antes);
                var reg = new ArquivoRegistro
                {
                    Caminho = f,
                    Tamanho = fi.Length,
                    Modificado = fi.LastWriteTimeUtc.Ticks,
                    ConsoleId = consolePasta,
                    PastaSistema = pasta,
                    VerificadoEm = agora,
                };

                bool mesmoArquivo = antes != null && antes.Tamanho == reg.Tamanho && antes.Modificado == reg.Modificado
                                    && antes.Hashes.Count > 0 && (consolePasta == 0 || antes.ConsoleId == consolePasta);
                if (mesmoArquivo)
                {
                    reg.Hashes = antes!.Hashes.ToList();
                    reg.ConsoleId = antes.ConsoleId;
                    resumo.Reaproveitados++;
                }
                else
                {
                    // pasta desconhecida: deixa o rcheevos detectar o console pela extensão/conteúdo
                    var r = _hasher.Gerar(f, consolePasta, cfg.UsarCache);
                    reg.Hashes = r.Hashes.Select(h => h.Hash).Distinct().ToList();
                    if (consolePasta == 0 && r.Ok)
                        reg.ConsoleId = r.Hashes[0].ConsoleId;
                    reg.Erro = r.Ok ? "" : r.Erro;
                    resumo.Calculados++;
                }

                _classificador.Classificar(reg);
                atualizados.Add(reg);

                if (antes == null)
                {
                    resumo.Novos++;
                    if (anteriores.Count > 0)
                        resumo.Mudancas.Add(new Mudanca { Caminho = f, Antes = null, Depois = reg.Situacao, Titulo = TituloDe(reg), Quando = agora });
                }
                else if (antes.Situacao != reg.Situacao || antes.GameId != reg.GameId)
                {
                    resumo.Mudancas.Add(new Mudanca { Caminho = f, Antes = antes.Situacao, Depois = reg.Situacao, Titulo = TituloDe(reg), Quando = agora });
                }

                // grava em lotes para não perder o progresso de bibliotecas grandes
                if (atualizados.Count % 200 == 0)
                    _db.SalvarArquivos(atualizados.Skip(atualizados.Count - 200));
            }
        }, ct).ConfigureAwait(false);

        int resto = atualizados.Count % 200;
        _db.SalvarArquivos(atualizados.Skip(atualizados.Count - resto));

        var atuais = new HashSet<string>(arquivos, StringComparer.OrdinalIgnoreCase);
        var removidos = anteriores.Values.Where(a => !atuais.Contains(a.Caminho)).ToList();
        foreach (var r in removidos)
            resumo.Mudancas.Add(new Mudanca { Caminho = r.Caminho, Antes = r.Situacao, Depois = null, Titulo = TituloDe(r), Quando = agora });
        _db.RemoverArquivos(removidos.Select(r => r.Caminho));
        resumo.Removidos = removidos.Count;

        _db.RegistrarMudancas(resumo.Mudancas);

        resumo.Total = atualizados.Count;
        foreach (var g in atualizados.GroupBy(a => a.Situacao))
            resumo.Contagem[g.Key] = g.Count();
        return resumo;
    }

    /// <summary>Reclassifica o que já está no banco (ex.: depois de atualizar o catálogo), sem ler as ROMs de novo.</summary>
    public List<ArquivoRegistro> Reclassificar(string raiz)
    {
        _classificador.Limpar();
        var todos = _db.ArquivosSob(raiz).Values.ToList();
        var agora = DateTime.UtcNow;
        var mudancas = new List<Mudanca>();
        foreach (var a in todos)
        {
            var antes = a.Situacao;
            int jogoAntes = a.GameId;
            _classificador.Classificar(a);
            if (antes != a.Situacao || jogoAntes != a.GameId)
                mudancas.Add(new Mudanca { Caminho = a.Caminho, Antes = antes, Depois = a.Situacao, Titulo = TituloDe(a), Quando = agora });
        }
        _db.SalvarArquivos(todos);
        _db.RegistrarMudancas(mudancas);
        return todos;
    }

    /// <summary>Arquivos aceitos pelo RA para o jogo sugerido (nomes No-Intro/Redump + MD5).</summary>
    public async Task<List<HashRa>> HashesAceitosAsync(int gameId, string chaveApi, CancellationToken ct)
    {
        var emCache = _db.HashesInfo(gameId, ValidadeHashesInfo);
        if (emCache != null)
            return emCache;
        if (string.IsNullOrWhiteSpace(chaveApi))
            return new List<HashRa>();

        var lista = await _ra.BaixarHashesDoJogoAsync(gameId, chaveApi, ct).ConfigureAwait(false);
        _db.SalvarHashesInfo(gameId, lista);
        return lista;
    }

    /// <summary>Arquivos aceitos de cada jogo com hash errado (para os relatórios). Jogos sem resposta ficam de fora.</summary>
    public async Task<Dictionary<int, List<HashRa>>> HashesAceitosDosErradosAsync(IEnumerable<ArquivoRegistro> itens, string chaveApi,
        IProgress<ProgressoBiblioteca>? progresso, CancellationToken ct)
    {
        var jogos = itens.Where(i => i.Situacao == Situacao.HashErrado && i.SugestaoGameId > 0).Select(i => i.SugestaoGameId).Distinct().ToList();
        var aceitos = new Dictionary<int, List<HashRa>>();
        for (int i = 0; i < jogos.Count; i++)
        {
            progresso?.Report(new ProgressoBiblioteca("Buscando os arquivos aceitos", i + 1, jogos.Count, ""));
            try { aceitos[jogos[i]] = await HashesAceitosAsync(jogos[i], chaveApi, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch { /* segue sem a lista deste jogo */ }
        }
        return aceitos;
    }

    public static string TituloDe(ArquivoRegistro a) =>
        !string.IsNullOrEmpty(a.Titulo) ? a.Titulo : !string.IsNullOrEmpty(a.SugestaoTitulo) ? a.SugestaoTitulo : a.Arquivo;

    public static string Rotulo(Situacao s) => s switch
    {
        Situacao.Correto => "CORRETO",
        Situacao.HashErrado => "HASH ERRADO",
        Situacao.SemConquistas => "SEM CONQUISTAS",
        Situacao.NaoExiste => "NÃO EXISTE NO RA",
        Situacao.Erro => "ERRO",
        Situacao.PastaDesconhecida => "CONSOLE DESCONHECIDO",
        _ => "SEM CATÁLOGO",
    };
}
