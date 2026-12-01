/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Biblioteca: relatórios em HTML (página única) e CSV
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

using System.Net;
using System.Text;

namespace ValidadorRA.Core.Biblioteca;

public static class RelatorioBiblioteca
{
    private static readonly Situacao[] Ordem =
    {
        Situacao.HashErrado, Situacao.Correto, Situacao.SemConquistas, Situacao.NaoExiste,
        Situacao.Erro, Situacao.PastaDesconhecida, Situacao.Pendente,
    };

    private static string Cor(Situacao s) => s switch
    {
        Situacao.Correto => "#34D399",
        Situacao.HashErrado => "#FBBF24",
        Situacao.SemConquistas => "#60A5FA",
        Situacao.NaoExiste => "#F87171",
        _ => "#89939F",
    };

    private static string Explicacao(Situacao s) => s switch
    {
        Situacao.Correto => "O hash bate com o RetroAchievements e o jogo tem conquistas.",
        Situacao.HashErrado => "O jogo tem conquistas, mas este arquivo não é um dos dumps aceitos. Use um dos arquivos indicados.",
        Situacao.SemConquistas => "O jogo existe no RetroAchievements, mas ainda não tem conquistas.",
        Situacao.NaoExiste => "Nenhum jogo com esse hash ou nome foi encontrado no RetroAchievements para este console.",
        Situacao.Erro => "Não foi possível gerar o hash do arquivo.",
        Situacao.PastaDesconhecida => "Não foi possível identificar o console pela pasta.",
        _ => "O catálogo deste console ainda não foi baixado.",
    };

    public static void ExportarCsv(string destino, IEnumerable<ArquivoRegistro> itens, IReadOnlyDictionary<int, List<HashRa>> aceitos)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Situacao;Console;Pasta;Arquivo;Jogo;GameID;Conquistas;Hash;HashesAceitos;ArquivosAceitos;Caminho");
        foreach (var a in Ordenar(itens))
        {
            int jogo = a.GameId > 0 ? a.GameId : a.SugestaoGameId;
            aceitos.TryGetValue(a.SugestaoGameId, out var lista);
            var campos = new[]
            {
                BibliotecaService.Rotulo(a.Situacao),
                Consoles.NomeCurto(a.ConsoleId),
                a.PastaSistema,
                a.Arquivo,
                BibliotecaService.TituloDe(a) == a.Arquivo ? "" : BibliotecaService.TituloDe(a),
                jogo > 0 ? jogo.ToString() : "",
                a.Conquistas > 0 ? a.Conquistas.ToString() : "",
                a.Hash,
                a.Situacao == Situacao.HashErrado && lista != null ? string.Join(" | ", lista.Select(h => h.Md5)) : "",
                a.Situacao == Situacao.HashErrado && lista != null ? string.Join(" | ", lista.Select(h => h.Name)) : "",
                a.Caminho,
            };
            sb.AppendLine(string.Join(';', campos.Select(Csv)));
        }
        File.WriteAllText(destino, sb.ToString(), new UTF8Encoding(true));
    }

    public static void ExportarHtml(string destino, string raiz, IReadOnlyList<ArquivoRegistro> itens,
        IReadOnlyDictionary<int, List<HashRa>> aceitos, IReadOnlyList<Mudanca> mudancas, string versao)
    {
        string E(string s) => WebUtility.HtmlEncode(s ?? "");
        var sb = new StringBuilder();
        var contagem = itens.GroupBy(i => i.Situacao).ToDictionary(g => g.Key, g => g.Count());

        sb.Append($@"<!doctype html>
<html lang=""pt-BR"">
<head>
<meta charset=""utf-8"">
<meta name=""viewport"" content=""width=device-width, initial-scale=1"">
<title>Relatório da biblioteca · Validador RA</title>
<meta name=""author"" content=""Amaro Netto - Profissional de TI &amp; Designer · CTRL+3"">
<meta name=""generator"" content=""Validador RA {E(versao)} · Amaro Netto · CTRL+3"">
<meta name=""copyright"" content=""CTRL+3 · ctrl3.com.br"">
<style>
:root{{--bg:#101820;--sf:#161C24;--sf2:#1E2630;--bd:#2A3440;--tx:#F5F7FA;--mu:#89939F;--ac:#00D6C9}}
@media (prefers-color-scheme: light){{:root{{--bg:#F5F7FA;--sf:#FFFFFF;--sf2:#EEF1F5;--bd:#D9DEE5;--tx:#101820;--mu:#5B6672;--ac:#007A73}}}}
*{{box-sizing:border-box}}
body{{margin:0;background:var(--bg);color:var(--tx);font:14px/1.5 Inter,'Segoe UI',Arial,sans-serif}}
main{{max-width:1200px;margin:0 auto;padding:24px 16px 40px}}
h1{{font:700 26px Sora,'Segoe UI',sans-serif;margin:0}}
.kicker{{font:700 11px 'JetBrains Mono',Consolas,monospace;letter-spacing:.12em;color:var(--ac);text-transform:uppercase}}
.meta{{color:var(--mu);margin:4px 0 20px;word-break:break-all}}
.cards{{display:grid;grid-template-columns:repeat(auto-fit,minmax(150px,1fr));gap:10px;margin-bottom:24px}}
.card{{background:var(--sf);border:1px solid var(--bd);border-left:4px solid var(--c);border-radius:10px;padding:12px 14px;text-decoration:none;color:inherit}}
.card b{{display:block;font:700 24px Sora,'Segoe UI',sans-serif}}
.card span{{color:var(--mu);font-size:12px}}
section{{margin-top:28px}}
h2{{font:700 18px Sora,'Segoe UI',sans-serif;margin:0 0 4px;display:flex;gap:8px;align-items:center}}
h2 i{{width:10px;height:10px;border-radius:50%;background:var(--c);display:inline-block}}
p.exp{{color:var(--mu);margin:0 0 10px}}
.tbl{{overflow-x:auto;border:1px solid var(--bd);border-radius:10px}}
table{{width:100%;border-collapse:collapse;background:var(--sf)}}
th{{text-align:left;font:700 11px 'JetBrains Mono',Consolas,monospace;letter-spacing:.06em;color:var(--mu);text-transform:uppercase;padding:8px 10px;border-bottom:1px solid var(--bd);background:var(--sf2)}}
td{{padding:8px 10px;border-bottom:1px solid var(--bd);vertical-align:top}}
tr:last-child td{{border-bottom:0}}
code{{font:12px 'JetBrains Mono',Consolas,monospace;word-break:break-all}}
.ok code{{color:#34D399}}
ul.aceitos{{margin:6px 0 0;padding-left:18px;color:var(--mu)}}
a{{color:var(--ac)}}
footer{{margin-top:36px;color:var(--mu);font-size:12px;text-align:center}}
</style>
</head>
<body><main>
<div class=""kicker"">Validador RA · relatório da biblioteca</div>
<h1>Suas ROMs no RetroAchievements</h1>
<div class=""meta"">{E(raiz)} · gerado em {DateTime.Now:dd/MM/yyyy HH:mm} · {itens.Count} arquivos</div>
<div class=""cards"">");

        foreach (var s in Ordem.Where(contagem.ContainsKey))
            sb.Append($@"<a class=""card"" style=""--c:{Cor(s)}"" href=""#s{(int)s}""><b>{contagem[s]}</b><span>{E(BibliotecaService.Rotulo(s))}</span></a>");
        sb.Append("</div>");

        if (mudancas.Count > 0)
        {
            sb.Append(@"<section><h2 style=""--c:#00D6C9""><i></i>Mudanças recentes</h2><p class=""exp"">O que mudou nas últimas varreduras.</p><div class=""tbl""><table><tr><th>Quando</th><th>Arquivo</th><th>Antes</th><th>Agora</th></tr>");
            foreach (var m in mudancas.Take(200))
            {
                sb.Append($"<tr><td>{m.Quando.ToLocalTime():dd/MM HH:mm}</td><td>{E(Path.GetFileName(m.Caminho))}<br><span style=\"color:var(--mu)\">{E(m.Titulo)}</span></td>" +
                          $"<td>{(m.Antes.HasValue ? E(BibliotecaService.Rotulo(m.Antes.Value)) : "novo")}</td><td>{(m.Depois.HasValue ? E(BibliotecaService.Rotulo(m.Depois.Value)) : "removido")}</td></tr>");
            }
            sb.Append("</table></div></section>");
        }

        foreach (var s in Ordem.Where(contagem.ContainsKey))
        {
            sb.Append($@"<section id=""s{(int)s}""><h2 style=""--c:{Cor(s)}""><i></i>{E(BibliotecaService.Rotulo(s))} ({contagem[s]})</h2><p class=""exp"">{E(Explicacao(s))}</p><div class=""tbl""><table>");
            sb.Append("<tr><th>Console</th><th>Arquivo</th><th>Jogo no RA</th><th>Conquistas</th><th>Hash do arquivo</th></tr>");
            foreach (var a in Ordenar(itens.Where(i => i.Situacao == s)))
            {
                int jogo = a.GameId > 0 ? a.GameId : a.SugestaoGameId;
                string titulo = BibliotecaService.TituloDe(a) == a.Arquivo ? "-" : BibliotecaService.TituloDe(a);
                string link = jogo > 0 ? $"<a href=\"https://retroachievements.org/game/{jogo}\">{E(titulo)}</a>" : E(titulo);
                sb.Append($"<tr><td>{E(Consoles.NomeCurto(a.ConsoleId))}</td><td>{E(a.Arquivo)}");
                if (!string.IsNullOrEmpty(a.Erro))
                    sb.Append($"<br><span style=\"color:var(--mu)\">{E(a.Erro)}</span>");
                sb.Append($"</td><td>{link}");
                if (s == Situacao.HashErrado && aceitos.TryGetValue(a.SugestaoGameId, out var lista) && lista.Count > 0)
                {
                    sb.Append("<ul class=\"aceitos\">");
                    foreach (var h in lista.Take(12))
                        sb.Append($"<li>{E(h.Name)}<br><code>{E(h.Md5)}</code></li>");
                    sb.Append("</ul>");
                }
                sb.Append($"</td><td>{(a.Conquistas > 0 ? a.Conquistas.ToString() : "-")}</td><td class=\"{(s == Situacao.Correto ? "ok" : "")}\"><code>{E(a.Hash)}</code></td></tr>");
            }
            sb.Append("</table></div></section>");
        }

        sb.Append($@"<footer>Gerado pelo Validador RA {E(versao)} · Desenvolvido por <a href=""https://amaronetto.com.br"">Amaro Netto</a> · <a href=""https://ctrl3.com.br"">CTRL+3</a> · Dados do <a href=""https://retroachievements.org"">RetroAchievements</a></footer>
</main></body></html>");

        File.WriteAllText(destino, sb.ToString(), new UTF8Encoding(false));
    }

    private static IEnumerable<ArquivoRegistro> Ordenar(IEnumerable<ArquivoRegistro> itens) =>
        itens.OrderBy(i => Array.IndexOf(Ordem, i.Situacao)).ThenBy(i => Consoles.NomeCurto(i.ConsoleId)).ThenBy(i => i.Arquivo, StringComparer.OrdinalIgnoreCase);

    private static string Csv(string v)
    {
        v ??= "";
        return v.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
    }
}
