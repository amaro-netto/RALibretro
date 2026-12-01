/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Core: relatório CSV (exportação e importação, compatível com o script antigo)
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

namespace ValidadorRA.Core;

public static class CsvReport
{
    // As 4 primeiras colunas seguem o formato do ValidadorRA.ps1, então os CSVs antigos continuam válidos.
    private static readonly string[] Cabecalho = { "Status", "Arquivo", "GameID", "Hash", "Console", "Titulo", "Caminho", "Conquistas" };

    public static void Exportar(string destino, IEnumerable<RomResult> itens)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(';', Cabecalho));
        foreach (var r in itens)
        {
            var campos = new[]
            {
                r.StatusTexto,
                r.Arquivo,
                r.GameId > 0 ? r.GameId.ToString(CultureInfo.InvariantCulture) : "-",
                r.TemHashValido ? r.Hash : "-",
                Consoles.NomeCurto(r.ConsoleId),
                r.Titulo,
                r.Caminho,
                r.Conquistas >= 0 ? r.Conquistas.ToString(CultureInfo.InvariantCulture) : "",
            };
            sb.AppendLine(string.Join(';', campos.Select(Escapar)));
        }
        File.WriteAllText(destino, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    public static List<RomResult> Importar(string origem)
    {
        var linhas = File.ReadAllLines(origem, Encoding.UTF8).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        var lista = new List<RomResult>();
        if (linhas.Count == 0)
            return lista;

        char delim = linhas[0].Count(c => c == ';') >= linhas[0].Count(c => c == ',') ? ';' : ',';
        var primeira = Separar(linhas[0], delim);

        int iStatus = 0, iArquivo = 1, iGameId = 2, iHash = 3, iConsole = -1, iTitulo = -1, iCaminho = -1, iConquistas = -1;
        int inicio = 0;
        var normalizados = primeira.Select(Normalizar).ToList();
        if (normalizados.Contains("hash") || normalizados.Contains("arquivo"))
        {
            inicio = 1;
            iStatus = normalizados.IndexOf("status");
            iArquivo = normalizados.IndexOf("arquivo");
            iGameId = normalizados.IndexOf("gameid");
            iHash = normalizados.IndexOf("hash");
            iConsole = normalizados.IndexOf("console");
            iTitulo = normalizados.IndexOf("titulo");
            iCaminho = normalizados.IndexOf("caminho");
            iConquistas = normalizados.IndexOf("conquistas");
        }
        if (iHash < 0)
            return lista;

        for (int l = inicio; l < linhas.Count; l++)
        {
            var c = Separar(linhas[l], delim);
            string Campo(int i) => i >= 0 && i < c.Count ? c[i] : "";

            string hash = Campo(iHash).Trim().ToUpperInvariant();
            var r = new RomResult
            {
                Arquivo = Campo(iArquivo) is { Length: > 0 } a ? a : $"Linha {l + 1}",
                Hash = hash.Length == 32 && hash.All(Uri.IsHexDigit) ? hash : "",
                StatusOriginal = Campo(iStatus),
                Titulo = Campo(iTitulo),
                Caminho = Campo(iCaminho),
                ConsoleId = Consoles.Lista.FirstOrDefault(x => x.Id > 0 && x.Sigla.Equals(Campo(iConsole), StringComparison.OrdinalIgnoreCase))?.Id ?? 0,
            };
            if (int.TryParse(Campo(iConquistas), out var conq))
                r.Conquistas = conq;
            if (int.TryParse(Campo(iGameId), out var id))
                r.GameId = id;
            if (r.TemHashValido)
                r.Hashes.Add(r.Hash);
            lista.Add(r);
        }
        return lista;
    }

    private static string Escapar(string v)
    {
        v ??= "";
        return v.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
    }

    private static string Normalizar(string s)
    {
        var d = s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        return new string(d.Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark && ch != ' ').ToArray());
    }

    /// <summary>Divide uma linha CSV respeitando aspas.</summary>
    private static List<string> Separar(string linha, char delim)
    {
        var res = new List<string>();
        var atual = new StringBuilder();
        bool aspas = false;
        for (int i = 0; i < linha.Length; i++)
        {
            char ch = linha[i];
            if (ch == '"')
            {
                if (aspas && i + 1 < linha.Length && linha[i + 1] == '"')
                {
                    atual.Append('"');
                    i++;
                }
                else
                {
                    aspas = !aspas;
                }
            }
            else if (ch == delim && !aspas)
            {
                res.Add(atual.ToString().Trim());
                atual.Clear();
            }
            else
            {
                atual.Append(ch);
            }
        }
        res.Add(atual.ToString().Trim());
        return res;
    }
}
