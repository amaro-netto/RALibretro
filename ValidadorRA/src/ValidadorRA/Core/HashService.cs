/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Core: geração de hash por arquivo (inclui .zip, .7z e cache)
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

using SharpCompress.Archives;
using SharpCompress.Common;

namespace ValidadorRA.Core;

public sealed class HashService
{
    /// <summary>Até este tamanho o conteúdo do .zip/.7z é lido na memória; acima, vai para uma pasta temporária.</summary>
    private const long LimiteMemoria = 512L * 1024 * 1024;

    private static readonly HashSet<string> Listas = new(StringComparer.OrdinalIgnoreCase) { ".m3u", ".cue", ".gdi", ".ccd" };
    private static readonly HashSet<string> Compactados = new(StringComparer.OrdinalIgnoreCase) { ".zip", ".7z" };

    private readonly CacheStore _cache;

    public HashService(CacheStore cache) => _cache = cache;

    public ResultadoHash Gerar(string caminho, int consoleId, bool usarCache)
    {
        FileInfo info;
        try
        {
            info = new FileInfo(caminho);
            if (!info.Exists)
                return Falha("Arquivo não encontrado");
        }
        catch (Exception ex)
        {
            return Falha(ex.Message);
        }

        string chave = $"{info.FullName}|{info.Length}|{info.LastWriteTimeUtc.Ticks}|{consoleId}";
        if (usarCache && _cache.TentarHash(chave, out var emCache))
            return emCache;

        ResultadoHash r;
        try
        {
            r = GerarSemCache(info, consoleId);
        }
        catch (Exception ex)
        {
            r = Falha(ex.Message);
        }

        if (r.Ok)
            _cache.GuardarHash(chave, r);
        return r;
    }

    private static ResultadoHash GerarSemCache(FileInfo info, int consoleId)
    {
        // Arcade e Zeebo usam o arquivo compactado inteiro (o hash vem do nome do arquivo).
        if (Compactados.Contains(info.Extension) && consoleId != Consoles.Arcade && consoleId != Consoles.Zeebo)
            return GerarDeCompactado(info, consoleId);

        return NativeHasher.HashArquivo(consoleId, info.FullName);
    }

    /// <summary>.zip e .7z: escolhe a ROM de dentro e gera o hash dela.</summary>
    private static ResultadoHash GerarDeCompactado(FileInfo info, int consoleId)
    {
        ResultadoHash r;
        IArchive pacote;
        try
        {
            pacote = ArchiveFactory.Open(info.FullName);
        }
        catch (Exception ex)
        {
            return Falha($"Arquivo {info.Extension} corrompido ou num formato não suportado ({ex.Message})");
        }

        using (pacote)
        {
            var entradas = pacote.Entries.Where(e => !e.IsDirectory && !string.IsNullOrEmpty(e.Key)).ToList();
            if (entradas.Count == 0)
                return Falha($"Arquivo {info.Extension} vazio");

            var principal = EscolherEntrada(entradas);
            string nome = Path.GetFileName(principal.Key!.Replace('\\', '/'));

            // .cue/.gdi/.m3u apontam para outros arquivos; discos grandes não cabem na memória
            bool extrair = Listas.Contains(Path.GetExtension(nome)) || principal.Size > LimiteMemoria;
            try
            {
                r = extrair ? GerarExtraindo(pacote, principal, consoleId) : GerarNaMemoria(principal, nome, consoleId);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                return Falha($"Não foi possível ler o {info.Extension} (corrompido ou protegido por senha): {ex.Message}");
            }
        }

        if (!r.Ok && consoleId == Consoles.Automatico)
        {
            // Sem console definido: tenta também o arquivo inteiro (caso seja arcade).
            var arcade = NativeHasher.HashArquivo(Consoles.Arcade, info.FullName);
            if (arcade.Ok)
                return arcade;
        }
        return r;
    }

    private static IArchiveEntry EscolherEntrada(List<IArchiveEntry> entradas)
    {
        string Ext(IArchiveEntry e) => Path.GetExtension(e.Key ?? "");
        return entradas.FirstOrDefault(e => Ext(e).Equals(".m3u", StringComparison.OrdinalIgnoreCase))
               ?? entradas.FirstOrDefault(e => Listas.Contains(Ext(e)))
               ?? entradas.FirstOrDefault(e => Consoles.Extensoes.Contains(Ext(e)) && !Compactados.Contains(Ext(e)))
               ?? entradas[0];
    }

    private static ResultadoHash GerarNaMemoria(IArchiveEntry entrada, string nome, int consoleId)
    {
        using var origem = entrada.OpenEntryStream();
        using var ms = new MemoryStream(entrada.Size > 0 ? (int)entrada.Size : 0);
        origem.CopyTo(ms);
        return NativeHasher.HashMemoria(consoleId, nome, ms.ToArray());
    }

    /// <summary>Extrai tudo numa pasta temporária (necessário para .cue + .bin) e apaga no final.</summary>
    private static ResultadoHash GerarExtraindo(IArchive pacote, IArchiveEntry principal, int consoleId)
    {
        string pasta = Path.Combine(Path.GetTempPath(), "ValidadorRA", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        try
        {
            // a biblioteca recusa entradas que tentem sair da pasta de destino
            pacote.WriteToDirectory(pasta, new ExtractionOptions { ExtractFullPath = true, Overwrite = true });
            string alvo = Path.GetFullPath(Path.Combine(pasta, principal.Key!.Replace('\\', '/')));
            if (!alvo.StartsWith(Path.GetFullPath(pasta), StringComparison.OrdinalIgnoreCase) || !File.Exists(alvo))
                return Falha("Não foi possível extrair o conteúdo do arquivo compactado");
            return NativeHasher.HashArquivo(consoleId, alvo);
        }
        finally
        {
            try { Directory.Delete(pasta, true); }
            catch { /* o Windows limpa a pasta temporária depois */ }
        }
    }

    private static ResultadoHash Falha(string msg) => new(Array.Empty<HashGerado>(), msg);
}
