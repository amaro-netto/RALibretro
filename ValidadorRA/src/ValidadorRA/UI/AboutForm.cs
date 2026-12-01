/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module UI: tela Sobre com cartão de autoria, créditos e licença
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

namespace ValidadorRA.UI;

public sealed class AboutForm : Form
{
    public AboutForm(string versao)
    {
        Text = "Sobre · Validador RA";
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

        var raiz = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(24, 20, 24, 18) };

        var titulo = new Label { Text = "Validador RA", AutoSize = true, Font = Theme.Titulo(18f), ForeColor = Theme.BrancoSuave };
        raiz.Controls.Add(titulo);
        var sub = Theme.Rotulo($"VERSÃO {versao} · VALIDADOR DE ROMS PARA RETROACHIEVEMENTS", 8.5f, FontStyle.Bold, Theme.Turquesa);
        sub.Font = Theme.Mono(8.5f, FontStyle.Bold);
        sub.Margin = new Padding(0, 0, 0, 14);
        raiz.Controls.Add(sub);

        raiz.Controls.Add(CartaoAutor());
        raiz.Controls.Add(BlocoEmpresa());

        var creditos = Theme.Rotulo(
            "Créditos: hashes gerados com o rcheevos (RetroAchievements, licença MIT). Leitura de CHD com o libchdr e " +
            "código do RALibretro / RAHasher (GPL-3.0). Arquivos .7z com o SharpCompress (MIT); banco local SQLite. " +
            "Ícones e dados dos jogos: RetroAchievements.org. RetroAchievements é marca dos seus respectivos donos; este " +
            "programa não é oficial do RetroAchievements.\n\n" +
            "Licença: software livre sob a GNU GPL v3. Você pode usar, estudar, modificar e redistribuir, mantendo a " +
            "mesma licença e os avisos de autoria (Lei 9.609/1998).\n\n" +
            "Privacidade: o programa só envia à internet o hash MD5 de cada ROM (e, se configurada, a sua chave da Web API) " +
            "para o site retroachievements.org. Nenhum arquivo é enviado e não há rastreamento de uso.",
            8.5f, FontStyle.Regular, Theme.Cinza);
        creditos.MaximumSize = new Size(520, 0);
        creditos.Margin = new Padding(0, 14, 0, 14);
        raiz.Controls.Add(creditos);

        var links = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 14) };
        links.Controls.Add(Link("Código-fonte (GitHub)", "https://github.com/amaro-netto/RALibretro"));
        links.Controls.Add(Link("Licença GPL-3.0", "https://www.gnu.org/licenses/gpl-3.0.html"));
        links.Controls.Add(Link("RetroAchievements", "https://retroachievements.org"));
        raiz.Controls.Add(links);

        var fechar = Theme.Botao("Fechar", primario: true);
        fechar.DialogResult = DialogResult.OK;
        fechar.Anchor = AnchorStyles.Right;
        fechar.Margin = Padding.Empty;
        raiz.Controls.Add(fechar);
        AcceptButton = fechar;
        CancelButton = fechar;

        Controls.Add(raiz);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.BarraEscura(this);
    }

    /// <summary>Cartão de autoria (padrão Amaro Netto).</summary>
    private static Control CartaoAutor()
    {
        var cartao = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 3,
            BackColor = Theme.Superficie,
            Padding = new Padding(0, 14, 18, 14),
            Margin = new Padding(0, 0, 0, 10),
            MinimumSize = new Size(520, 0),
        };
        cartao.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 4));
        cartao.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        cartao.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var faixa = new Panel { BackColor = Theme.Turquesa, Dock = DockStyle.Fill, Margin = Padding.Empty };
        cartao.Controls.Add(faixa, 0, 0);

        var logo = new PictureBox
        {
            Image = Theme.LogoAutor(),
            SizeMode = PictureBoxSizeMode.Zoom,
            Size = new Size(84, 68),
            BackColor = Theme.BrancoSuave,
            Padding = new Padding(6),
            Margin = new Padding(16, 0, 16, 0),
            AccessibleName = "Logo Amaro Netto · Soluções em TI",
        };
        cartao.Controls.Add(logo, 1, 0);

        var texto = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty };
        var kicker = Theme.Rotulo("IDEALIZADO E DESENVOLVIDO POR", 8f, FontStyle.Bold, Theme.Turquesa);
        kicker.Font = Theme.Mono(8f, FontStyle.Bold);
        texto.Controls.Add(kicker);
        texto.Controls.Add(new Label { Text = "Amaro Netto", AutoSize = true, Font = Theme.Titulo(13f), ForeColor = Theme.BrancoSuave, Margin = Padding.Empty });
        texto.Controls.Add(Theme.Rotulo("Profissional de TI & Designer · CTRL+3 · Itaguaí, RJ", 9f, FontStyle.Regular, Theme.Cinza));
        texto.Controls.Add(Theme.Rotulo("Amaro Amarante da Silva Netto (amaro-netto)", 8.5f, FontStyle.Regular, Theme.Cinza));

        var contatos = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = new Padding(0, 4, 0, 0) };
        contatos.Controls.Add(Link("amaronetto.com.br", "https://amaronetto.com.br"));
        contatos.Controls.Add(Link("GitHub", "https://github.com/amaro-netto"));
        contatos.Controls.Add(Link("LinkedIn", "https://www.linkedin.com/in/amarosilvanetto"));
        contatos.Controls.Add(Link("Instagram", "https://www.instagram.com/amaronetto.ti"));
        contatos.Controls.Add(Link("contato@amaronetto.com.br", "mailto:contato@amaronetto.com.br"));
        texto.Controls.Add(contatos);

        cartao.Controls.Add(texto, 2, 0);
        return cartao;
    }

    private static Control BlocoEmpresa()
    {
        var bloco = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 2,
            BackColor = Theme.Superficie2,
            Padding = new Padding(16, 10, 16, 10),
            Margin = Padding.Empty,
            MinimumSize = new Size(520, 0),
        };
        bloco.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bloco.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var esquerda = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty };
        var rot = Theme.Rotulo("UM PRODUTO", 8f, FontStyle.Bold, Theme.Cinza);
        rot.Font = Theme.Mono(8f, FontStyle.Bold);
        esquerda.Controls.Add(rot);
        esquerda.Controls.Add(new Label { Text = "CTRL+3", AutoSize = true, Font = Theme.Titulo(14f), ForeColor = Theme.Turquesa, Margin = Padding.Empty });
        esquerda.Controls.Add(Theme.Rotulo("Um atalho para resolver.", 9f, FontStyle.Regular, Theme.Cinza));

        var direita = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
        direita.Controls.Add(Link("ctrl3.com.br", "https://ctrl3.com.br"));
        direita.Controls.Add(Link("contato@ctrl3.com.br", "mailto:contato@ctrl3.com.br"));
        direita.Controls.Add(Theme.Rotulo("(21) 2941-0844", 9f, FontStyle.Regular, Theme.Cinza));

        bloco.Controls.Add(esquerda, 0, 0);
        bloco.Controls.Add(direita, 1, 0);
        return bloco;
    }

    private static LinkLabel Link(string texto, string url)
    {
        var l = new LinkLabel
        {
            Text = texto,
            AutoSize = true,
            Font = Theme.Texto(9f),
            LinkColor = Theme.Turquesa,
            ActiveLinkColor = Theme.BrancoSuave,
            VisitedLinkColor = Theme.Turquesa,
            LinkBehavior = LinkBehavior.HoverUnderline,
            Margin = new Padding(0, 2, 12, 2),
        };
        l.LinkClicked += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { }
        };
        return l;
    }
}
