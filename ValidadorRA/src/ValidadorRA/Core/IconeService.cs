/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Core: ícones dos jogos (baixa uma vez e guarda na pasta de dados)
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

using System.Collections.Concurrent;

namespace ValidadorRA.Core;

public sealed class IconeService
{
    private readonly RetroAchievementsClient _ra;
    private readonly string _pasta;
    private readonly ConcurrentDictionary<string, Task<string?>> _emAndamento = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _limite = new(4);

    public IconeService(RetroAchievementsClient ra, string? pasta = null)
    {
        _ra = ra;
        _pasta = pasta ?? AppPaths.Arquivo("icones");
    }

    /// <summary>Caminho do ícone no disco (baixa na primeira vez). Null se não houver ícone ou rede.</summary>
    public Task<string?> ObterAsync(string icone, CancellationToken ct = default)
    {
        if (!RetroAchievementsClient.IconeValido(icone))
            return Task.FromResult<string?>(null);

        string arquivo = Path.Combine(_pasta, Path.GetFileName(icone));
        if (File.Exists(arquivo))
            return Task.FromResult<string?>(arquivo);

        var tarefa = _emAndamento.GetOrAdd(icone, _ => BaixarAsync(icone, arquivo, ct));
        // falhas não ficam presas: a próxima chamada tenta de novo
        tarefa.ContinueWith(t => { if (t.Result == null) _emAndamento.TryRemove(icone, out _); },
            TaskContinuationOptions.OnlyOnRanToCompletion);
        return tarefa;
    }

    private async Task<string?> BaixarAsync(string icone, string arquivo, CancellationToken ct)
    {
        await _limite.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var bytes = await _ra.BaixarIconeAsync(icone, ct).ConfigureAwait(false);
            if (bytes == null)
                return null;
            Directory.CreateDirectory(_pasta);
            string tmp = arquivo + ".tmp";
            await File.WriteAllBytesAsync(tmp, bytes, ct).ConfigureAwait(false);
            File.Move(tmp, arquivo, overwrite: true);
            return arquivo;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch
        {
            return null;
        }
        finally
        {
            _limite.Release();
        }
    }
}
