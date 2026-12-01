/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Core: geração de hash por arquivo (inclui .zip e cache)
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

using System.IO.Compression;

namespace ValidadorRA.Core;

public sealed class HashService
{
    private const long LimiteZip = 512L * 1024 * 1024;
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
        string ext = info.Extension.ToLowerInvariant();

        if (ext == ".7z")
            return Falha("Arquivo .7z não suportado: extraia a ROM ou recompacte em .zip");

        // Arcade e Zeebo usam o .zip inteiro (o hash vem do nome do arquivo).
        if (ext == ".zip" && consoleId != Consoles.Arcade && consoleId != Consoles.Zeebo)
            return GerarDeZip(info, consoleId);

        return NativeHasher.HashArquivo(consoleId, info.FullName);
    }

    private static ResultadoHash GerarDeZip(FileInfo info, int consoleId)
    {
        using var zip = ZipFile.OpenRead(info.FullName);
        var entradas = zip.Entries.Where(e => !string.IsNullOrEmpty(e.Name)).ToList();
        if (entradas.Count == 0)
            return Falha("Arquivo .zip vazio");

        // Prioriza a primeira entrada com extensão de ROM conhecida.
        var entrada = entradas.FirstOrDefault(e => Consoles.Extensoes.Contains(Path.GetExtension(e.Name))
                                                 && !e.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                      ?? entradas[0];

        if (entrada.Length > LimiteZip)
            return Falha("Conteúdo do .zip grande demais (acima de 512 MB): extraia antes");

        var dados = new byte[entrada.Length];
        using (var s = entrada.Open())
        {
            int lido = 0;
            while (lido < dados.Length)
            {
                int n = s.Read(dados, lido, dados.Length - lido);
                if (n <= 0)
                    break;
                lido += n;
            }
            if (lido != dados.Length)
                return Falha("Falha ao ler o conteúdo do .zip");
        }

        var r = NativeHasher.HashMemoria(consoleId, entrada.Name, dados);
        if (!r.Ok && consoleId == Consoles.Automatico)
        {
            // Sem console definido: tenta também o .zip inteiro (caso seja arcade).
            var arcade = NativeHasher.HashArquivo(Consoles.Arcade, info.FullName);
            if (arcade.Ok)
                return arcade;
        }
        return r;
    }

    private static ResultadoHash Falha(string msg) => new(Array.Empty<HashGerado>(), msg);
}
