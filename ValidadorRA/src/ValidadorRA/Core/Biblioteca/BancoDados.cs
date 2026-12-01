/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Biblioteca: banco local SQLite (arquivos escaneados, catálogo do RA e histórico)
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

using Microsoft.Data.Sqlite;

namespace ValidadorRA.Core.Biblioteca;

public enum Situacao
{
    Pendente = 0,
    Correto = 1,
    HashErrado = 2,
    SemConquistas = 3,
    NaoExiste = 4,
    Erro = 5,
    PastaDesconhecida = 6,
}

public sealed class JogoInfo
{
    public int GameId { get; init; }
    public int ConsoleId { get; init; }
    public string Titulo { get; init; } = "";
    public int Conquistas { get; init; }
    public int Pontos { get; init; }
    public string Icone { get; init; } = "";
}

public sealed class ArquivoRegistro
{
    public string Caminho { get; set; } = "";
    public long Tamanho { get; set; }
    public long Modificado { get; set; }
    public int ConsoleId { get; set; }
    public string PastaSistema { get; set; } = "";
    public List<string> Hashes { get; set; } = new();
    public Situacao Situacao { get; set; }
    public int GameId { get; set; }
    public string Titulo { get; set; } = "";
    public int Conquistas { get; set; }
    public int SugestaoGameId { get; set; }
    public string SugestaoTitulo { get; set; } = "";
    public string Erro { get; set; } = "";
    public DateTime VerificadoEm { get; set; }

    public string Arquivo => Path.GetFileName(Caminho);
    public string Hash => Hashes.FirstOrDefault() ?? "";
}

public sealed class Mudanca
{
    public string Caminho { get; set; } = "";
    public Situacao? Antes { get; set; }
    public Situacao? Depois { get; set; }
    public string Titulo { get; set; } = "";
    public DateTime Quando { get; set; }
}

/// <summary>Banco SQLite da biblioteca. Um único objeto por janela; os acessos são serializados.</summary>
public sealed class BancoDados : IDisposable
{
    private readonly SqliteConnection _con;
    private readonly object _lock = new();

    public BancoDados(string arquivo)
    {
        _con = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = arquivo, Pooling = false }.ToString());
        _con.Open();
        Executar("PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA foreign_keys=OFF;");
        CriarEsquema();
    }

    public static BancoDados AbrirPadrao() => new(AppPaths.Arquivo("biblioteca.db"));

    private void CriarEsquema()
    {
        Executar(@"
CREATE TABLE IF NOT EXISTS meta (chave TEXT PRIMARY KEY, valor TEXT);
CREATE TABLE IF NOT EXISTS catalogos (console_id INTEGER PRIMARY KEY, baixado_em TEXT NOT NULL, total INTEGER NOT NULL);
CREATE TABLE IF NOT EXISTS jogos (
  game_id INTEGER PRIMARY KEY, console_id INTEGER NOT NULL, titulo TEXT NOT NULL,
  conquistas INTEGER NOT NULL, pontos INTEGER NOT NULL, icone TEXT NOT NULL);
CREATE INDEX IF NOT EXISTS ix_jogos_console ON jogos(console_id);
CREATE TABLE IF NOT EXISTS hashes (md5 TEXT NOT NULL, game_id INTEGER NOT NULL, PRIMARY KEY (md5, game_id));
CREATE INDEX IF NOT EXISTS ix_hashes_game ON hashes(game_id);
CREATE TABLE IF NOT EXISTS hashes_info (
  game_id INTEGER NOT NULL, md5 TEXT NOT NULL, nome TEXT NOT NULL, rotulos TEXT NOT NULL, baixado_em TEXT NOT NULL,
  PRIMARY KEY (game_id, md5));
CREATE TABLE IF NOT EXISTS arquivos (
  caminho TEXT PRIMARY KEY COLLATE NOCASE, tamanho INTEGER NOT NULL, modificado INTEGER NOT NULL,
  console_id INTEGER NOT NULL, pasta_sistema TEXT NOT NULL, hashes TEXT NOT NULL,
  situacao INTEGER NOT NULL, game_id INTEGER NOT NULL, titulo TEXT NOT NULL, conquistas INTEGER NOT NULL,
  sugestao_game_id INTEGER NOT NULL, sugestao_titulo TEXT NOT NULL, erro TEXT NOT NULL, verificado_em TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS mudancas (
  id INTEGER PRIMARY KEY AUTOINCREMENT, caminho TEXT NOT NULL, antes INTEGER, depois INTEGER,
  titulo TEXT NOT NULL, quando TEXT NOT NULL);
CREATE INDEX IF NOT EXISTS ix_mudancas_quando ON mudancas(quando);
INSERT OR IGNORE INTO meta (chave, valor) VALUES ('versao_esquema', '1');");
    }

    // ------------------------------------------------------------------ catálogo

    public DateTime? CatalogoBaixadoEm(int consoleId)
    {
        lock (_lock)
        {
            using var cmd = Cmd("SELECT baixado_em FROM catalogos WHERE console_id = $c", ("$c", consoleId));
            return cmd.ExecuteScalar() is string s ? DateTime.Parse(s, null, System.Globalization.DateTimeStyles.RoundtripKind) : null;
        }
    }

    public IReadOnlyDictionary<int, (DateTime BaixadoEm, int Total)> Catalogos()
    {
        lock (_lock)
        {
            var d = new Dictionary<int, (DateTime, int)>();
            using var cmd = Cmd("SELECT console_id, baixado_em, total FROM catalogos");
            using var r = cmd.ExecuteReader();
            while (r.Read())
                d[r.GetInt32(0)] = (DateTime.Parse(r.GetString(1), null, System.Globalization.DateTimeStyles.RoundtripKind), r.GetInt32(2));
            return d;
        }
    }

    /// <summary>Substitui o catálogo de um console. Devolve os IDs de jogos que ganharam conquistas desde o catálogo anterior.</summary>
    public List<int> SalvarCatalogo(int consoleId, IReadOnlyList<JogoRa> jogos)
    {
        lock (_lock)
        {
            var antes = new Dictionary<int, int>();
            using (var cmd = Cmd("SELECT game_id, conquistas FROM jogos WHERE console_id = $c", ("$c", consoleId)))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    antes[r.GetInt32(0)] = r.GetInt32(1);

            using var tx = _con.BeginTransaction();
            Executar("DELETE FROM hashes WHERE game_id IN (SELECT game_id FROM jogos WHERE console_id = $c)", tx, ("$c", consoleId));
            Executar("DELETE FROM jogos WHERE console_id = $c", tx, ("$c", consoleId));

            using var insJogo = Cmd("INSERT OR REPLACE INTO jogos VALUES ($id, $c, $t, $q, $p, $i)", tx);
            using var insHash = Cmd("INSERT OR IGNORE INTO hashes VALUES ($m, $id)", tx);
            foreach (var j in jogos)
            {
                insJogo.Parameters.Clear();
                Param(insJogo, "$id", j.Id); Param(insJogo, "$c", consoleId); Param(insJogo, "$t", j.Title ?? "");
                Param(insJogo, "$q", j.NumAchievements); Param(insJogo, "$p", j.Points); Param(insJogo, "$i", j.ImageIcon ?? "");
                insJogo.ExecuteNonQuery();
                foreach (var h in j.Hashes ?? new List<string>())
                {
                    insHash.Parameters.Clear();
                    Param(insHash, "$m", h.ToUpperInvariant()); Param(insHash, "$id", j.Id);
                    insHash.ExecuteNonQuery();
                }
            }

            Executar("INSERT OR REPLACE INTO catalogos VALUES ($c, $d, $n)", tx,
                ("$c", consoleId), ("$d", DateTime.UtcNow.ToString("o")), ("$n", jogos.Count));
            tx.Commit();

            return antes.Count == 0
                ? new List<int>()
                : jogos.Where(j => j.NumAchievements > 0 && (!antes.TryGetValue(j.Id, out var q) || q == 0)).Select(j => j.Id).ToList();
        }
    }

    public List<JogoInfo> JogosPorHash(string md5)
    {
        lock (_lock)
        {
            using var cmd = Cmd(@"SELECT j.game_id, j.console_id, j.titulo, j.conquistas, j.pontos, j.icone
                                  FROM hashes h JOIN jogos j ON j.game_id = h.game_id WHERE h.md5 = $m", ("$m", md5.ToUpperInvariant()));
            return LerJogos(cmd);
        }
    }

    public List<JogoInfo> JogosDoConsole(int consoleId)
    {
        lock (_lock)
        {
            using var cmd = Cmd("SELECT game_id, console_id, titulo, conquistas, pontos, icone FROM jogos WHERE console_id = $c", ("$c", consoleId));
            return LerJogos(cmd);
        }
    }

    public JogoInfo? Jogo(int gameId)
    {
        lock (_lock)
        {
            using var cmd = Cmd("SELECT game_id, console_id, titulo, conquistas, pontos, icone FROM jogos WHERE game_id = $g", ("$g", gameId));
            return LerJogos(cmd).FirstOrDefault();
        }
    }

    public List<HashRa>? HashesInfo(int gameId, TimeSpan validade)
    {
        lock (_lock)
        {
            using var cmd = Cmd("SELECT md5, nome, rotulos, baixado_em FROM hashes_info WHERE game_id = $g", ("$g", gameId));
            using var r = cmd.ExecuteReader();
            var lista = new List<HashRa>();
            DateTime? baixado = null;
            while (r.Read())
            {
                lista.Add(new HashRa
                {
                    Md5 = r.GetString(0),
                    Name = r.GetString(1),
                    Labels = r.GetString(2).Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
                });
                baixado = DateTime.Parse(r.GetString(3), null, System.Globalization.DateTimeStyles.RoundtripKind);
            }
            return baixado.HasValue && DateTime.UtcNow - baixado.Value < validade ? lista : null;
        }
    }

    public void SalvarHashesInfo(int gameId, IEnumerable<HashRa> hashes)
    {
        lock (_lock)
        {
            using var tx = _con.BeginTransaction();
            Executar("DELETE FROM hashes_info WHERE game_id = $g", tx, ("$g", gameId));
            using var ins = Cmd("INSERT OR REPLACE INTO hashes_info VALUES ($g, $m, $n, $r, $d)", tx);
            string agora = DateTime.UtcNow.ToString("o");
            foreach (var h in hashes)
            {
                ins.Parameters.Clear();
                Param(ins, "$g", gameId); Param(ins, "$m", (h.Md5 ?? "").ToUpperInvariant()); Param(ins, "$n", h.Name ?? "");
                Param(ins, "$r", string.Join(',', h.Labels ?? new List<string>())); Param(ins, "$d", agora);
                ins.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }

    // ------------------------------------------------------------------ arquivos

    public Dictionary<string, ArquivoRegistro> ArquivosSob(string raiz)
    {
        lock (_lock)
        {
            string prefixo = Path.TrimEndingDirectorySeparator(Path.GetFullPath(raiz)) + Path.DirectorySeparatorChar;
            using var cmd = Cmd("SELECT * FROM arquivos WHERE caminho LIKE $p ESCAPE '\\'",
                ("$p", prefixo.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%"));
            using var r = cmd.ExecuteReader();
            var d = new Dictionary<string, ArquivoRegistro>(StringComparer.OrdinalIgnoreCase);
            while (r.Read())
            {
                var a = new ArquivoRegistro
                {
                    Caminho = r.GetString(0),
                    Tamanho = r.GetInt64(1),
                    Modificado = r.GetInt64(2),
                    ConsoleId = r.GetInt32(3),
                    PastaSistema = r.GetString(4),
                    Hashes = r.GetString(5).Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
                    Situacao = (Situacao)r.GetInt32(6),
                    GameId = r.GetInt32(7),
                    Titulo = r.GetString(8),
                    Conquistas = r.GetInt32(9),
                    SugestaoGameId = r.GetInt32(10),
                    SugestaoTitulo = r.GetString(11),
                    Erro = r.GetString(12),
                    VerificadoEm = DateTime.Parse(r.GetString(13), null, System.Globalization.DateTimeStyles.RoundtripKind),
                };
                d[a.Caminho] = a;
            }
            return d;
        }
    }

    public void SalvarArquivos(IEnumerable<ArquivoRegistro> arquivos)
    {
        lock (_lock)
        {
            using var tx = _con.BeginTransaction();
            using var cmd = Cmd(@"INSERT OR REPLACE INTO arquivos VALUES
                ($c, $t, $m, $con, $ps, $h, $s, $g, $ti, $q, $sg, $st, $e, $v)", tx);
            foreach (var a in arquivos)
            {
                cmd.Parameters.Clear();
                Param(cmd, "$c", a.Caminho); Param(cmd, "$t", a.Tamanho); Param(cmd, "$m", a.Modificado);
                Param(cmd, "$con", a.ConsoleId); Param(cmd, "$ps", a.PastaSistema); Param(cmd, "$h", string.Join(',', a.Hashes));
                Param(cmd, "$s", (int)a.Situacao); Param(cmd, "$g", a.GameId); Param(cmd, "$ti", a.Titulo);
                Param(cmd, "$q", a.Conquistas); Param(cmd, "$sg", a.SugestaoGameId); Param(cmd, "$st", a.SugestaoTitulo);
                Param(cmd, "$e", a.Erro); Param(cmd, "$v", a.VerificadoEm.ToString("o"));
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }

    public void RemoverArquivos(IEnumerable<string> caminhos)
    {
        lock (_lock)
        {
            using var tx = _con.BeginTransaction();
            using var cmd = Cmd("DELETE FROM arquivos WHERE caminho = $c", tx);
            foreach (var c in caminhos)
            {
                cmd.Parameters.Clear();
                Param(cmd, "$c", c);
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }

    // ------------------------------------------------------------------ mudanças

    public void RegistrarMudancas(IEnumerable<Mudanca> mudancas)
    {
        lock (_lock)
        {
            using var tx = _con.BeginTransaction();
            using var cmd = Cmd("INSERT INTO mudancas (caminho, antes, depois, titulo, quando) VALUES ($c, $a, $d, $t, $q)", tx);
            foreach (var m in mudancas)
            {
                cmd.Parameters.Clear();
                Param(cmd, "$c", m.Caminho);
                Param(cmd, "$a", m.Antes.HasValue ? (object)(int)m.Antes.Value : DBNull.Value);
                Param(cmd, "$d", m.Depois.HasValue ? (object)(int)m.Depois.Value : DBNull.Value);
                Param(cmd, "$t", m.Titulo);
                Param(cmd, "$q", m.Quando.ToString("o"));
                cmd.ExecuteNonQuery();
            }
            // guarda só os últimos 90 dias
            Executar("DELETE FROM mudancas WHERE quando < $lim", tx, ("$lim", DateTime.UtcNow.AddDays(-90).ToString("o")));
            tx.Commit();
        }
    }

    public List<Mudanca> MudancasRecentes(int limite = 500)
    {
        lock (_lock)
        {
            using var cmd = Cmd("SELECT caminho, antes, depois, titulo, quando FROM mudancas ORDER BY id DESC LIMIT $l", ("$l", limite));
            using var r = cmd.ExecuteReader();
            var lista = new List<Mudanca>();
            while (r.Read())
            {
                lista.Add(new Mudanca
                {
                    Caminho = r.GetString(0),
                    Antes = r.IsDBNull(1) ? null : (Situacao)r.GetInt32(1),
                    Depois = r.IsDBNull(2) ? null : (Situacao)r.GetInt32(2),
                    Titulo = r.GetString(3),
                    Quando = DateTime.Parse(r.GetString(4), null, System.Globalization.DateTimeStyles.RoundtripKind),
                });
            }
            return lista;
        }
    }

    // ------------------------------------------------------------------ utilitários

    private static List<JogoInfo> LerJogos(SqliteCommand cmd)
    {
        using var r = cmd.ExecuteReader();
        var lista = new List<JogoInfo>();
        while (r.Read())
        {
            lista.Add(new JogoInfo
            {
                GameId = r.GetInt32(0), ConsoleId = r.GetInt32(1), Titulo = r.GetString(2),
                Conquistas = r.GetInt32(3), Pontos = r.GetInt32(4), Icone = r.GetString(5),
            });
        }
        return lista;
    }

    private SqliteCommand Cmd(string sql, params (string Nome, object Valor)[] ps) => Cmd(sql, null, ps);

    private SqliteCommand Cmd(string sql, SqliteTransaction? tx, params (string Nome, object Valor)[] ps)
    {
        var cmd = _con.CreateCommand();
        cmd.CommandText = sql;
        cmd.Transaction = tx;
        foreach (var (n, v) in ps)
            Param(cmd, n, v);
        return cmd;
    }

    private static void Param(SqliteCommand cmd, string nome, object valor) => cmd.Parameters.AddWithValue(nome, valor);

    private void Executar(string sql, params (string Nome, object Valor)[] ps) => Executar(sql, null, ps);

    private void Executar(string sql, SqliteTransaction? tx, params (string Nome, object Valor)[] ps)
    {
        using var cmd = Cmd(sql, tx, ps);
        cmd.ExecuteNonQuery();
    }

    public void Dispose()
    {
        lock (_lock)
            _con.Dispose();
    }
}
