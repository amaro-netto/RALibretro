/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Biblioteca: classificação de cada ROM pelo catálogo local (hash e nome do arquivo)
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

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ValidadorRA.Core.Biblioteca;

/// <summary>
/// Decide a situação de um arquivo usando só o banco local:
/// 1) hash no catálogo → Correto (ou SemConquistas se o jogo ainda não tem conquistas);
/// 2) hash fora do catálogo, mas o nome do arquivo bate com um jogo do console → HashErrado
///    (ou SemConquistas, se esse jogo não tem conquistas);
/// 3) nada encontrado → NaoExiste.
/// </summary>
public sealed class Classificador
{
    private readonly BancoDados _db;
    private readonly Dictionary<int, Dictionary<string, JogoInfo>> _indicePorNome = new();
    private readonly Dictionary<int, bool> _temCatalogo = new();

    public Classificador(BancoDados db) => _db = db;

    /// <summary>Descarta os índices em memória (após atualizar o catálogo).</summary>
    public void Limpar()
    {
        _indicePorNome.Clear();
        _temCatalogo.Clear();
    }

    public void Classificar(ArquivoRegistro a)
    {
        a.GameId = 0;
        a.Titulo = "";
        a.Conquistas = 0;
        a.SugestaoGameId = 0;
        a.SugestaoTitulo = "";

        if (a.ConsoleId <= 0)
        {
            a.Situacao = Situacao.PastaDesconhecida;
            return;
        }
        if (a.Hashes.Count == 0)
        {
            a.Situacao = Situacao.Erro;
            return;
        }
        if (!_temCatalogo.TryGetValue(a.ConsoleId, out bool tem))
            _temCatalogo[a.ConsoleId] = tem = _db.CatalogoBaixadoEm(a.ConsoleId).HasValue;
        if (!tem)
        {
            // sem catálogo não dá para afirmar que o jogo não existe
            a.Situacao = Situacao.Pendente;
            a.Erro = "Catálogo deste console ainda não foi baixado";
            return;
        }
        a.Erro = "";

        // 1) algum dos hashes possíveis está no catálogo?
        JogoInfo? achado = null;
        string hashAchado = "";
        foreach (var h in a.Hashes)
        {
            var jogos = _db.JogosPorHash(h);
            var melhor = jogos.OrderByDescending(j => j.ConsoleId == a.ConsoleId).ThenByDescending(j => j.Conquistas).FirstOrDefault();
            if (melhor != null && (achado == null || melhor.Conquistas > achado.Conquistas))
            {
                achado = melhor;
                hashAchado = h;
            }
        }

        if (achado != null)
        {
            if (hashAchado != a.Hashes[0])
            {
                a.Hashes.Remove(hashAchado);
                a.Hashes.Insert(0, hashAchado);
            }
            a.GameId = achado.GameId;
            a.Titulo = achado.Titulo;
            a.Conquistas = achado.Conquistas;
            a.Situacao = achado.Conquistas > 0 ? Situacao.Correto : Situacao.SemConquistas;
            return;
        }

        // 2) procura o jogo pelo nome do arquivo
        var sugestao = BuscarPorNome(a.ConsoleId, Path.GetFileNameWithoutExtension(a.Caminho));
        if (sugestao != null)
        {
            a.SugestaoGameId = sugestao.GameId;
            a.SugestaoTitulo = sugestao.Titulo;
            a.Conquistas = sugestao.Conquistas;
            a.Situacao = sugestao.Conquistas > 0 ? Situacao.HashErrado : Situacao.SemConquistas;
            return;
        }

        a.Situacao = Situacao.NaoExiste;
    }

    public JogoInfo? BuscarPorNome(int consoleId, string nomeArquivo)
    {
        if (!_indicePorNome.TryGetValue(consoleId, out var indice))
        {
            indice = new Dictionary<string, JogoInfo>();
            // jogos "~Hack~", "~Homebrew~" etc. ficam com prioridade menor
            foreach (var j in _db.JogosDoConsole(consoleId).OrderBy(j => j.Titulo.StartsWith('~')).ThenByDescending(j => j.Conquistas))
            {
                foreach (var chave in Chaves(j.Titulo))
                    indice.TryAdd(chave, j);
            }
            _indicePorNome[consoleId] = indice;
        }

        foreach (var chave in Chaves(nomeArquivo))
            if (indice.TryGetValue(chave, out var j))
                return j;
        return null;
    }

    private static readonly Regex Parenteses = new(@"\([^)]*\)|\[[^\]]*\]|\{[^}]*\}", RegexOptions.Compiled);
    private static readonly Regex PrefixoTil = new(@"^~[^~]*~\s*", RegexOptions.Compiled);
    private static readonly Regex Subtitulo = new(@"\s*:\s*|\s+-\s+|\s*\|\s*", RegexOptions.Compiled);
    private static readonly Regex Numeracao = new(@"^\d{3,5}\s*[-_.]\s*", RegexOptions.Compiled);

    /// <summary>Chaves de comparação: título completo normalizado e título sem subtítulo.</summary>
    public static IEnumerable<string> Chaves(string texto)
    {
        string t = PrefixoTil.Replace(texto, "");
        t = Numeracao.Replace(t, "");               // "0123 - Jogo (USA)" de coleções numeradas
        t = Parenteses.Replace(t, " ");             // (USA), [!], (Disc 1)...
        t = t.Replace('_', ' ');

        string completo = Normalizar(t);
        if (completo.Length > 0)
            yield return completo;

        var separador = Subtitulo.Match(t);
        if (separador.Success && separador.Index > 3)
        {
            string principal = Normalizar(t[..separador.Index]);
            if (principal.Length >= 4 && principal != completo)
                yield return principal;
        }
    }

    public static string Normalizar(string s)
    {
        var d = s.Replace("&", " and ").ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (var ch in d)
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat == UnicodeCategory.NonSpacingMark)
                continue;
            sb.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
        }

        // "Legend of Zelda, The" e "The Legend of Zelda" viram a mesma chave; "&" = "and"
        var palavras = sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => p is not ("the" or "a" or "an"))
            .Select(p => p switch { "and" => "e", "ii" => "2", "iii" => "3", "iv" => "4", _ => p });
        return string.Join("", palavras);
    }
}
