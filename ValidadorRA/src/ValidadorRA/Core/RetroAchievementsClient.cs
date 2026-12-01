/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Core: consultas ao site RetroAchievements (Game ID e título)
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
using System.Net.Http.Headers;
using System.Text.Json;

namespace ValidadorRA.Core;

public sealed record ConsultaRa(bool Ok, int GameId, string Titulo, string Erro);

/// <summary>Dados do jogo para a tabela: título, conquistas oficiais e ícone (/Images/xxxxx.png).</summary>
public sealed record InfoJogoRa(string Titulo, int Conquistas, string Icone);

/// <summary>Jogo do catálogo do RetroAchievements (API_GetGameList).</summary>
public sealed class JogoRa
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public int ConsoleId { get; set; }
    public string ConsoleName { get; set; } = "";
    public string ImageIcon { get; set; } = "";
    public int NumAchievements { get; set; }
    public int Points { get; set; }
    public List<string> Hashes { get; set; } = new();
}

/// <summary>Arquivo aceito para um jogo (API_GetGameHashes).</summary>
public sealed class HashRa
{
    public string Md5 { get; set; } = "";
    public string Name { get; set; } = "";
    public List<string> Labels { get; set; } = new();
}

public sealed class RaApiException : Exception
{
    public RaApiException(string msg) : base(msg) { }
}

public sealed class RetroAchievementsClient : IDisposable
{
    private readonly string Base;
    private readonly HttpClient _http;

    public RetroAchievementsClient(string versao, string baseUrl = "https://retroachievements.org")
    {
        Base = baseUrl.TrimEnd('/');
        var handler = new SocketsHttpHandler
        {
            // usa o proxy do sistema com as credenciais da rede, como o script original
            UseProxy = true,
            DefaultProxyCredentials = CredentialCache.DefaultNetworkCredentials,
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        };
        // tempo limite por requisição (o catálogo de alguns consoles é grande)
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromMinutes(3) };
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("ValidadorRA", versao));
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("(+https://github.com/amaro-netto/RALibretro)"));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    /// <summary>Consulta qual jogo do RetroAchievements corresponde ao hash (GameID 0 = não reconhecido).</summary>
    public async Task<ConsultaRa> ConsultarHashAsync(string hash, CancellationToken ct)
    {
        string url = $"{Base}/dorequest.php?r=gameid&m={hash.ToLowerInvariant()}";
        string ultimoErro = "";

        for (int tentativa = 0; tentativa < 4; tentativa++)
        {
            try
            {
                using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
                limite.CancelAfter(TimeSpan.FromSeconds(15));
                using var resp = await _http.GetAsync(url, limite.Token).ConfigureAwait(false);
                if (resp.StatusCode == HttpStatusCode.TooManyRequests || (int)resp.StatusCode >= 500)
                {
                    ultimoErro = $"HTTP {(int)resp.StatusCode}";
                    await Esperar(resp, tentativa, ct).ConfigureAwait(false);
                    continue;
                }

                string corpo = await resp.Content.ReadAsStringAsync(limite.Token).ConfigureAwait(false);
                using var doc = JsonDocument.Parse(corpo);
                var raiz = doc.RootElement;
                if (raiz.TryGetProperty("Success", out var sucesso) && sucesso.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    int id = raiz.TryGetProperty("GameID", out var g) && g.TryGetInt32(out var v) ? v : 0;
                    if (sucesso.GetBoolean())
                        return new ConsultaRa(true, id, "", "");

                    string erro = raiz.TryGetProperty("Error", out var e) ? e.GetString() ?? "" : "";
                    return new ConsultaRa(false, 0, "", string.IsNullOrEmpty(erro) ? "Resposta inválida do servidor" : erro);
                }
                return new ConsultaRa(false, 0, "", "Resposta inválida do servidor");
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                ultimoErro = ex is TaskCanceledException ? "Tempo de resposta esgotado" : ex.Message;
                await Task.Delay(TimeSpan.FromMilliseconds(400 * (tentativa + 1)), ct).ConfigureAwait(false);
            }
        }

        return new ConsultaRa(false, 0, "", "Erro de conexão: " + ultimoErro);
    }

    /// <summary>Título, número de conquistas e ícone pela Web API oficial (exige a chave da Web API da conta RA).</summary>
    public async Task<InfoJogoRa?> ConsultarJogoAsync(int gameId, string chaveApi, CancellationToken ct)
    {
        if (gameId <= 0 || string.IsNullOrWhiteSpace(chaveApi))
            return null;

        try
        {
            string url = $"{Base}/API/API_GetGameExtended.php?i={gameId}&f=3&y={Uri.EscapeDataString(chaveApi)}";
            using var resp = await _http.GetAsync(url, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
                return null;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
            var raiz = doc.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object)
                return null;

            string titulo = Texto(raiz, "Title");
            string icone = Texto(raiz, "ImageIcon");
            int conquistas = -1;
            if (Propriedade(raiz, "NumAchievements") is { ValueKind: JsonValueKind.Number } n)
                conquistas = n.GetInt32();
            else if (Propriedade(raiz, "Achievements") is { ValueKind: JsonValueKind.Object } lista)
                conquistas = lista.EnumerateObject().Count();
            return new InfoJogoRa(titulo, conquistas, IconeValido(icone) ? icone : "");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Endereço das imagens (media.retroachievements.org no site oficial).</summary>
    private string BaseMidia => Base == "https://retroachievements.org" ? "https://media.retroachievements.org" : Base;

    /// <summary>Só aceita caminhos simples do RA, como /Images/012345.png.</summary>
    public static bool IconeValido(string icone) =>
        System.Text.RegularExpressions.Regex.IsMatch(icone ?? "", @"^/Images/[A-Za-z0-9_\-]{1,64}\.(png|jpg|jpeg|gif)$");

    /// <summary>Baixa o ícone do jogo (bytes da imagem) ou null.</summary>
    public async Task<byte[]?> BaixarIconeAsync(string icone, CancellationToken ct)
    {
        if (!IconeValido(icone))
            return null;
        try
        {
            using var resp = await _http.GetAsync(BaseMidia + icone, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
                return null;
            var bytes = await resp.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            return bytes.Length is > 0 and < 2_000_000 ? bytes : null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private static JsonElement? Propriedade(JsonElement obj, string nome)
    {
        foreach (var p in obj.EnumerateObject())
            if (string.Equals(p.Name, nome, StringComparison.OrdinalIgnoreCase))
                return p.Value;
        return null;
    }

    private static string Texto(JsonElement obj, string nome) =>
        Propriedade(obj, nome) is { ValueKind: JsonValueKind.String } v ? v.GetString() ?? "" : "";

    private static readonly JsonSerializerOptions JsonApi = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Todos os jogos de um console, com os hashes aceitos (h=1). Resposta grande: guardar em cache.</summary>
    public async Task<List<JogoRa>> BaixarListaDeJogosAsync(int consoleId, string chaveApi, CancellationToken ct)
    {
        string url = $"{Base}/API/API_GetGameList.php?i={consoleId}&h=1&f=0&y={Uri.EscapeDataString(chaveApi)}";
        string json = await ObterComTentativasAsync(url, ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
            throw new RaApiException(MensagemDeErro(doc.RootElement) ?? "Resposta inesperada da lista de jogos");
        return JsonSerializer.Deserialize<List<JogoRa>>(json, JsonApi) ?? new List<JogoRa>();
    }

    /// <summary>Arquivos aceitos de um jogo: MD5, nome do arquivo (No-Intro/Redump) e rótulos.</summary>
    public async Task<List<HashRa>> BaixarHashesDoJogoAsync(int gameId, string chaveApi, CancellationToken ct)
    {
        string url = $"{Base}/API/API_GetGameHashes.php?i={gameId}&y={Uri.EscapeDataString(chaveApi)}";
        string json = await ObterComTentativasAsync(url, ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        var raiz = doc.RootElement;
        if (raiz.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in raiz.EnumerateObject())
                if (p.Name.Equals("Results", StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == JsonValueKind.Array)
                    return JsonSerializer.Deserialize<List<HashRa>>(p.Value.GetRawText(), JsonApi) ?? new List<HashRa>();
        }
        throw new RaApiException(MensagemDeErro(raiz) ?? "Resposta inesperada da lista de hashes");
    }

    private async Task<string> ObterComTentativasAsync(string url, CancellationToken ct)
    {
        string ultimoErro = "";
        for (int tentativa = 0; tentativa < 4; tentativa++)
        {
            try
            {
                using var resp = await _http.GetAsync(url, ct).ConfigureAwait(false);
                if (resp.StatusCode == HttpStatusCode.TooManyRequests || (int)resp.StatusCode >= 500)
                {
                    ultimoErro = $"HTTP {(int)resp.StatusCode}";
                    await Esperar(resp, tentativa, ct).ConfigureAwait(false);
                    continue;
                }
                if (resp.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                    throw new RaApiException("Chave da Web API recusada pelo RetroAchievements. Confira em Configurações.");
                if (!resp.IsSuccessStatusCode)
                    throw new RaApiException($"HTTP {(int)resp.StatusCode} do RetroAchievements");
                return await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                ultimoErro = ex is TaskCanceledException ? "Tempo de resposta esgotado" : ex.Message;
                await Task.Delay(TimeSpan.FromSeconds(1 + tentativa), ct).ConfigureAwait(false);
            }
        }
        throw new RaApiException("Erro de conexão: " + ultimoErro);
    }

    private static string? MensagemDeErro(JsonElement raiz)
    {
        if (raiz.ValueKind != JsonValueKind.Object)
            return null;
        foreach (var p in raiz.EnumerateObject())
            if ((p.Name.Equals("Error", StringComparison.OrdinalIgnoreCase) || p.Name.Equals("message", StringComparison.OrdinalIgnoreCase))
                && p.Value.ValueKind == JsonValueKind.String)
                return p.Value.GetString();
        return null;
    }

    private static Task Esperar(HttpResponseMessage resp, int tentativa, CancellationToken ct)
    {
        var espera = resp.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(Math.Pow(2, tentativa));
        if (espera > TimeSpan.FromSeconds(20))
            espera = TimeSpan.FromSeconds(20);
        return Task.Delay(espera, ct);
    }

    public void Dispose() => _http.Dispose();
}
