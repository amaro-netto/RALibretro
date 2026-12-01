/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module UI: configurações (chave da Web API, consultas simultâneas e cache)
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

using System.Diagnostics;
using ValidadorRA.Core;

namespace ValidadorRA.UI;

public sealed class SettingsForm : Form
{
    private readonly Settings _cfg;
    private readonly CacheStore _cache;
    private readonly TextBox _txtChave = new();
    private readonly NumericUpDown _numConsultas = new();
    private readonly CheckBox _chkCache = new();
    private readonly Label _lblErro = Theme.Rotulo("", 9f, FontStyle.Bold, Theme.Perigo);

    public SettingsForm(Settings cfg, CacheStore cache)
    {
        _cfg = cfg;
        _cache = cache;

        Text = "Configurações · Validador RA";
        Icon = Theme.IconeApp();
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = Theme.Grafite;
        ForeColor = Theme.BrancoSuave;
        Font = Theme.Texto();

        var t = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(22), MaximumSize = new Size(560, 0) };

        t.Controls.Add(Theme.Rotulo("Chave da Web API do RetroAchievements (opcional)", 10f, FontStyle.Bold));
        var ajuda = Theme.Rotulo("Com a chave, o programa mostra o título de cada jogo compatível. Sem ela, mostra só o Game ID. " +
                                 "A chave fica guardada neste computador, cifrada para o seu usuário do Windows.", 8.5f, FontStyle.Regular, Theme.Cinza);
        ajuda.MaximumSize = new Size(500, 0);
        t.Controls.Add(ajuda);

        _txtChave.Width = 500;
        _txtChave.UseSystemPasswordChar = true;
        _txtChave.BorderStyle = BorderStyle.FixedSingle;
        _txtChave.BackColor = Theme.Superficie2;
        _txtChave.ForeColor = Theme.BrancoSuave;
        _txtChave.Text = cfg.LerChaveApi();
        _txtChave.Margin = new Padding(0, 4, 0, 4);
        t.Controls.Add(_txtChave);

        var link = new LinkLabel
        {
            Text = "Onde encontro minha chave? (retroachievements.org > Configurações > Chaves)",
            AutoSize = true,
            LinkColor = Theme.Turquesa,
            ActiveLinkColor = Theme.BrancoSuave,
            Font = Theme.Texto(8.5f),
            Margin = new Padding(0, 0, 0, 16),
        };
        link.LinkClicked += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo("https://retroachievements.org/settings") { UseShellExecute = true }); }
            catch { }
        };
        t.Controls.Add(link);

        t.Controls.Add(Theme.Rotulo("Consultas simultâneas ao RetroAchievements (1 a 6)", 10f, FontStyle.Bold));
        _numConsultas.Minimum = 1;
        _numConsultas.Maximum = 6;
        _numConsultas.Value = Math.Clamp(cfg.ConsultasSimultaneas, 1, 6);
        _numConsultas.BackColor = Theme.Superficie2;
        _numConsultas.ForeColor = Theme.BrancoSuave;
        _numConsultas.Width = 80;
        _numConsultas.Margin = new Padding(0, 4, 0, 16);
        t.Controls.Add(_numConsultas);

        _chkCache.Text = $"Reaproveitar hashes e consultas já feitas (cache com {cache.TotalHashes} arquivo(s))";
        _chkCache.AutoSize = true;
        _chkCache.Checked = cfg.UsarCache;
        _chkCache.ForeColor = Theme.BrancoSuave;
        t.Controls.Add(_chkCache);

        var btnLimparCache = Theme.Botao("Limpar cache");
        btnLimparCache.Margin = new Padding(0, 6, 0, 6);
        btnLimparCache.Click += (_, _) =>
        {
            _cache.Limpar();
            _chkCache.Text = "Reaproveitar hashes e consultas já feitas (cache vazio)";
        };
        t.Controls.Add(btnLimparCache);

        var pasta = Theme.Rotulo("Dados salvos em: " + AppPaths.Pasta, 8f, FontStyle.Regular, Theme.Cinza);
        pasta.MaximumSize = new Size(500, 0);
        pasta.Margin = new Padding(0, 6, 0, 14);
        t.Controls.Add(pasta);
        t.Controls.Add(_lblErro);

        var botoes = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
        var ok = Theme.Botao("Salvar", primario: true);
        ok.Margin = Padding.Empty;
        var cancelar = Theme.Botao("Cancelar");
        cancelar.DialogResult = DialogResult.Cancel;
        ok.Click += (_, _) => Salvar();
        botoes.Controls.Add(ok);
        botoes.Controls.Add(cancelar);
        t.Controls.Add(botoes);

        Controls.Add(t);
        AcceptButton = ok;
        CancelButton = cancelar;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.BarraEscura(this);
    }

    private void Salvar()
    {
        string chave = _txtChave.Text.Trim();
        if (chave.Length > 0 && (chave.Length < 16 || chave.Any(char.IsWhiteSpace)))
        {
            _lblErro.Text = "A chave parece inválida: confira se copiou ela inteira, sem espaços.";
            _txtChave.Focus();
            return;
        }

        try
        {
            _cfg.GravarChaveApi(chave);
        }
        catch (Exception ex)
        {
            _lblErro.Text = "Não foi possível guardar a chave: " + ex.Message;
            return;
        }

        _cfg.ConsultasSimultaneas = (int)_numConsultas.Value;
        _cfg.UsarCache = _chkCache.Checked;
        DialogResult = DialogResult.OK;
        Close();
    }
}
