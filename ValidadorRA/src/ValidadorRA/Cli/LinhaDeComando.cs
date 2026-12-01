/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Linha de comando: validação e biblioteca sem abrir a janela (automação)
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

using ValidadorRA.Core;
using ValidadorRA.Core.Biblioteca;

namespace ValidadorRA.Cli;

/// <summary>
/// Códigos de saída: 0 = tudo certo; 1 = terminou, mas há ROMs incompatíveis/erradas ou com erro;
/// 2 = parâmetros inválidos; 3 = falha inesperada; 130 = cancelado (Ctrl+C).
/// </summary>
public static class LinhaDeComando
{
    public const int Ok = 0, ComPendencias = 1, ParametrosInvalidos = 2, Falha = 3, Cancelado = 130;

    public sealed class Opcoes
    {
        public List<string> Entradas { get; } = new();
        public bool Subpastas { get; set; }
        public int ConsoleId { get; set; } = Consoles.Automatico;
        public bool Offline { get; set; }
        public bool SemCache { get; set; }
        public string Csv { get; set; } = "";
        public string Html { get; set; } = "";
        public string Biblioteca { get; set; } = "";
        public string Banco { get; set; } = "";
        public bool AtualizarCatalogo { get; set; }
        public bool Silencioso { get; set; }
        public bool Ajuda { get; set; }
        public bool Versao { get; set; }
    }

    /// <summary>Só entra no modo linha de comando com uma opção explícita; arrastar pastas sobre o .exe continua abrindo a janela.</summary>
    public static bool EhLinhaDeComando(string[] args) =>
        args.Any(a => a.StartsWith("--", StringComparison.Ordinal) || a is "/?" or "-h" or "-?");

    public static async Task<int> ExecutarAsync(string[] args, TextWriter saida, TextWriter log, string versao, CancellationToken ct)
    {
        Opcoes op;
        try
        {
            op = Interpretar(args);
        }
        catch (ArgumentException ex)
        {
            log.WriteLine("Erro: " + ex.Message);
            log.WriteLine("Use --ajuda para ver as opções.");
            return ParametrosInvalidos;
        }

        if (op.Ajuda)
        {
            saida.WriteLine(Ajuda(versao));
            return Ok;
        }
        if (op.Versao)
        {
            saida.WriteLine($"Validador RA {versao} · Amaro Netto · CTRL+3 · GPL-3.0");
            return Ok;
        }

        try
        {
            return string.IsNullOrEmpty(op.Biblioteca)
                ? await ValidarAsync(op, saida, log, versao, ct).ConfigureAwait(false)
                : await BibliotecaAsync(op, saida, log, versao, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            log.WriteLine("Cancelado.");
            return Cancelado;
        }
        catch (Exception ex)
        {
            log.WriteLine("Falha: " + ex.Message);
            return Falha;
        }
    }

    public static Opcoes Interpretar(string[] args)
    {
        var op = new Opcoes();
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            string Valor()
            {
                if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    throw new ArgumentException($"a opção {a} precisa de um valor");
                return args[++i];
            }

            switch (a.ToLowerInvariant())
            {
                case "--ajuda": case "--help": case "-h": case "-?": case "/?": op.Ajuda = true; break;
                case "--versao": case "--version": op.Versao = true; break;
                case "--pasta": case "--arquivo": op.Entradas.Add(Valor()); break;
                case "--subpastas": op.Subpastas = true; break;
                case "--console": op.ConsoleId = ConsoleDe(Valor()); break;
                case "--offline": op.Offline = true; break;
                case "--sem-cache": op.SemCache = true; break;
                case "--csv": op.Csv = Valor(); break;
                case "--html": op.Html = Valor(); break;
                case "--biblioteca": op.Biblioteca = Valor(); break;
                case "--banco": op.Banco = Valor(); break;
                case "--atualizar-catalogo": op.AtualizarCatalogo = true; break;
                case "--silencioso": case "-q": op.Silencioso = true; break;
                default:
                    if (a.StartsWith('-'))
                        throw new ArgumentException($"opção desconhecida: {a}");
                    op.Entradas.Add(a); // caminhos soltos também valem
                    break;
            }
        }

        if (op.Ajuda || op.Versao)
            return op;
        if (string.IsNullOrEmpty(op.Biblioteca) && op.Entradas.Count == 0)
            throw new ArgumentException("informe --pasta, --arquivo ou --biblioteca");
        if (!string.IsNullOrEmpty(op.Biblioteca) && op.Entradas.Count > 0)
            throw new ArgumentException("use --biblioteca sozinho (sem --pasta/--arquivo)");
        if (string.IsNullOrEmpty(op.Biblioteca) && !string.IsNullOrEmpty(op.Html))
            throw new ArgumentException("--html só existe no modo --biblioteca");
        return op;
    }

    private static int ConsoleDe(string v)
    {
        if (v is "?" or "auto")
            return Consoles.Automatico;
        if (int.TryParse(v, out int id) && Consoles.Lista.Any(c => c.Id == id))
            return id;
        var c = Consoles.Lista.FirstOrDefault(x => x.Id > 0 && (x.Sigla.Equals(v, StringComparison.OrdinalIgnoreCase)
                                                               || x.Nome.Equals(v, StringComparison.OrdinalIgnoreCase)));
        if (c == null)
            throw new ArgumentException($"console desconhecido: {v} (use a sigla, ex.: PS2, ou o número do rcheevos)");
        return c.Id;
    }

    // ------------------------------------------------------------------ validação comum

    private static async Task<int> ValidarAsync(Opcoes op, TextWriter saida, TextWriter log, string versao, CancellationToken ct)
    {
        foreach (var e in op.Entradas)
            if (!File.Exists(e) && !Directory.Exists(e))
                throw new ArgumentException($"não encontrado: {e}");

        var cfg = Settings.Carregar();
        cfg.UsarCache = !op.SemCache;
        var cache = CacheStore.Carregar();
        using var ra = NovoCliente(versao);
        var validador = new Validador(new HashService(cache), ra, cache) { CatalogoLocal = CatalogoLocal(op) };

        var arquivos = RomScanner.Coletar(op.Entradas, op.Subpastas, ct);
        if (arquivos.Count == 0)
        {
            log.WriteLine("Nenhuma ROM encontrada.");
            return ComPendencias;
        }
        var itens = arquivos.Select(f => new RomResult { Caminho = f, Arquivo = Path.GetFileName(f) }).ToList();

        int feitos = 0;
        var trava = new object();
        validador.Concluido += r =>
        {
            lock (trava)
            {
                feitos++;
                if (!op.Silencioso)
                    log.WriteLine($"[{feitos}/{itens.Count}] {r.StatusTexto,-20} {r.Arquivo}");
            }
        };

        if (!op.Silencioso)
            log.WriteLine($"Validador RA {versao}: {itens.Count} arquivo(s){(op.Offline ? " (offline)" : "")}");
        await validador.ProcessarArquivosAsync(itens, op.ConsoleId, op.Offline, cfg, ct).ConfigureAwait(false);

        // saída para scripts: uma linha por arquivo, separada por tabulação
        foreach (var r in itens)
            saida.WriteLine(string.Join('\t', r.StatusTexto, r.GameId > 0 ? r.GameId.ToString() : "-",
                r.TemHashValido ? r.Hash : "-", r.Conquistas >= 0 ? r.Conquistas.ToString() : "-", r.Titulo, r.Caminho));

        if (!string.IsNullOrEmpty(op.Csv))
        {
            CsvReport.Exportar(op.Csv, itens);
            log.WriteLine("CSV salvo em: " + Path.GetFullPath(op.Csv));
        }

        int ok = itens.Count(i => i.Status is StatusRom.Compativel or StatusRom.HashOffline);
        log.WriteLine($"Total: {itens.Count} | Compatíveis: {itens.Count(i => i.Status == StatusRom.Compativel)} | " +
                      $"Incompatíveis: {itens.Count(i => i.Status == StatusRom.Incompativel)} | " +
                      $"Erros/sem rede: {itens.Count(i => i.Status is StatusRom.Erro or StatusRom.SemRede)}");
        return ok == itens.Count ? Ok : ComPendencias;
    }

    // ------------------------------------------------------------------ biblioteca

    private static async Task<int> BibliotecaAsync(Opcoes op, TextWriter saida, TextWriter log, string versao, CancellationToken ct)
    {
        if (!Directory.Exists(op.Biblioteca))
            throw new ArgumentException($"pasta não encontrada: {op.Biblioteca}");

        var cfg = Settings.Carregar();
        cfg.UsarCache = !op.SemCache;
        var cache = CacheStore.Carregar();
        using var ra = NovoCliente(versao);
        using var db = string.IsNullOrEmpty(op.Banco) ? BancoDados.AbrirPadrao() : new BancoDados(op.Banco);
        var servico = new BibliotecaService(db, new HashService(cache), ra);

        string ultimaFase = "";
        var progresso = new ProgressoSincrono(p =>
        {
            if (op.Silencioso)
                return;
            if (p.Fase != ultimaFase)
            {
                ultimaFase = p.Fase;
                log.WriteLine(p.Fase + "...");
            }
            else if (p.Total > 0 && (p.Atual == p.Total || p.Atual % 100 == 0))
            {
                log.WriteLine($"  {p.Atual}/{p.Total}");
            }
        });

        var resumo = await servico.VarrerAsync(op.Biblioteca, cfg, op.AtualizarCatalogo, progresso, ct).ConfigureAwait(false);
        cache.Salvar();

        foreach (var aviso in resumo.Avisos)
            log.WriteLine("Aviso: " + aviso);
        foreach (var j in resumo.GanharamConquistas)
            log.WriteLine($"Ganhou conquistas: {j.Titulo} ({Consoles.NomeCurto(j.ConsoleId)}) · {j.Conquistas}");
        foreach (var m in resumo.Mudancas)
            log.WriteLine($"Mudou: {Path.GetFileName(m.Caminho)}  {(m.Antes.HasValue ? BibliotecaService.Rotulo(m.Antes.Value) : "novo")} → " +
                          $"{(m.Depois.HasValue ? BibliotecaService.Rotulo(m.Depois.Value) : "removido")}");

        var itens = db.ArquivosSob(op.Biblioteca).Values.ToList();
        foreach (var a in itens.OrderBy(a => a.Caminho, StringComparer.OrdinalIgnoreCase))
            saida.WriteLine(string.Join('\t', BibliotecaService.Rotulo(a.Situacao), Consoles.NomeCurto(a.ConsoleId),
                a.GameId > 0 ? a.GameId : a.SugestaoGameId, a.Hash, BibliotecaService.TituloDe(a), a.Caminho));

        if (!string.IsNullOrEmpty(op.Csv) || !string.IsNullOrEmpty(op.Html))
        {
            var aceitos = await servico.HashesAceitosDosErradosAsync(itens, cfg.LerChaveApi(), null, ct).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(op.Csv))
            {
                RelatorioBiblioteca.ExportarCsv(op.Csv, itens, aceitos);
                log.WriteLine("CSV salvo em: " + Path.GetFullPath(op.Csv));
            }
            if (!string.IsNullOrEmpty(op.Html))
            {
                RelatorioBiblioteca.ExportarHtml(op.Html, Path.GetFullPath(op.Biblioteca), itens, aceitos, db.MudancasRecentes(200), versao);
                log.WriteLine("Relatório salvo em: " + Path.GetFullPath(op.Html));
            }
        }

        string Conta(Situacao s) => resumo.Contagem.TryGetValue(s, out var n) ? n.ToString() : "0";
        log.WriteLine($"Total: {resumo.Total} | Corretos: {Conta(Situacao.Correto)} | Hash errado: {Conta(Situacao.HashErrado)} | " +
                      $"Sem conquistas: {Conta(Situacao.SemConquistas)} | Não existem: {Conta(Situacao.NaoExiste)} | " +
                      $"Hash reaproveitado: {resumo.Reaproveitados} | Calculado: {resumo.Calculados}");

        bool pendencias = itens.Any(a => a.Situacao is Situacao.HashErrado or Situacao.Erro or Situacao.Pendente);
        return pendencias ? ComPendencias : Ok;
    }

    private static RetroAchievementsClient NovoCliente(string versao)
    {
        string? apiBase = Environment.GetEnvironmentVariable("VALIDADORRA_API_BASE");
        return string.IsNullOrWhiteSpace(apiBase) ? new RetroAchievementsClient(versao) : new RetroAchievementsClient(versao, apiBase);
    }

    private static Func<int, InfoJogoRa?>? CatalogoLocal(Opcoes op)
    {
        string arquivo = string.IsNullOrEmpty(op.Banco) ? AppPaths.Arquivo("biblioteca.db") : op.Banco;
        if (!File.Exists(arquivo))
            return null;
        BancoDados? db = null;
        var trava = new object();
        return id =>
        {
            lock (trava)
                db ??= new BancoDados(arquivo);
            var j = db.Jogo(id);
            return j == null ? null : new InfoJogoRa(j.Titulo, j.Conquistas, j.Icone);
        };
    }

    /// <summary>IProgress que escreve na hora (Progress&lt;T&gt; usa o pool e embaralharia a ordem no console).</summary>
    private sealed class ProgressoSincrono : IProgress<ProgressoBiblioteca>
    {
        private readonly Action<ProgressoBiblioteca> _acao;
        private readonly object _trava = new();
        public ProgressoSincrono(Action<ProgressoBiblioteca> acao) => _acao = acao;
        public void Report(ProgressoBiblioteca value) { lock (_trava) _acao(value); }
    }

    public static string Ajuda(string versao) => $@"Validador RA {versao} · validador de ROMs para RetroAchievements
Desenvolvido por Amaro Netto · CTRL+3 (ctrl3.com.br) · GPL-3.0

USO
  ValidadorRA.exe --pasta <pasta> [--subpastas] [--console <sigla>] [--offline] [--csv <saida.csv>]
  ValidadorRA.exe --arquivo <rom> [--arquivo <rom2> ...] [--csv <saida.csv>]
  ValidadorRA.exe --biblioteca <raiz> [--html <relatorio.html>] [--csv <relatorio.csv>] [--atualizar-catalogo]

OPÇÕES
  --pasta <p>             Pasta de ROMs (pode repetir)
  --arquivo <p>           Arquivo de ROM (pode repetir)
  --subpastas             Inclui as subpastas
  --console <c>           Sigla (PS2, PS1, GC, SNES, NES...) ou número do rcheevos. Padrão: automático
  --offline               Só gera os hashes, sem consultar o RetroAchievements
  --sem-cache             Recalcula tudo, ignorando o cache
  --csv <arquivo>         Salva o relatório em CSV
  --biblioteca <raiz>     Varre uma biblioteca no padrão Batocera (ex.: \\BATOCERA\share\roms)
  --html <arquivo>        Relatório HTML da biblioteca
  --atualizar-catalogo    Baixa o catálogo do RetroAchievements agora (ignora os 7 dias)
  --banco <arquivo>       Banco da biblioteca alternativo (padrão: biblioteca.db na pasta de dados)
  --silencioso            Não mostra o progresso
  --versao, --ajuda

CHAVE DA WEB API
  Usa a chave salva em Configurações. Para agendamentos, defina a variável {Settings.VariavelChaveApi}.

SAÍDA
  Uma linha por arquivo, separada por tabulação. Progresso e resumo vão para a saída de erro.
  Código de saída: 0 tudo certo · 1 há ROMs incompatíveis/erradas · 2 parâmetros inválidos · 3 falha · 130 cancelado

DICA (o .exe é um programa de janela)
  Prompt de Comando / .bat:  start """" /b /wait ValidadorRA.exe --pasta D:\ROMs --csv relatorio.csv
  PowerShell:                .\ValidadorRA.exe --pasta D:\ROMs --csv relatorio.csv | Out-Host";
}
