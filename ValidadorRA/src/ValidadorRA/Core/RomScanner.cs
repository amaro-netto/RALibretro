/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Core: varredura de pastas e seleção dos arquivos de ROM/ISO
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

using System.Text.RegularExpressions;

namespace ValidadorRA.Core;

public static class RomScanner
{
    private static readonly Regex CueFile = new("^\\s*FILE\\s+\"?(?<nome>[^\"]+?)\"?\\s+\\w+\\s*$",
        RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.Compiled);

    /// <summary>
    /// Junta os arquivos das pastas/arquivos informados. Arquivos referenciados por
    /// .cue/.gdi/.ccd/.m3u (trilhas .bin, discos de playlist) não entram duas vezes.
    /// </summary>
    public static List<string> Coletar(IEnumerable<string> entradas, bool incluirSubpastas, CancellationToken ct)
    {
        var arquivos = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var opcao = incluirSubpastas ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

        foreach (var entrada in entradas)
        {
            ct.ThrowIfCancellationRequested();

            if (Directory.Exists(entrada))
            {
                IEnumerable<string> itens;
                try
                {
                    itens = Directory.EnumerateFiles(entrada, "*", new EnumerationOptions
                    {
                        RecurseSubdirectories = incluirSubpastas,
                        IgnoreInaccessible = true,
                        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
                    });
                }
                catch (Exception)
                {
                    continue;
                }

                foreach (var f in itens)
                {
                    ct.ThrowIfCancellationRequested();
                    if (Consoles.Extensoes.Contains(Path.GetExtension(f)))
                        arquivos.Add(Path.GetFullPath(f));
                }
            }
            else if (File.Exists(entrada))
            {
                // Arquivo escolhido explicitamente: entra mesmo com extensão desconhecida.
                arquivos.Add(Path.GetFullPath(entrada));
            }
        }

        var referenciados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in arquivos)
        {
            ct.ThrowIfCancellationRequested();
            foreach (var r in Referencias(f))
                referenciados.Add(r);
        }

        return arquivos.Where(f => !referenciados.Contains(f)).ToList();
    }

    /// <summary>Arquivos citados dentro de uma folha de faixas ou playlist.</summary>
    private static IEnumerable<string> Referencias(string arquivo)
    {
        string ext = Path.GetExtension(arquivo).ToLowerInvariant();
        if (ext is not (".cue" or ".gdi" or ".ccd" or ".m3u"))
            yield break;

        string pasta = Path.GetDirectoryName(arquivo) ?? "";
        string texto;
        try
        {
            var info = new FileInfo(arquivo);
            if (info.Length > 1024 * 1024)
                yield break;
            texto = File.ReadAllText(arquivo);
        }
        catch
        {
            yield break;
        }

        switch (ext)
        {
            case ".cue":
                foreach (Match m in CueFile.Matches(texto))
                    yield return Path.GetFullPath(Path.Combine(pasta, m.Groups["nome"].Value.Trim()));
                break;

            case ".gdi":
                foreach (var linha in texto.Split('\n').Skip(1))
                {
                    var partes = linha.Trim();
                    if (partes.Length == 0)
                        continue;
                    var aspas = Regex.Match(partes, "\"([^\"]+)\"");
                    string? nome = aspas.Success ? aspas.Groups[1].Value
                        : partes.Split(' ', StringSplitOptions.RemoveEmptyEntries).ElementAtOrDefault(4);
                    if (!string.IsNullOrEmpty(nome))
                        yield return Path.GetFullPath(Path.Combine(pasta, nome));
                }
                break;

            case ".ccd":
                string baseNome = Path.Combine(pasta, Path.GetFileNameWithoutExtension(arquivo));
                yield return Path.GetFullPath(baseNome + ".img");
                yield return Path.GetFullPath(baseNome + ".sub");
                break;

            case ".m3u":
                foreach (var linha in texto.Split('\n'))
                {
                    var l = linha.Trim();
                    if (l.Length == 0 || l.StartsWith('#'))
                        continue;
                    string alvo;
                    try { alvo = Path.GetFullPath(Path.Combine(pasta, l)); }
                    catch { continue; }
                    yield return alvo;
                }
                break;
        }
    }
}
