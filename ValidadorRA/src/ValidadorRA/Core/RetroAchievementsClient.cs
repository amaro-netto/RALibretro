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
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15) };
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
                using var resp = await _http.GetAsync(url, ct).ConfigureAwait(false);
                if (resp.StatusCode == HttpStatusCode.TooManyRequests || (int)resp.StatusCode >= 500)
                {
                    ultimoErro = $"HTTP {(int)resp.StatusCode}";
                    await Esperar(resp, tentativa, ct).ConfigureAwait(false);
                    continue;
                }

                string corpo = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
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

    /// <summary>Título do jogo pela Web API oficial (exige a chave da Web API da conta RA).</summary>
    public async Task<string> ConsultarTituloAsync(int gameId, string chaveApi, CancellationToken ct)
    {
        if (gameId <= 0 || string.IsNullOrWhiteSpace(chaveApi))
            return "";

        try
        {
            string url = $"{Base}/API/API_GetGame.php?i={gameId}&y={Uri.EscapeDataString(chaveApi)}";
            using var resp = await _http.GetAsync(url, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
                return "";
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
            return doc.RootElement.TryGetProperty("Title", out var t) ? t.GetString() ?? "" : "";
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return "";
        }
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
