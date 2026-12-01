/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module UI: Biblioteca (varredura do Batocera, catálogo do RA e relatórios)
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
using System.Text;
using ValidadorRA.Core;
using ValidadorRA.Core.Biblioteca;

namespace ValidadorRA.UI;

public sealed class BibliotecaForm : Form
{
    private readonly Settings _cfg;
    private readonly string _versao;
    private readonly BancoDados _db;
    private readonly BibliotecaService _servico;
    private readonly IconesUi _icones;
    private readonly Dictionary<int, string> _iconePorJogo = new();

    private List<ArquivoRegistro> _itens = new();
    private CancellationTokenSource? _cts;
    private Situacao? _filtro;
    private bool _filtroOutros;
    private int _detalheSeq;

    private readonly TextBox _txtRaiz = new();
    private readonly Button _btnEscolher = Theme.Botao("Escolher...");
    private readonly Button _btnVarrer = Theme.Botao("Varrer biblioteca", primario: true);
    private readonly Button _btnCatalogo = Theme.Botao("Atualizar catálogo agora");
    private readonly Button _btnCancelar = Theme.Botao("Cancelar", cor: Color.FromArgb(127, 29, 29));
    private readonly Label _lblStatus = Theme.Rotulo("", 9.5f, FontStyle.Bold, Theme.Cinza);
    private readonly Label _lblCatalogo = Theme.Rotulo("", 8.5f, FontStyle.Regular, Theme.Cinza);
    private readonly ProgressBar _progresso = new();
    private readonly FlowLayoutPanel _cards = new();
    private readonly TextBox _txtBusca = new();
    private readonly DataGridView _grid = new();
    private readonly TextBox _detalhe = new();
    private readonly Button _btnHtml = Theme.Botao("Exportar relatório (HTML)", primario: true);
    private readonly Button _btnCsv = Theme.Botao("Exportar CSV");
    private readonly Button _btnMudancas = Theme.Botao("Mudanças recentes");
    private readonly Button _btnPagina = Theme.Botao("Abrir página do jogo");
    private readonly Button _btnLocal = Theme.Botao("Mostrar arquivo");

    public BibliotecaForm(Settings cfg, HashService hasher, RetroAchievementsClient ra, string versao)
    {
        _cfg = cfg;
        _versao = versao;
        _db = BancoDados.AbrirPadrao();
        _servico = new BibliotecaService(_db, hasher, ra);
        _icones = new IconesUi(new IconeService(ra), this);
        _icones.Carregado += _ => _grid.InvalidateColumn(0);

        Text = "Biblioteca · Validador RA";
        Icon = Theme.IconeApp();
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1180, 780);
        MinimumSize = new Size(900, 600);
        BackColor = Theme.Grafite;
        ForeColor = Theme.BrancoSuave;
        Font = Theme.Texto();

        MontarLayout();
        ConfigurarEventos();

        _txtRaiz.Text = string.IsNullOrEmpty(cfg.BibliotecaRaiz) ? @"\\BATOCERA\share\roms" : cfg.BibliotecaRaiz;
        AtualizarTextoCatalogo();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.BarraEscura(this);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        CarregarDoBanco();
    }

    // ------------------------------------------------------------------ layout

    private void MontarLayout()
    {
        var raiz = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(20, 14, 20, 12) };
        for (int i = 0; i < 7; i++)
            raiz.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        raiz.RowStyles[5] = new RowStyle(SizeType.Percent, 100);

        // título
        var titulos = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, 10) };
        titulos.Controls.Add(new Label { Text = "Biblioteca", AutoSize = true, Font = Theme.Titulo(18f), ForeColor = Theme.BrancoSuave, Margin = Padding.Empty });
        var sub = Theme.Rotulo("SUA COLEÇÃO DO BATOCERA × CATÁLOGO DO RETROACHIEVEMENTS", 8.5f, FontStyle.Bold, Theme.Turquesa);
        sub.Font = Theme.Mono(8.5f, FontStyle.Bold);
        titulos.Controls.Add(sub);
        raiz.Controls.Add(titulos);

        // pasta raiz
        var linhaPasta = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 5, Margin = new Padding(0, 0, 0, 4) };
        linhaPasta.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        linhaPasta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 3; i++)
            linhaPasta.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var lbl = Theme.Rotulo("Pasta de ROMs:", 9.5f, FontStyle.Bold);
        lbl.Anchor = AnchorStyles.Left;
        lbl.Margin = new Padding(0, 0, 8, 0);
        _txtRaiz.Dock = DockStyle.Fill;
        _txtRaiz.BorderStyle = BorderStyle.FixedSingle;
        _txtRaiz.BackColor = Theme.Superficie2;
        _txtRaiz.ForeColor = Theme.BrancoSuave;
        _txtRaiz.Font = Theme.Texto(10f);
        _txtRaiz.Margin = new Padding(0, 3, 8, 0);
        linhaPasta.Controls.Add(lbl, 0, 0);
        linhaPasta.Controls.Add(_txtRaiz, 1, 0);
        linhaPasta.Controls.Add(_btnEscolher, 2, 0);
        linhaPasta.Controls.Add(_btnVarrer, 3, 0);
        linhaPasta.Controls.Add(_btnCancelar, 4, 0);
        _btnCancelar.Margin = Padding.Empty;
        _btnCancelar.Enabled = false;
        raiz.Controls.Add(linhaPasta);

        var linhaCat = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
        _lblCatalogo.Margin = new Padding(0, 6, 12, 0);
        _btnCatalogo.Font = Theme.Texto(8.5f);
        _btnCatalogo.Padding = new Padding(8, 2, 8, 2);
        linhaCat.Controls.Add(_lblCatalogo);
        linhaCat.Controls.Add(_btnCatalogo);
        raiz.Controls.Add(linhaCat);

        // status
        var status = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, Margin = new Padding(0, 0, 0, 8) };
        _lblStatus.AutoSize = false;
        _lblStatus.AutoEllipsis = true;
        _lblStatus.Dock = DockStyle.Fill;
        _lblStatus.Height = 22;
        _progresso.Dock = DockStyle.Fill;
        _progresso.Height = 10;
        status.Controls.Add(_lblStatus, 0, 0);
        status.Controls.Add(_progresso, 0, 1);
        raiz.Controls.Add(status);

        // cartões de resumo + busca
        var linhaFiltro = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 0, 0, 8) };
        linhaFiltro.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        linhaFiltro.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));
        _cards.AutoSize = true;
        _cards.WrapContents = true;
        _cards.Dock = DockStyle.Fill;
        _cards.Margin = Padding.Empty;
        _txtBusca.PlaceholderText = "Buscar arquivo, jogo ou hash...";
        _txtBusca.BorderStyle = BorderStyle.FixedSingle;
        _txtBusca.BackColor = Theme.Superficie2;
        _txtBusca.ForeColor = Theme.BrancoSuave;
        _txtBusca.Dock = DockStyle.Fill;
        _txtBusca.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        linhaFiltro.Controls.Add(_cards, 0, 0);
        linhaFiltro.Controls.Add(_txtBusca, 1, 0);
        raiz.Controls.Add(linhaFiltro);

        // grade + detalhes
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            BackColor = Theme.Grafite,
            SplitterWidth = 6,
            Margin = new Padding(0, 0, 0, 10),
        };
        MontarGrade();
        split.Panel1.Controls.Add(_grid);
        _detalhe.Multiline = true;
        _detalhe.ReadOnly = true;
        _detalhe.ScrollBars = ScrollBars.Vertical;
        _detalhe.Dock = DockStyle.Fill;
        _detalhe.BorderStyle = BorderStyle.None;
        _detalhe.BackColor = Theme.Superficie2;
        _detalhe.ForeColor = Theme.BrancoSuave;
        _detalhe.Font = Theme.Mono(9f);
        _detalhe.Text = "Selecione um arquivo para ver os detalhes.";
        split.Panel2.Controls.Add(_detalhe);
        split.Panel2.Padding = new Padding(0, 4, 0, 0);
        raiz.Controls.Add(split);
        split.SplitterDistance = 380;

        // ações
        var acoes = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = Padding.Empty };
        acoes.Controls.AddRange(new Control[] { _btnHtml, _btnCsv, _btnMudancas, _btnPagina, _btnLocal });
        raiz.Controls.Add(acoes);

        Controls.Add(raiz);
        MontarCartoes(new Dictionary<Situacao, int>());
    }

    private void MontarGrade()
    {
        var g = _grid;
        g.Dock = DockStyle.Fill;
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
        g.MultiSelect = false;
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        g.EnableHeadersVisualStyles = false;
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.ColumnHeadersHeight = 32;
        g.RowTemplate.Height = 26;
        g.ColumnHeadersDefaultCellStyle.BackColor = Theme.Grafite;
        g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Cinza;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Grafite;
        g.ColumnHeadersDefaultCellStyle.Font = Theme.Mono(8.5f, FontStyle.Bold);
        g.DefaultCellStyle.BackColor = Theme.Superficie;
        g.DefaultCellStyle.ForeColor = Theme.BrancoSuave;
        g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(0, 74, 70);
        g.DefaultCellStyle.SelectionForeColor = Theme.BrancoSuave;
        g.AlternatingRowsDefaultCellStyle.BackColor = Theme.Superficie2;
        typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(g, true);

        // modo virtual: aguenta dezenas de milhares de ROMs sem travar
        g.VirtualMode = true;
        var colIcone = new DataGridViewImageColumn
        {
            Name = "Icone", HeaderText = "", Width = IconesUi.Tamanho + 10, AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            SortMode = DataGridViewColumnSortMode.NotSortable, Resizable = DataGridViewTriState.False,
        };
        colIcone.DefaultCellStyle.NullValue = null;
        colIcone.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        g.Columns.Add(colIcone);
        Coluna("Situacao", "SITUAÇÃO", 15, Theme.Texto(9f, FontStyle.Bold));
        Coluna("Console", "CONSOLE", 7, null);
        Coluna("Arquivo", "ARQUIVO", 34, null);
        Coluna("Jogo", "JOGO NO RA", 24, null);
        Coluna("Conquistas", "CONQ.", 6, null);
        Coluna("Hash", "HASH", 20, Theme.Mono(8.5f));
    }

    private void Coluna(string nome, string titulo, float peso, Font? fonte)
    {
        var c = new DataGridViewTextBoxColumn { Name = nome, HeaderText = titulo, FillWeight = peso, SortMode = DataGridViewColumnSortMode.NotSortable };
        if (fonte != null)
            c.DefaultCellStyle.Font = fonte;
        _grid.Columns.Add(c);
    }

    private static Color CorSituacao(Situacao s) => s switch
    {
        Situacao.Correto => Theme.Sucesso,
        Situacao.HashErrado => Theme.Alerta,
        Situacao.SemConquistas => Theme.Info,
        Situacao.NaoExiste => Theme.Perigo,
        _ => Theme.Cinza,
    };

    private void MontarCartoes(Dictionary<Situacao, int> contagem)
    {
        _cards.SuspendLayout();
        _cards.Controls.Clear();
        int total = contagem.Values.Sum();
        int outros = contagem.Where(k => k.Key is Situacao.Erro or Situacao.PastaDesconhecida or Situacao.Pendente).Sum(k => k.Value);

        _cards.Controls.Add(Cartao($"Todos  {total}", Theme.Turquesa, _filtro == null && !_filtroOutros, () => { _filtro = null; _filtroOutros = false; }));
        foreach (var s in new[] { Situacao.Correto, Situacao.HashErrado, Situacao.SemConquistas, Situacao.NaoExiste })
        {
            var sit = s;
            contagem.TryGetValue(s, out int n);
            _cards.Controls.Add(Cartao($"{BibliotecaService.Rotulo(s)}  {n}", CorSituacao(s), _filtro == s, () => { _filtro = sit; _filtroOutros = false; }));
        }
        if (outros > 0)
            _cards.Controls.Add(Cartao($"OUTROS  {outros}", Theme.Cinza, _filtroOutros, () => { _filtro = null; _filtroOutros = true; }));
        _cards.ResumeLayout();
    }

    private Button Cartao(string texto, Color cor, bool ativo, Action aoClicar)
    {
        var b = Theme.Botao(texto);
        b.Font = Theme.Texto(9f, FontStyle.Bold);
        b.ForeColor = cor;
        b.FlatAppearance.BorderColor = ativo ? cor : Theme.Borda;
        b.FlatAppearance.BorderSize = ativo ? 2 : 1;
        b.Margin = new Padding(0, 0, 8, 4);
        b.Click += (_, _) =>
        {
            aoClicar();
            AplicarFiltro();
        };
        return b;
    }

    // ------------------------------------------------------------------ eventos

    private List<ArquivoRegistro> _visiveis = new();

    private void ConfigurarEventos()
    {
        _btnEscolher.Click += (_, _) =>
        {
            using var fbd = new FolderBrowserDialog
            {
                Description = "Escolha a pasta de ROMs (ex.: \\\\BATOCERA\\share\\roms)",
                UseDescriptionForTitle = true,
                InitialDirectory = Directory.Exists(_txtRaiz.Text) ? _txtRaiz.Text : "",
            };
            if (fbd.ShowDialog(this) == DialogResult.OK)
            {
                _txtRaiz.Text = fbd.SelectedPath;
                CarregarDoBanco();
            }
        };
        _btnVarrer.Click += async (_, _) => await Varrer(forcarCatalogo: false);
        _btnCatalogo.Click += async (_, _) => await Varrer(forcarCatalogo: true);
        _btnCancelar.Click += (_, _) => _cts?.Cancel();
        _txtBusca.TextChanged += (_, _) => AplicarFiltro();

        _grid.CellValueNeeded += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _visiveis.Count)
                return;
            var a = _visiveis[e.RowIndex];
            e.Value = _grid.Columns[e.ColumnIndex].Name switch
            {
                "Icone" => _icones.Obter(IconeDoJogo(a.GameId > 0 ? a.GameId : a.SugestaoGameId)),
                "Situacao" => BibliotecaService.Rotulo(a.Situacao),
                "Console" => Consoles.NomeCurto(a.ConsoleId),
                "Arquivo" => a.Arquivo,
                "Jogo" => a.GameId > 0 ? a.Titulo : a.SugestaoGameId > 0 ? a.SugestaoTitulo + "  (pelo nome)" : "-",
                "Conquistas" => a.Conquistas > 0 ? a.Conquistas.ToString() : "-",
                "Hash" => string.IsNullOrEmpty(a.Hash) ? "-" : a.Hash,
                _ => (object)"",
            };
        };
        _grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.RowIndex < _visiveis.Count && _grid.Columns[e.ColumnIndex].Name == "Situacao" && e.CellStyle != null)
                e.CellStyle.ForeColor = CorSituacao(_visiveis[e.RowIndex].Situacao);
        };
        _grid.SelectionChanged += async (_, _) => await MostrarDetalhe();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) AbrirPagina(); };

        _btnHtml.Click += async (_, _) => await Exportar(html: true);
        _btnCsv.Click += async (_, _) => await Exportar(html: false);
        _btnMudancas.Click += (_, _) => MostrarMudancas();
        _btnPagina.Click += (_, _) => AbrirPagina();
        _btnLocal.Click += (_, _) =>
        {
            if (Selecionado is { } a && File.Exists(a.Caminho))
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{a.Caminho}\"") { UseShellExecute = true });
        };

        FormClosing += (_, e) =>
        {
            _cts?.Cancel();
            _cfg.BibliotecaRaiz = _txtRaiz.Text.Trim();
            _cfg.Salvar();
        };
    }

    private ArquivoRegistro? Selecionado =>
        _grid.SelectedRows.Count > 0 && _grid.SelectedRows[0].Index < _visiveis.Count ? _visiveis[_grid.SelectedRows[0].Index] : null;

    // ------------------------------------------------------------------ ações

    private void CarregarDoBanco()
    {
        string raiz = _txtRaiz.Text.Trim();
        if (raiz.Length == 0)
            return;
        try
        {
            _iconePorJogo.Clear();
            _itens = _db.ArquivosSob(raiz).Values.ToList();
        }
        catch (Exception ex)
        {
            DefinirStatus("Não foi possível ler o banco: " + ex.Message, Theme.Perigo);
            return;
        }

        if (_itens.Count == 0)
            DefinirStatus("Nenhuma varredura desta pasta ainda. Clique em \"Varrer biblioteca\".", Theme.Cinza);
        else
            DefinirStatus($"{_itens.Count} arquivos da última varredura (verificados em {_itens.Max(i => i.VerificadoEm).ToLocalTime():dd/MM/yyyy HH:mm}).", Theme.Cinza);
        AplicarFiltro();
    }

    private async Task Varrer(bool forcarCatalogo)
    {
        if (_cts != null)
            return;

        string raiz = _txtRaiz.Text.Trim();
        if (!Directory.Exists(raiz))
        {
            DefinirStatus("Pasta não encontrada. Para o Batocera na rede, use algo como \\\\BATOCERA\\share\\roms.", Theme.Perigo);
            _txtRaiz.Focus();
            return;
        }
        if (string.IsNullOrWhiteSpace(_cfg.LerChaveApi()))
        {
            var r = MessageBox.Show(this,
                "A Biblioteca usa o catálogo do RetroAchievements, que exige a chave da Web API da sua conta (é grátis).\n\n" +
                "Deseja configurar a chave agora?", "Validador RA", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (r == DialogResult.Yes)
            {
                using var f = new SettingsForm(_cfg, CacheStore.Carregar());
                if (f.ShowDialog(this) == DialogResult.OK)
                    _cfg.Salvar();
            }
            if (string.IsNullOrWhiteSpace(_cfg.LerChaveApi()))
                return;
        }

        _cfg.BibliotecaRaiz = raiz;
        _cfg.Salvar();
        _cts = new CancellationTokenSource();
        Ocupado(true);
        var progresso = new Progress<ProgressoBiblioteca>(p =>
        {
            if (p.Total > 0)
            {
                _progresso.Style = ProgressBarStyle.Continuous;
                _progresso.Maximum = p.Total;
                _progresso.Value = Math.Min(p.Atual, p.Total);
                DefinirStatus($"{p.Fase} [{p.Atual}/{p.Total}]: {p.Item}", Theme.Turquesa);
            }
            else
            {
                _progresso.Style = ProgressBarStyle.Marquee;
                DefinirStatus($"{p.Fase}...", Theme.Turquesa);
            }
        });

        try
        {
            var resumo = await _servico.VarrerAsync(raiz, _cfg, forcarCatalogo, progresso, _cts.Token);
            _iconePorJogo.Clear();
            _itens = _db.ArquivosSob(raiz).Values.ToList();
            AplicarFiltro();
            AtualizarTextoCatalogo();
            MostrarResumo(resumo);
        }
        catch (OperationCanceledException)
        {
            DefinirStatus("Varredura cancelada. O que já foi verificado ficou salvo.", Theme.Alerta);
            CarregarDoBanco();
        }
        catch (Exception ex)
        {
            DefinirStatus("ERRO: " + ex.Message, Theme.Perigo);
        }
        finally
        {
            _progresso.Style = ProgressBarStyle.Continuous;
            _cts.Dispose();
            _cts = null;
            Ocupado(false);
        }
    }

    private void MostrarResumo(ResumoVarredura r)
    {
        r.Contagem.TryGetValue(Situacao.Correto, out int ok);
        r.Contagem.TryGetValue(Situacao.HashErrado, out int errado);
        r.Contagem.TryGetValue(Situacao.SemConquistas, out int sem);
        r.Contagem.TryGetValue(Situacao.NaoExiste, out int nao);
        string texto = $"Pronto! {r.Total} arquivos | Corretos: {ok} | Hash errado: {errado} | Sem conquistas: {sem} | Não existem: {nao}" +
                       $" | {r.Calculados} calculados, {r.Reaproveitados} sem mudança";
        if (r.Mudancas.Count > 0)
            texto += $" | {r.Mudancas.Count} mudança(s)";
        DefinirStatus(texto, r.Avisos.Count > 0 ? Theme.Alerta : Theme.Sucesso);

        var extra = new StringBuilder();
        if (r.GanharamConquistas.Count > 0)
        {
            extra.AppendLine("Jogos que ganharam conquistas desde o último catálogo:");
            foreach (var j in r.GanharamConquistas.Take(30))
                extra.AppendLine($"  • {j.Titulo} ({Consoles.NomeCurto(j.ConsoleId)}) — {j.Conquistas} conquistas");
            extra.AppendLine();
        }
        if (r.Avisos.Count > 0)
        {
            extra.AppendLine("Avisos:");
            foreach (var a in r.Avisos)
                extra.AppendLine("  • " + a);
        }
        if (extra.Length > 0)
            MessageBox.Show(this, extra.ToString(), "Resumo da varredura", MessageBoxButtons.OK,
                r.Avisos.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
    }

    private void AplicarFiltro()
    {
        string q = _txtBusca.Text.Trim();
        _visiveis = _itens
            .Where(a => _filtroOutros ? a.Situacao is Situacao.Erro or Situacao.PastaDesconhecida or Situacao.Pendente
                                      : _filtro == null || a.Situacao == _filtro)
            .Where(a => q.Length == 0
                        || a.Arquivo.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || a.Titulo.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || a.SugestaoTitulo.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || a.Hash.Contains(q, StringComparison.OrdinalIgnoreCase))
            .OrderBy(a => a.Situacao == Situacao.HashErrado ? 0 : 1)
            .ThenBy(a => Consoles.NomeCurto(a.ConsoleId))
            .ThenBy(a => a.Arquivo, StringComparer.OrdinalIgnoreCase)
            .ToList();

        _grid.RowCount = 0;
        _grid.RowCount = _visiveis.Count;
        _grid.Invalidate();
        MontarCartoes(_itens.GroupBy(i => i.Situacao).ToDictionary(g => g.Key, g => g.Count()));
        bool tem = _itens.Count > 0;
        _btnHtml.Enabled = tem && _cts == null;
        _btnCsv.Enabled = tem && _cts == null;
    }

    private async Task MostrarDetalhe()
    {
        int seq = ++_detalheSeq;
        var a = Selecionado;
        _btnPagina.Enabled = a != null && (a.GameId > 0 || a.SugestaoGameId > 0);
        _btnLocal.Enabled = a != null;
        if (a == null)
            return;

        var sb = new StringBuilder();
        sb.AppendLine($"Arquivo:   {a.Caminho}");
        sb.AppendLine($"Console:   {Consoles.NomeCompleto(a.ConsoleId)}{(string.IsNullOrEmpty(a.PastaSistema) ? "" : $"  (pasta \"{a.PastaSistema}\")")}");
        sb.AppendLine($"Situação:  {BibliotecaService.Rotulo(a.Situacao)}");
        sb.AppendLine($"Hash:      {(a.Hashes.Count == 0 ? "-" : string.Join(", ", a.Hashes))}");
        if (a.GameId > 0)
            sb.AppendLine($"Jogo:      {a.Titulo}  (ID {a.GameId}, {a.Conquistas} conquistas)");
        if (!string.IsNullOrEmpty(a.Erro))
            sb.AppendLine($"Detalhe:   {a.Erro}");
        _detalhe.Text = sb.ToString();

        if (a.SugestaoGameId <= 0)
            return;

        sb.AppendLine($"Jogo provável (pelo nome do arquivo): {a.SugestaoTitulo}  (ID {a.SugestaoGameId}, {a.Conquistas} conquistas)");
        sb.AppendLine();
        sb.AppendLine("Arquivos aceitos pelo RetroAchievements para este jogo:");
        _detalhe.Text = sb.ToString() + "  carregando...";
        try
        {
            var lista = await _servico.HashesAceitosAsync(a.SugestaoGameId, _cfg.LerChaveApi(), CancellationToken.None);
            if (seq != _detalheSeq)
                return;
            if (lista.Count == 0)
                sb.AppendLine("  (nenhum hash disponível)");
            foreach (var h in lista)
                sb.AppendLine($"  {h.Md5.ToUpperInvariant()}  {h.Name}{(h.Labels.Count > 0 ? $"  [{string.Join(", ", h.Labels)}]" : "")}");
            _detalhe.Text = sb.ToString();
        }
        catch (Exception ex)
        {
            if (seq == _detalheSeq)
                _detalhe.Text = sb + "  não foi possível consultar: " + ex.Message;
        }
    }

    private async Task Exportar(bool html)
    {
        if (_itens.Count == 0 || _cts != null)
            return;

        using var sfd = new SaveFileDialog
        {
            Title = html ? "Salvar relatório da biblioteca (HTML)" : "Salvar relatório da biblioteca (CSV)",
            Filter = html ? "Página HTML (*.html)|*.html" : "Planilha CSV (*.csv)|*.csv",
            FileName = $"Biblioteca_RetroAchievements_{DateTime.Now:yyyy-MM-dd_HHmm}.{(html ? "html" : "csv")}",
        };
        if (sfd.ShowDialog(this) != DialogResult.OK)
            return;

        _cts = new CancellationTokenSource();
        Ocupado(true);
        try
        {
            // busca os arquivos aceitos de cada jogo com hash errado (fica em cache por 30 dias)
            var progresso = new Progress<ProgressoBiblioteca>(p =>
            {
                DefinirStatus($"{p.Fase} [{p.Atual}/{p.Total}]...", Theme.Turquesa);
                _progresso.Maximum = Math.Max(1, p.Total);
                _progresso.Value = Math.Min(p.Atual, _progresso.Maximum);
            });
            var aceitos = await _servico.HashesAceitosDosErradosAsync(_itens, _cfg.LerChaveApi(), progresso, _cts.Token);

            if (html)
                RelatorioBiblioteca.ExportarHtml(sfd.FileName, _txtRaiz.Text.Trim(), _itens, aceitos, _db.MudancasRecentes(200), _versao);
            else
                RelatorioBiblioteca.ExportarCsv(sfd.FileName, _itens, aceitos);

            DefinirStatus("Relatório salvo em: " + sfd.FileName, Theme.Sucesso);
            if (html)
            {
                try { Process.Start(new ProcessStartInfo(sfd.FileName) { UseShellExecute = true }); }
                catch { }
            }
        }
        catch (OperationCanceledException)
        {
            DefinirStatus("Exportação cancelada.", Theme.Alerta);
        }
        catch (Exception ex)
        {
            DefinirStatus("ERRO ao exportar: " + ex.Message, Theme.Perigo);
        }
        finally
        {
            _cts.Dispose();
            _cts = null;
            Ocupado(false);
        }
    }

    private void MostrarMudancas()
    {
        var lista = _db.MudancasRecentes(500);
        var f = new Form
        {
            Text = "Mudanças recentes · Biblioteca",
            Icon = Theme.IconeApp(),
            Size = new Size(900, 520),
            StartPosition = FormStartPosition.CenterParent,
            BackColor = Theme.Grafite,
            ForeColor = Theme.BrancoSuave,
            Font = Theme.Texto(),
            ShowInTaskbar = false,
        };
        var txt = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            Dock = DockStyle.Fill,
            BackColor = Theme.Superficie,
            ForeColor = Theme.BrancoSuave,
            BorderStyle = BorderStyle.None,
            Font = Theme.Mono(9f),
        };
        var sb = new StringBuilder();
        if (lista.Count == 0)
            sb.AppendLine("Nenhuma mudança registrada ainda. As mudanças aparecem a partir da segunda varredura.");
        foreach (var m in lista)
        {
            string antes = m.Antes.HasValue ? BibliotecaService.Rotulo(m.Antes.Value) : "NOVO";
            string depois = m.Depois.HasValue ? BibliotecaService.Rotulo(m.Depois.Value) : "REMOVIDO";
            sb.AppendLine($"{m.Quando.ToLocalTime():dd/MM HH:mm}  {antes,-20} → {depois,-20}  {Path.GetFileName(m.Caminho)}  ({m.Titulo})");
        }
        txt.Text = sb.ToString();
        f.Controls.Add(txt);
        f.HandleCreated += (_, _) => Theme.BarraEscura(f);
        f.ShowDialog(this);
        f.Dispose();
    }

    private void AbrirPagina()
    {
        if (Selecionado is not { } a)
            return;
        int id = a.GameId > 0 ? a.GameId : a.SugestaoGameId;
        if (id <= 0)
            return;
        try { Process.Start(new ProcessStartInfo($"https://retroachievements.org/game/{id}") { UseShellExecute = true }); }
        catch { }
    }

    private void AtualizarTextoCatalogo()
    {
        var cats = _db.Catalogos();
        if (cats.Count == 0)
        {
            _lblCatalogo.Text = $"Catálogo do RA: ainda não baixado. Ele é baixado na primeira varredura e renovado a cada {_cfg.CatalogoDias} dias.";
            return;
        }
        var maisAntigo = cats.Values.Min(c => c.BaixadoEm).ToLocalTime();
        _lblCatalogo.Text = $"Catálogo do RA: {cats.Count} console(s), {cats.Values.Sum(c => c.Total)} jogos. Mais antigo: {maisAntigo:dd/MM/yyyy}. Renovado a cada {_cfg.CatalogoDias} dias.";
    }

    private void Ocupado(bool ocupado)
    {
        foreach (var c in new Control[] { _btnVarrer, _btnCatalogo, _btnEscolher, _txtRaiz, _btnHtml, _btnCsv })
            c.Enabled = !ocupado;
        _btnCancelar.Enabled = ocupado;
        if (!ocupado)
            AplicarFiltro();
    }

    private void DefinirStatus(string texto, Color cor)
    {
        _lblStatus.Text = texto;
        _lblStatus.ForeColor = cor;
    }

    /// <summary>Ícone do jogo pelo catálogo local (guardado em memória para o redesenho da tabela).</summary>
    private string IconeDoJogo(int gameId)
    {
        if (gameId <= 0)
            return "";
        if (!_iconePorJogo.TryGetValue(gameId, out var icone))
            _iconePorJogo[gameId] = icone = _db.Jogo(gameId)?.Icone ?? "";
        return icone;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cts?.Dispose();
            _icones.Dispose();
            _db.Dispose();
        }
        base.Dispose(disposing);
    }
}
