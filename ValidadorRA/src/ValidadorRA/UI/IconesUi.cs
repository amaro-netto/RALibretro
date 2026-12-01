/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module UI: ícones dos jogos nas tabelas (carregamento sob demanda)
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

using ValidadorRA.Core;

namespace ValidadorRA.UI;

/// <summary>
/// Guarda as imagens já reduzidas para a tabela. Na primeira vez, baixa em segundo plano
/// e avisa (na thread da tela) para a tabela se redesenhar.
/// </summary>
public sealed class IconesUi : IDisposable
{
    public const int Tamanho = 24;

    /// <summary>Imagem transparente usada quando não há ícone (evita o "X" vermelho do DataGridView).</summary>
    public static readonly Image Vazio = new Bitmap(1, 1);

    private readonly IconeService _servico;
    private readonly Control _dono;
    private readonly Dictionary<string, Image?> _imagens = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Disparado na thread da tela quando um ícone termina de carregar.</summary>
    public event Action<string>? Carregado;

    public IconesUi(IconeService servico, Control dono)
    {
        _servico = servico;
        _dono = dono;
    }

    public Image Obter(string icone)
    {
        if (string.IsNullOrEmpty(icone))
            return Vazio;
        if (_imagens.TryGetValue(icone, out var img))
            return img ?? Vazio;

        _imagens[icone] = null; // em andamento
        _ = CarregarAsync(icone);
        return Vazio;
    }

    private async Task CarregarAsync(string icone)
    {
        string? arquivo = await _servico.ObterAsync(icone).ConfigureAwait(false);
        Image? img = null;
        if (arquivo != null)
        {
            try
            {
                using var ms = new MemoryStream(await File.ReadAllBytesAsync(arquivo).ConfigureAwait(false));
                using var original = Image.FromStream(ms);
                var reduzida = new Bitmap(Tamanho, Tamanho);
                using (var g = Graphics.FromImage(reduzida))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(original, 0, 0, Tamanho, Tamanho);
                }
                img = reduzida;
            }
            catch
            {
                img = null;
            }
        }

        if (_dono.IsDisposed || !_dono.IsHandleCreated)
            return;
        try
        {
            _dono.BeginInvoke(() =>
            {
                // sem rede: fica sem ícone nesta sessão (não insiste a cada redesenho)
                _imagens[icone] = img;
                if (img != null)
                    Carregado?.Invoke(icone);
            });
        }
        catch (InvalidOperationException)
        {
        }
    }

    public void Dispose()
    {
        foreach (var img in _imagens.Values)
            img?.Dispose();
        _imagens.Clear();
    }
}
