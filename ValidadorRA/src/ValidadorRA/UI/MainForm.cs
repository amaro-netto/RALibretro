/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module UI: janela principal (lote de ROMs, CSV, filtros e ações)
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
using System.Reflection;
using ValidadorRA.Core;
using ValidadorRA.Core.Biblioteca;

namespace ValidadorRA.UI;

public sealed class MainForm : Form
{
    private readonly Settings _cfg;
    private readonly CacheStore _cache;
    private readonly RetroAchievementsClient _ra;
    private readonly HashService _hasher;
    private readonly IconesUi _icones;
    private BancoDados? _catalogo;
    private readonly object _lockCatalogo = new();
    private readonly Validador _validador;

    private readonly List<RomResult> _itens = new();
    private readonly Dictionary<RomResult, DataGridViewRow> _linhas = new();
    private CancellationTokenSource? _cts;
    private int _concluidos;
    private int _total;

    // controles
    private readonly ComboBox _cmbConsole = new();
    private readonly CheckBox _chkSubpastas = new();
    private readonly CheckBox _chkOffline = new();
    private readonly Button _btnArquivos = Theme.Botao("Selecionar arquivo(s)...", primario: true);
    private readonly Button _btnPasta = Theme.Botao("Selecionar pasta...");
    private readonly Button _btnCsv = Theme.Botao("Validar CSV...");
    private readonly Button _btnCancelar = Theme.Botao("Cancelar", cor: Color.FromArgb(127, 29, 29));
    private readonly Label _lblStatus = Theme.Rotulo("Pronto. Arraste uma pasta, ROMs/ISOs ou um relatório .CSV para a janela.", 9.5f, FontStyle.Bold, Theme.Cinza);
    private readonly ProgressBar _progresso = new();
    private readonly ComboBox _cmbFiltro = new();
    private readonly TextBox _txtBusca = new();
    private readonly Label _lblContagem = Theme.Rotulo("", 9f, FontStyle.Regular, Theme.Cinza);
    private readonly DataGridView _grid = new();
    private readonly Button _btnCopiar = Theme.Botao("Copiar hash");
    private readonly Button _btnPagina = Theme.Botao("Abrir página do jogo (RA)");
    private readonly Button _btnLocal = Theme.Botao("Mostrar arquivo");
    private readonly Button _btnExportar = Theme.Botao("Exportar relatório (.CSV)", primario: true);
    private readonly Button _btnLimpar = Theme.Botao("Limpar lista");
    private readonly System.Windows.Forms.Timer _timerCopiado = new() { Interval = 900 };

    private static string Versao =>
        Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "1.0.0";

    private readonly string[] _entradasIniciais;

    public MainForm(Settings cfg, CacheStore cache, string[]? entradasIniciais = null)
    {
        _cfg = cfg;
        _cache = cache;
        _entradasIniciais = entradasIniciais?.Where(a => File.Exists(a) || Directory.Exists(a)).ToArray() ?? Array.Empty<string>();
        // VALIDADORRA_API_BASE permite apontar para um servidor de testes; o padrão é o site oficial.
        string? apiBase = Environment.GetEnvironmentVariable("VALIDADORRA_API_BASE");
        _ra = string.IsNullOrWhiteSpace(apiBase) ? new RetroAchievementsClient(Versao) : new RetroAchievementsClient(Versao, apiBase);
        _hasher = new HashService(cache);
        _validador = new Validador(_hasher, _ra, cache) { CatalogoLocal = InfoDoCatalogo };
        _icones = new IconesUi(new IconeService(_ra), this);
        _icones.Carregado += icone =>
        {
            foreach (var (r, linha) in _linhas)
                if (string.Equals(r.Icone, icone, StringComparison.OrdinalIgnoreCase))
                    linha.Cells["Icone"].Value = _icones.Obter(icone);
        };
        _validador.Atualizado += r => NaUi(() => AtualizarLinha(r));
        _validador.Concluido += _ => NaUi(ItemConcluido);

        Text = $"Validador RA {Versao} · RetroAchievements";
        Icon = Theme.IconeApp();
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1100, 720);
        MinimumSize = new Size(860, 560);
        BackColor = Theme.Grafite;
        ForeColor = Theme.BrancoSuave;
        Font = Theme.Texto();
        AllowDrop = true;
        KeyPreview = true;

        MontarLayout();
        ConfigurarEventos();
        AplicarConfiguracoes();
        AtualizarBotoes();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.BarraEscura(this);
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        string? erro = NativeHasher.VerificarBiblioteca();
        if (erro != null)
        {
            DefinirStatus("ERRO: " + erro, Theme.Perigo);
            MessageBox.Show(this, erro + "\n\nBaixe novamente o ValidadorRA.exe na página de versões do projeto.",
                "Validador RA", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (_entradasIniciais.Length == 1 && _entradasIniciais[0].EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            await ValidarCsv(_entradasIniciais[0]);
        else if (_entradasIniciais.Length > 0)
            await ProcessarEntradas(_entradasIniciais);
    }

    // ------------------------------------------------------------------ layout

    private void MontarLayout()
    {
        var raiz = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            Padding = new Padding(20, 14, 20, 10),
            BackColor = Theme.Grafite,
        };
        for (int i = 0; i < 8; i++)
            raiz.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        raiz.RowStyles[5] = new RowStyle(SizeType.Percent, 100);

        raiz.Controls.Add(Cabecalho(), 0, 0);
        raiz.Controls.Add(LinhaOpcoes(), 0, 1);
        raiz.Controls.Add(AreaSoltar(), 0, 2);
        raiz.Controls.Add(LinhaStatus(), 0, 3);
        raiz.Controls.Add(LinhaFiltro(), 0, 4);
        raiz.Controls.Add(Grade(), 0, 5);
        raiz.Controls.Add(LinhaAcoes(), 0, 6);
        raiz.Controls.Add(Rodape(), 0, 7);
        Controls.Add(raiz);
    }

    private Control Cabecalho()
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 0, 0, 10) };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var titulos = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty };
        var titulo = new Label { Text = "Validador RA", AutoSize = true, Font = Theme.Titulo(18f), ForeColor = Theme.BrancoSuave, Margin = Padding.Empty };
        var sub = Theme.Rotulo("VALIDADOR DE ROMS PARA RETROACHIEVEMENTS", 8.5f, FontStyle.Bold, Theme.Turquesa);
        sub.Font = Theme.Mono(8.5f, FontStyle.Bold);
        titulos.Controls.Add(titulo);
        titulos.Controls.Add(sub);

        var direita = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
        var btnBiblioteca = Theme.Botao("Biblioteca (Batocera)", primario: true);
        btnBiblioteca.Click += (_, _) => { using var f = new BibliotecaForm(_cfg, _hasher, _ra, Versao); f.ShowDialog(this); };
        var btnConfig = Theme.Botao("Configurações");
        btnConfig.Click += (_, _) => AbrirConfiguracoes();
        var btnSobre = Theme.Botao("Sobre");
        btnSobre.Margin = Padding.Empty;
        btnSobre.Click += (_, _) => { using var f = new AboutForm(Versao); f.ShowDialog(this); };
        direita.Controls.Add(btnBiblioteca);
        direita.Controls.Add(btnConfig);
        direita.Controls.Add(btnSobre);

        t.Controls.Add(titulos, 0, 0);
        t.Controls.Add(direita, 1, 0);
        return t;
    }

    private Control LinhaOpcoes()
    {
        var f = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 8) };

        var bloco = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 18, 0) };
        bloco.Controls.Add(Theme.Rotulo("1. Console (deixe em detectar automaticamente ou escolha um)", 9f, FontStyle.Bold));
        _cmbConsole.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbConsole.Width = 360;
        _cmbConsole.FlatStyle = FlatStyle.Flat;
        _cmbConsole.BackColor = Theme.Superficie2;
        _cmbConsole.ForeColor = Theme.BrancoSuave;
        _cmbConsole.Font = Theme.Texto(10f);
        _cmbConsole.MaxDropDownItems = 20;
        _cmbConsole.Items.AddRange(Consoles.Lista.Cast<object>().ToArray());
        bloco.Controls.Add(_cmbConsole);

        _chkSubpastas.Text = "Incluir subpastas";
        _chkOffline.Text = "Modo offline (só gera os hashes)";
        foreach (var chk in new[] { _chkSubpastas, _chkOffline })
        {
            chk.AutoSize = true;
            chk.ForeColor = Theme.BrancoSuave;
            chk.Margin = new Padding(0, 26, 18, 0);
            chk.Cursor = Cursors.Hand;
        }
        _chkOffline.ForeColor = Theme.Alerta;
        _chkOffline.Font = Theme.Texto(9.5f, FontStyle.Bold);

        f.Controls.Add(bloco);
        f.Controls.Add(_chkSubpastas);
        f.Controls.Add(_chkOffline);
        return f;
    }

    private Control AreaSoltar()
    {
        var painel = new Panel
        {
            Dock = DockStyle.Fill,
            Height = 96,
            BackColor = Theme.Superficie,
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(0, 0, 0, 10),
        };
        painel.Paint += (_, e) =>
        {
            using var caneta = new Pen(Theme.TurquesaProfundo, 1.5f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
            e.Graphics.DrawRectangle(caneta, 1, 1, painel.Width - 3, painel.Height - 3);
        };
        painel.Resize += (_, _) => painel.Invalidate();

        var dica = Theme.Rotulo("2. Arraste uma PASTA, ROMs/ISOs ou um relatório .CSV para cá, ou use os botões:", 9.5f, FontStyle.Regular, Theme.Cinza);
        dica.Dock = DockStyle.Top;
        dica.AutoSize = false;
        dica.Height = 26;
        dica.TextAlign = ContentAlignment.MiddleCenter;

        var botoes = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Top, BackColor = Color.Transparent };
        botoes.Controls.AddRange(new Control[] { _btnArquivos, _btnPasta, _btnCsv, _btnCancelar });
        _btnCancelar.Margin = Padding.Empty;

        var centro = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Color.Transparent };
        centro.Controls.Add(botoes);
        botoes.Anchor = AnchorStyles.None;

        painel.Controls.Add(centro);
        painel.Controls.Add(dica);
        return painel;
    }

    private Control LinhaStatus()
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, Margin = new Padding(0, 0, 0, 8) };
        _lblStatus.AutoEllipsis = true;
        _lblStatus.AutoSize = false;
        _lblStatus.Dock = DockStyle.Fill;
        _lblStatus.Height = 22;
        _progresso.Dock = DockStyle.Fill;
        _progresso.Height = 10;
        _progresso.Style = ProgressBarStyle.Continuous;
        t.Controls.Add(_lblStatus, 0, 0);
        t.Controls.Add(_progresso, 0, 1);
        return t;
    }

    private Control LinhaFiltro()
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 4, Margin = new Padding(0, 0, 0, 6) };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var lbl = Theme.Rotulo("Mostrar:", 9f, FontStyle.Regular, Theme.Cinza);
        lbl.Anchor = AnchorStyles.Left;
        lbl.Margin = new Padding(0, 0, 6, 0);

        _cmbFiltro.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbFiltro.FlatStyle = FlatStyle.Flat;
        _cmbFiltro.BackColor = Theme.Superficie2;
        _cmbFiltro.ForeColor = Theme.BrancoSuave;
        _cmbFiltro.Width = 170;
        _cmbFiltro.Margin = new Padding(0, 0, 10, 0);
        _cmbFiltro.Items.AddRange(new object[] { "Todos", "Compatíveis", "Incompatíveis", "Erros / sem rede", "Somente hash (offline)" });
        _cmbFiltro.SelectedIndex = 0;

        _txtBusca.PlaceholderText = "Buscar por nome, hash ou título...";
        _txtBusca.BorderStyle = BorderStyle.FixedSingle;
        _txtBusca.BackColor = Theme.Superficie2;
        _txtBusca.ForeColor = Theme.BrancoSuave;
        _txtBusca.Dock = DockStyle.Fill;

        _lblContagem.Anchor = AnchorStyles.Right;
        _lblContagem.Margin = Padding.Empty;

        t.Controls.Add(lbl, 0, 0);
        t.Controls.Add(_cmbFiltro, 1, 0);
        t.Controls.Add(_txtBusca, 2, 0);
        t.Controls.Add(_lblContagem, 3, 0);
        return t;
    }

    private Control Grade()
    {
        var g = _grid;
        g.Dock = DockStyle.Fill;
        g.Margin = new Padding(0, 0, 0, 10);
        g.BackgroundColor = Theme.Superficie;
        g.BorderStyle = BorderStyle.None;
        g.GridColor = Theme.Borda;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.AllowUserToAddRows = false;
        g.AllowUserToDeleteRows = false;
        g.AllowUserToResizeRows = false;
        g.ReadOnly = true;
        g.RowHeadersVisible = false;
        g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        g.MultiSelect = true;
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        g.EnableHeadersVisualStyles = false;
        g.ShowCellToolTips = true;
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.ColumnHeadersHeight = 32;
        g.RowTemplate.Height = 28;
        g.ColumnHeadersDefaultCellStyle.BackColor = Theme.Grafite;
        g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Cinza;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Grafite;
        g.ColumnHeadersDefaultCellStyle.Font = Theme.Mono(8.5f, FontStyle.Bold);
        g.DefaultCellStyle.BackColor = Theme.Superficie;
        g.DefaultCellStyle.ForeColor = Theme.BrancoSuave;
        g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(0, 74, 70);
        g.DefaultCellStyle.SelectionForeColor = Theme.BrancoSuave;
        g.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
        g.AlternatingRowsDefaultCellStyle.BackColor = Theme.Superficie2;

        typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(g, true);

        var colIcone = new DataGridViewImageColumn
        {
            Name = "Icone", HeaderText = "", Width = IconesUi.Tamanho + 10, AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            ImageLayout = DataGridViewImageCellLayout.Normal, SortMode = DataGridViewColumnSortMode.NotSortable, Resizable = DataGridViewTriState.False,
        };
        colIcone.DefaultCellStyle.NullValue = null;
        colIcone.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        _grid.Columns.Add(colIcone);
        AdicionarColuna("Status", "STATUS", 16, Theme.Texto(9f, FontStyle.Bold));
        AdicionarColuna("Arquivo", "ARQUIVO", 32, null);
        AdicionarColuna("Console", "CONSOLE", 8, null);
        AdicionarColuna("GameId", "GAME ID", 8, null);
        AdicionarColuna("Titulo", "TÍTULO (RA)", 18, null);
        AdicionarColuna("Conquistas", "CONQ.", 6, null);
        _grid.Columns["Conquistas"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        AdicionarColuna("Hash", "HASH (RETROACHIEVEMENTS)", 24, Theme.Mono(9f));

        var menu = new ContextMenuStrip { BackColor = Theme.Superficie2, ForeColor = Theme.BrancoSuave, ShowImageMargin = false };
        menu.Items.Add("Copiar hash", null, (_, _) => CopiarHash());
        menu.Items.Add("Copiar linha(s) selecionada(s)", null, (_, _) => CopiarLinhas());
        menu.Items.Add("Abrir página do jogo (RA)", null, (_, _) => AbrirPagina());
        menu.Items.Add("Mostrar arquivo na pasta", null, (_, _) => MostrarArquivo());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Consultar novamente online", null, async (_, _) => await RevalidarSelecionados());
        menu.Opening += (_, e) => e.Cancel = _grid.SelectedRows.Count == 0;
        g.ContextMenuStrip = menu;

        return g;
    }

    private void AdicionarColuna(string nome, string titulo, float peso, Font? fonte)
    {
        var c = new DataGridViewTextBoxColumn { Name = nome, HeaderText = titulo, FillWeight = peso, SortMode = DataGridViewColumnSortMode.Automatic };
        if (fonte != null)
            c.DefaultCellStyle.Font = fonte;
        _grid.Columns.Add(c);
    }

    private Control LinhaAcoes()
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 0, 0, 6) };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var esquerda = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = Padding.Empty };
        esquerda.Controls.AddRange(new Control[] { _btnCopiar, _btnPagina, _btnLocal, _btnExportar });
        _btnLimpar.Margin = Padding.Empty;
        _btnLimpar.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        t.Controls.Add(esquerda, 0, 0);
        t.Controls.Add(_btnLimpar, 1, 0);
        return t;
    }

    private Control Rodape()
    {
        var link = new LinkLabel
        {
            Text = "Desenvolvido por Amaro Netto · CTRL+3",
            AutoSize = true,
            Font = Theme.Texto(8.5f),
            LinkColor = Theme.Turquesa,
            ActiveLinkColor = Theme.BrancoSuave,
            VisitedLinkColor = Theme.Turquesa,
            ForeColor = Theme.Cinza,
            LinkBehavior = LinkBehavior.HoverUnderline,
            Margin = Padding.Empty,
            Anchor = AnchorStyles.Right,
        };
        link.Links.Clear();
        link.Links.Add(16, 11, "https://amaronetto.com.br");
        link.Links.Add(30, 6, "https://ctrl3.com.br");
        link.LinkClicked += (_, e) => AbrirUrl(e.Link?.LinkData as string);

        var t = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = Padding.Empty };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var aviso = Theme.Rotulo("Hashes gerados com o rcheevos (RetroAchievements). Software livre sob GPL-3.0.", 8.5f, FontStyle.Regular, Theme.Cinza);
        aviso.Margin = Padding.Empty;
        t.Controls.Add(aviso, 0, 0);
        t.Controls.Add(link, 1, 0);
        return t;
    }

    // ------------------------------------------------------------------ eventos

    private void ConfigurarEventos()
    {
        _btnArquivos.Click += async (_, _) =>
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Selecione uma ou mais ISOs / ROMs",
                Multiselect = true,
                Filter = "ROMs e ISOs|" + string.Join(';', Consoles.Extensoes.Select(e => "*" + e)) + "|Todos os arquivos|*.*",
                InitialDirectory = PastaInicial(),
            };
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                _cfg.UltimaPasta = Path.GetDirectoryName(ofd.FileNames[0]) ?? "";
                await ProcessarEntradas(ofd.FileNames);
            }
        };

        _btnPasta.Click += async (_, _) =>
        {
            using var fbd = new FolderBrowserDialog
            {
                Description = "Selecione a pasta com suas ISOs ou ROMs",
                UseDescriptionForTitle = true,
                InitialDirectory = PastaInicial(),
            };
            if (fbd.ShowDialog(this) == DialogResult.OK)
            {
                _cfg.UltimaPasta = fbd.SelectedPath;
                await ProcessarEntradas(new[] { fbd.SelectedPath });
            }
        };

        _btnCsv.Click += async (_, _) =>
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Selecione o relatório CSV gerado offline",
                Filter = "Relatório CSV (*.csv)|*.csv|Todos os arquivos|*.*",
                InitialDirectory = PastaInicial(),
            };
            if (ofd.ShowDialog(this) == DialogResult.OK)
                await ValidarCsv(ofd.FileName);
        };

        _btnCancelar.Click += (_, _) =>
        {
            _cts?.Cancel();
            DefinirStatus("Cancelando...", Theme.Alerta);
        };

        _btnCopiar.Click += (_, _) => CopiarHash();
        _btnPagina.Click += (_, _) => AbrirPagina();
        _btnLocal.Click += (_, _) => MostrarArquivo();
        _btnExportar.Click += (_, _) => Exportar();
        _btnLimpar.Click += (_, _) => Limpar();
        _timerCopiado.Tick += (_, _) => { _timerCopiado.Stop(); _btnCopiar.Text = "Copiar hash"; };

        _grid.SelectionChanged += (_, _) => AtualizarBotoes();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) AbrirPagina(); };

        _cmbFiltro.SelectedIndexChanged += (_, _) => AplicarFiltro();
        _txtBusca.TextChanged += (_, _) => AplicarFiltro();

        DragEnter += (_, e) =>
        {
            if (_cts == null && e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
                e.Effect = DragDropEffects.Copy;
        };
        DragDrop += async (_, e) =>
        {
            if (_cts != null || e.Data?.GetData(DataFormats.FileDrop) is not string[] caminhos || caminhos.Length == 0)
                return;
            if (caminhos.Length == 1 && Path.GetExtension(caminhos[0]).Equals(".csv", StringComparison.OrdinalIgnoreCase))
                await ValidarCsv(caminhos[0]);
            else
                await ProcessarEntradas(caminhos);
        };

        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.C && _grid.Focused) { CopiarHash(); e.Handled = true; }
            if (e.KeyCode == Keys.Escape && _cts != null) _cts.Cancel();
        };

        FormClosing += (_, _) =>
        {
            _cts?.Cancel();
            SalvarConfiguracoes();
            _cache.Salvar();
        };
    }

    private void AplicarConfiguracoes()
    {
        int idx = Consoles.Lista.ToList().FindIndex(c => c.Id == _cfg.ConsoleId);
        _cmbConsole.SelectedIndex = idx < 0 ? 0 : idx;
        _chkSubpastas.Checked = _cfg.IncluirSubpastas;
        _chkOffline.Checked = _cfg.ModoOffline;
    }

    private void SalvarConfiguracoes()
    {
        _cfg.ConsoleId = (_cmbConsole.SelectedItem as ConsoleInfo)?.Id ?? 0;
        _cfg.IncluirSubpastas = _chkSubpastas.Checked;
        _cfg.ModoOffline = _chkOffline.Checked;
        _cfg.Salvar();
    }

    private string PastaInicial() =>
        Directory.Exists(_cfg.UltimaPasta) ? _cfg.UltimaPasta : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    // ------------------------------------------------------------------ processamento

    private async Task ProcessarEntradas(string[] entradas)
    {
        if (_cts != null)
            return;

        string? erroDll = NativeHasher.VerificarBiblioteca();
        if (erroDll != null)
        {
            DefinirStatus("ERRO: " + erroDll, Theme.Perigo);
            return;
        }

        SalvarConfiguracoes();
        int consoleId = _cfg.ConsoleId;
        bool offline = _cfg.ModoOffline;

        IniciarTrabalho();
        try
        {
            DefinirStatus("Procurando ROMs e ISOs...", Theme.Turquesa);
            _progresso.Style = ProgressBarStyle.Marquee;
            var arquivos = await Task.Run(() => RomScanner.Coletar(entradas, _cfg.IncluirSubpastas, _cts!.Token));
            _progresso.Style = ProgressBarStyle.Continuous;

            if (arquivos.Count == 0)
            {
                DefinirStatus("Nenhuma ROM ou ISO suportada foi encontrada.", Theme.Alerta);
                return;
            }

            var itens = arquivos.Select(a => new RomResult { Caminho = a, Arquivo = Path.GetFileName(a), ConsoleId = consoleId }).ToList();
            CarregarItens(itens);

            await _validador.ProcessarArquivosAsync(itens, consoleId, offline, _cfg, _cts!.Token);
            Resumo(offline ? "Extração offline concluída" : "Concluído", offline);
        }
        catch (OperationCanceledException)
        {
            Resumo("Cancelado pelo usuário", _cfg.ModoOffline, cancelado: true);
        }
        catch (Exception ex)
        {
            DefinirStatus("ERRO: " + ex.Message, Theme.Perigo);
        }
        finally
        {
            _progresso.Style = ProgressBarStyle.Continuous;
            FinalizarTrabalho();
        }
    }

    private async Task ValidarCsv(string caminho)
    {
        if (_cts != null)
            return;

        List<RomResult> itens;
        try
        {
            itens = CsvReport.Importar(caminho);
        }
        catch (Exception ex)
        {
            DefinirStatus("ERRO ao ler o CSV: " + ex.Message, Theme.Perigo);
            return;
        }

        if (itens.Count == 0)
        {
            DefinirStatus("Nenhum registro com hash foi encontrado no CSV.", Theme.Alerta);
            return;
        }

        IniciarTrabalho();
        try
        {
            CarregarItens(itens);
            DefinirStatus($"Consultando {itens.Count} hashes do CSV no RetroAchievements...", Theme.Turquesa);
            await _validador.RevalidarAsync(itens, _cfg, _cts!.Token);
            Resumo("CSV validado", false);
        }
        catch (OperationCanceledException)
        {
            Resumo("Validação do CSV cancelada", false, cancelado: true);
        }
        finally
        {
            FinalizarTrabalho();
        }
    }

    private async Task RevalidarSelecionados()
    {
        if (_cts != null)
            return;
        var sel = Selecionados().Where(r => r.TemHashValido).ToList();
        if (sel.Count == 0)
            return;

        IniciarTrabalho(limpar: false);
        _total = sel.Count;
        _concluidos = 0;
        _progresso.Maximum = _total;
        try
        {
            await _validador.RevalidarAsync(sel, _cfg, _cts!.Token);
            Resumo("Consulta concluída", false);
        }
        catch (OperationCanceledException)
        {
            Resumo("Consulta cancelada", false, cancelado: true);
        }
        finally
        {
            FinalizarTrabalho();
        }
    }

    private void IniciarTrabalho(bool limpar = true)
    {
        _cts = new CancellationTokenSource();
        if (limpar)
        {
            _grid.Rows.Clear();
            _linhas.Clear();
            _itens.Clear();
            _progresso.Value = 0;
        }
        DefinirOcupado(true);
    }

    private void FinalizarTrabalho()
    {
        _cts?.Dispose();
        _cts = null;
        DefinirOcupado(false);
        AtualizarBotoes();
        AtualizarContagem();
    }

    private void CarregarItens(List<RomResult> itens)
    {
        _grid.SuspendLayout();
        foreach (var r in itens)
        {
            _itens.Add(r);
            int i = _grid.Rows.Add();
            var linha = _grid.Rows[i];
            linha.Tag = r;
            _linhas[r] = linha;
            PreencherLinha(linha, r);
        }
        _grid.ResumeLayout();

        _total = itens.Count;
        _concluidos = 0;
        _progresso.Minimum = 0;
        _progresso.Maximum = Math.Max(1, _total);
        _progresso.Value = 0;
        AtualizarContagem();
    }

    private void AtualizarLinha(RomResult r)
    {
        if (!_linhas.TryGetValue(r, out var linha))
            return;
        PreencherLinha(linha, r);
        if (r.Status == StatusRom.Processando)
            DefinirStatus($"[{_concluidos + 1} / {_total}] {r.Arquivo}", Theme.Turquesa);
    }

    private void PreencherLinha(DataGridViewRow linha, RomResult r)
    {
        linha.Cells["Status"].Value = r.StatusTexto;
        linha.Cells["Arquivo"].Value = r.Arquivo;
        linha.Cells["Console"].Value = Consoles.NomeCurto(r.ConsoleId);
        linha.Cells["GameId"].Value = r.GameId > 0 ? r.GameId.ToString() : "-";
        linha.Cells["Titulo"].Value = r.Titulo;
        linha.Cells["Conquistas"].Value = r.Conquistas >= 0 ? r.Conquistas.ToString() : "-";
        linha.Cells["Icone"].Value = _icones.Obter(r.Icone);
        linha.Cells["Conquistas"].ToolTipText = r.Conquistas < 0 && r.GameId > 0
            ? "Configure a chave da Web API para ver as conquistas e o ícone" : "";
        linha.Cells["Hash"].Value = r.TemHashValido ? r.Hash : "-";

        linha.Cells["Status"].Style.ForeColor = Theme.CorStatus(r.Status);
        linha.Cells["Status"].ToolTipText = string.IsNullOrEmpty(r.Detalhe) ? r.StatusTexto : r.Detalhe;
        linha.Cells["Arquivo"].ToolTipText = string.IsNullOrEmpty(r.Caminho) ? r.Arquivo : r.Caminho;
        linha.Cells["Console"].ToolTipText = Consoles.NomeCompleto(r.ConsoleId);
        linha.Cells["Hash"].ToolTipText = r.Hashes.Count > 1 ? r.Detalhe : "";
        linha.Visible = PassaFiltro(r);
    }

    private void ItemConcluido()
    {
        _concluidos++;
        if (_concluidos <= _progresso.Maximum)
            _progresso.Value = _concluidos;
        if (_concluidos % 25 == 0)
            AtualizarContagem();
    }

    private void Resumo(string prefixo, bool offline, bool cancelado = false)
    {
        if (cancelado)
        {
            foreach (var r in _itens.Where(i => i.Status is StatusRom.NaFila or StatusRom.Processando))
            {
                r.Status = StatusRom.Erro;
                r.StatusOriginal = "CANCELADO";
                AtualizarLinha(r);
            }
        }

        int ok = _itens.Count(i => i.Status == StatusRom.Compativel);
        int inc = _itens.Count(i => i.Status == StatusRom.Incompativel);
        int hashOff = _itens.Count(i => i.Status == StatusRom.HashOffline);
        int err = _itens.Count(i => i.Status is StatusRom.Erro or StatusRom.SemRede);

        string texto = offline
            ? $"{prefixo}! Hashes prontos: {hashOff} | Erros: {err}. Use \"Exportar relatório\" e valide o CSV numa máquina com internet."
            : $"{prefixo}! Total: {_itens.Count} | Compatíveis: {ok} | Incompatíveis: {inc} | Erros/sem rede: {err}";
        DefinirStatus(texto, cancelado ? Theme.Alerta : offline ? Theme.Info : Theme.Sucesso);

        if (_grid.Rows.Count > 0 && _grid.SelectedRows.Count == 0)
        {
            var primeira = _grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(l => l.Visible);
            if (primeira != null)
                primeira.Selected = true;
        }
    }

    // ------------------------------------------------------------------ filtro

    private bool PassaFiltro(RomResult r)
    {
        bool porStatus = _cmbFiltro.SelectedIndex switch
        {
            1 => r.Status == StatusRom.Compativel,
            2 => r.Status == StatusRom.Incompativel,
            3 => r.Status is StatusRom.Erro or StatusRom.SemRede,
            4 => r.Status == StatusRom.HashOffline,
            _ => true,
        };
        if (!porStatus)
            return false;

        string q = _txtBusca.Text.Trim();
        return q.Length == 0
               || r.Arquivo.Contains(q, StringComparison.OrdinalIgnoreCase)
               || r.Hash.Contains(q, StringComparison.OrdinalIgnoreCase)
               || r.Titulo.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private void AplicarFiltro()
    {
        _grid.CurrentCell = null;
        foreach (DataGridViewRow l in _grid.Rows)
            if (l.Tag is RomResult r)
                l.Visible = PassaFiltro(r);
        AtualizarContagem();
    }

    private void AtualizarContagem()
    {
        int visiveis = _grid.Rows.Cast<DataGridViewRow>().Count(l => l.Visible);
        _lblContagem.Text = _itens.Count == 0 ? "" : $"{visiveis} de {_itens.Count} itens";
    }

    // ------------------------------------------------------------------ ações

    private IEnumerable<RomResult> Selecionados() =>
        _grid.SelectedRows.Cast<DataGridViewRow>().OrderBy(l => l.Index).Select(l => l.Tag).OfType<RomResult>();

    private RomResult? Atual => Selecionados().FirstOrDefault();

    private void CopiarHash()
    {
        var hashes = Selecionados().Where(r => r.TemHashValido).Select(r => r.Hash).ToList();
        if (hashes.Count == 0)
            return;
        try
        {
            Clipboard.SetText(string.Join(Environment.NewLine, hashes));
            _btnCopiar.Text = hashes.Count > 1 ? $"{hashes.Count} copiados!" : "Copiado!";
            _timerCopiado.Stop();
            _timerCopiado.Start();
        }
        catch (Exception ex)
        {
            DefinirStatus("Não foi possível copiar: " + ex.Message, Theme.Alerta);
        }
    }

    private void CopiarLinhas()
    {
        var linhas = Selecionados().Select(r => string.Join('\t', r.StatusTexto, r.Arquivo, Consoles.NomeCurto(r.ConsoleId),
            r.GameId > 0 ? r.GameId.ToString() : "-", r.Titulo, r.TemHashValido ? r.Hash : "-")).ToList();
        if (linhas.Count > 0)
            Clipboard.SetText(string.Join(Environment.NewLine, linhas));
    }

    /// <summary>Usa o catálogo da Biblioteca (se já foi baixado) para não consultar a internet.</summary>
    private InfoJogoRa? InfoDoCatalogo(int gameId)
    {
        if (_catalogo == null)
        {
            string arquivo = AppPaths.Arquivo("biblioteca.db");
            if (!File.Exists(arquivo))
                return null;
            lock (_lockCatalogo)
                _catalogo ??= new BancoDados(arquivo);
        }
        var j = _catalogo.Jogo(gameId);
        return j == null ? null : new InfoJogoRa(j.Titulo, j.Conquistas, j.Icone);
    }

    private void AbrirPagina()
    {
        if (Atual is { GameId: > 0 } r)
            AbrirUrl(r.PaginaRa);
    }

    private void MostrarArquivo()
    {
        if (Atual is { } r && File.Exists(r.Caminho))
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{r.Caminho}\"") { UseShellExecute = true });
    }

    private void Exportar()
    {
        if (_itens.Count == 0)
            return;

        var visiveis = _grid.Rows.Cast<DataGridViewRow>().Where(l => l.Visible).Select(l => l.Tag).OfType<RomResult>().ToList();
        bool soVisiveis = visiveis.Count < _itens.Count;

        using var sfd = new SaveFileDialog
        {
            Title = soVisiveis ? "Salvar relatório (somente itens filtrados)" : "Salvar relatório de validação",
            Filter = "Relatório CSV (*.csv)|*.csv",
            FileName = $"Validacao_RetroAchievements_{DateTime.Now:yyyy-MM-dd_HHmm}.csv",
            InitialDirectory = PastaInicial(),
        };
        if (sfd.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            CsvReport.Exportar(sfd.FileName, soVisiveis ? visiveis : _itens);
            DefinirStatus("Relatório salvo em: " + sfd.FileName, Theme.Sucesso);
        }
        catch (Exception ex)
        {
            DefinirStatus("ERRO ao salvar: " + ex.Message, Theme.Perigo);
        }
    }

    private void Limpar()
    {
        _grid.Rows.Clear();
        _linhas.Clear();
        _itens.Clear();
        _progresso.Value = 0;
        _txtBusca.Text = "";
        AtualizarBotoes();
        AtualizarContagem();
        DefinirStatus("Lista limpa. Pronto para uma nova verificação.", Theme.Cinza);
    }

    private void AbrirConfiguracoes()
    {
        using var f = new SettingsForm(_cfg, _cache);
        if (f.ShowDialog(this) == DialogResult.OK)
            _cfg.Salvar();
    }

    private void DefinirOcupado(bool ocupado)
    {
        foreach (var c in new Control[] { _btnArquivos, _btnPasta, _btnCsv, _cmbConsole, _chkSubpastas, _chkOffline, _btnLimpar, _btnExportar })
            c.Enabled = !ocupado;
        _btnCancelar.Enabled = ocupado;
        UseWaitCursor = false;
    }

    private void AtualizarBotoes()
    {
        var r = Atual;
        bool livre = _cts == null;
        _btnCopiar.Enabled = Selecionados().Any(x => x.TemHashValido);
        _btnPagina.Enabled = r is { GameId: > 0 };
        _btnLocal.Enabled = r != null && !string.IsNullOrEmpty(r.Caminho);
        _btnExportar.Enabled = livre && _itens.Count > 0;
        _btnCancelar.Enabled = !livre;
    }

    private void DefinirStatus(string texto, Color cor)
    {
        _lblStatus.Text = texto;
        _lblStatus.ForeColor = cor;
    }

    private void NaUi(Action a)
    {
        if (IsDisposed || !IsHandleCreated)
            return;
        try { BeginInvoke(a); }
        catch (InvalidOperationException) { }
    }

    private static void AbrirUrl(string? url)
    {
        if (string.IsNullOrEmpty(url))
            return;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { /* sem navegador padrão */ }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _ra.Dispose();
            _icones.Dispose();
            _catalogo?.Dispose();
            _timerCopiado.Dispose();
            _cts?.Dispose();
        }
        base.Dispose(disposing);
    }
}
