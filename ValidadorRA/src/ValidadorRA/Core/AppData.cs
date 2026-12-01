/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Core: configurações e cache persistidos em disco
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

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ValidadorRA.Core;

/// <summary>Pasta de dados. Com um arquivo "portable.txt" ao lado do .exe, usa a pasta do programa.</summary>
public static class AppPaths
{
    public static string Pasta { get; } = Resolver();

    private static string Resolver()
    {
        string exeDir = AppContext.BaseDirectory;
        string? exe = Environment.ProcessPath;
        if (exe != null)
            exeDir = Path.GetDirectoryName(exe) ?? exeDir;

        string pasta = File.Exists(Path.Combine(exeDir, "portable.txt"))
            ? Path.Combine(exeDir, "dados")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CTRL3", "ValidadorRA");

        Directory.CreateDirectory(pasta);
        return pasta;
    }

    public static string Arquivo(string nome) => Path.Combine(Pasta, nome);
}

public sealed class Settings
{
    public int ConsoleId { get; set; }
    public bool IncluirSubpastas { get; set; }
    public bool ModoOffline { get; set; }
    public bool UsarCache { get; set; } = true;
    public int ConsultasSimultaneas { get; set; } = 3;
    public string UltimaPasta { get; set; } = "";

    /// <summary>Pasta raiz da biblioteca (ex.: \\BATOCERA\share\roms).</summary>
    public string BibliotecaRaiz { get; set; } = "";

    /// <summary>De quantos em quantos dias o catálogo de cada console é baixado de novo.</summary>
    public int CatalogoDias { get; set; } = 7;

    /// <summary>Chave da Web API do RetroAchievements, cifrada com DPAPI do usuário do Windows.</summary>
    public string ChaveApiCifrada { get; set; } = "";

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static Settings Carregar()
    {
        try
        {
            string p = AppPaths.Arquivo("config.json");
            if (File.Exists(p))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(p)) ?? new Settings();
        }
        catch
        {
            // config corrompida: volta ao padrão
        }
        return new Settings();
    }

    public void Salvar()
    {
        try
        {
            File.WriteAllText(AppPaths.Arquivo("config.json"), JsonSerializer.Serialize(this, Json));
        }
        catch
        {
            // sem permissão de escrita: segue sem salvar
        }
    }

    /// <summary>Variável de ambiente que substitui a chave salva (útil no modo linha de comando e em agendamentos).</summary>
    public const string VariavelChaveApi = "VALIDADORRA_CHAVE_API";

    public string LerChaveApi()
    {
        string? doAmbiente = Environment.GetEnvironmentVariable(VariavelChaveApi);
        if (!string.IsNullOrWhiteSpace(doAmbiente))
            return doAmbiente.Trim();
        if (string.IsNullOrEmpty(ChaveApiCifrada))
            return "";
        try
        {
            var bytes = ProtectedData.Unprotect(Convert.FromBase64String(ChaveApiCifrada), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch
        {
            return "";
        }
    }

    public void GravarChaveApi(string chave)
    {
        chave = chave.Trim();
        ChaveApiCifrada = chave.Length == 0
            ? ""
            : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(chave), null, DataProtectionScope.CurrentUser));
    }
}

/// <summary>Cache de hashes (por arquivo) e de consultas ao RetroAchievements (por hash).</summary>
public sealed class CacheStore
{
    public sealed class HashCacheItem
    {
        public List<string> Hashes { get; set; } = new();
        public List<int> Consoles { get; set; } = new();
    }

    public sealed class ConsultaCacheItem
    {
        public int GameId { get; set; }
        public string Titulo { get; set; } = "";
        /// <summary>-1 = ainda não consultado (cache antigo ou sem chave da Web API).</summary>
        public int Conquistas { get; set; } = -1;
        public string Icone { get; set; } = "";
        public DateTime ConsultadoEm { get; set; }
    }

    private sealed class Dados
    {
        public Dictionary<string, HashCacheItem> Hashes { get; set; } = new();
        public Dictionary<string, ConsultaCacheItem> Consultas { get; set; } = new();
    }

    private static readonly TimeSpan ValidadeCompativel = TimeSpan.FromDays(30);
    private static readonly TimeSpan ValidadeIncompativel = TimeSpan.FromDays(3);

    private readonly object _lock = new();
    private Dados _dados = new();
    private bool _sujo;

    private static string ArquivoCache => AppPaths.Arquivo("cache.json");

    public static CacheStore Carregar()
    {
        var c = new CacheStore();
        try
        {
            if (File.Exists(ArquivoCache))
                c._dados = JsonSerializer.Deserialize<Dados>(File.ReadAllText(ArquivoCache)) ?? new Dados();
        }
        catch
        {
            c._dados = new Dados();
        }
        return c;
    }

    public int TotalHashes { get { lock (_lock) return _dados.Hashes.Count; } }

    public bool TentarHash(string chave, out ResultadoHash resultado)
    {
        lock (_lock)
        {
            if (_dados.Hashes.TryGetValue(chave, out var item) && item.Hashes.Count > 0)
            {
                var lista = item.Hashes.Select((h, i) => new HashGerado(h, i < item.Consoles.Count ? item.Consoles[i] : 0)).ToList();
                resultado = new ResultadoHash(lista, "");
                return true;
            }
        }
        resultado = new ResultadoHash(Array.Empty<HashGerado>(), "");
        return false;
    }

    public void GuardarHash(string chave, ResultadoHash r)
    {
        lock (_lock)
        {
            _dados.Hashes[chave] = new HashCacheItem
            {
                Hashes = r.Hashes.Select(h => h.Hash).ToList(),
                Consoles = r.Hashes.Select(h => h.ConsoleId).ToList(),
            };
            _sujo = true;
        }
    }

    public bool TentarConsulta(string hash, out ConsultaCacheItem item)
    {
        lock (_lock)
        {
            if (_dados.Consultas.TryGetValue(hash, out var c))
            {
                var validade = c.GameId > 0 ? ValidadeCompativel : ValidadeIncompativel;
                if (DateTime.UtcNow - c.ConsultadoEm < validade)
                {
                    item = c;
                    return true;
                }
            }
        }
        item = new ConsultaCacheItem();
        return false;
    }

    public void GuardarConsulta(string hash, int gameId, InfoJogoRa? info)
    {
        lock (_lock)
        {
            _dados.Consultas[hash] = new ConsultaCacheItem
            {
                GameId = gameId,
                Titulo = info?.Titulo ?? "",
                Conquistas = info?.Conquistas ?? -1,
                Icone = info?.Icone ?? "",
                ConsultadoEm = DateTime.UtcNow,
            };
            _sujo = true;
        }
    }

    public void Limpar()
    {
        lock (_lock)
        {
            _dados = new Dados();
            _sujo = true;
        }
        Salvar();
    }

    public void Salvar()
    {
        string json;
        lock (_lock)
        {
            if (!_sujo)
                return;
            json = JsonSerializer.Serialize(_dados);
            _sujo = false;
        }
        try
        {
            string tmp = ArquivoCache + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, ArquivoCache, overwrite: true);
        }
        catch
        {
            // cache é opcional
        }
    }
}
