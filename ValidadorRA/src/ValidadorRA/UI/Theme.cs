/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module UI: tema visual (identidade CTRL+3) e componentes estilizados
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

using System.Drawing.Text;
using System.Runtime.InteropServices;
using ValidadorRA.Core;

namespace ValidadorRA.UI;

/// <summary>Paleta do Manual de Identidade Visual CTRL+3 v1.0.</summary>
public static class Theme
{
    public static readonly Color Grafite = ColorTranslator.FromHtml("#101820");
    public static readonly Color Superficie = ColorTranslator.FromHtml("#161C24");
    public static readonly Color Superficie2 = ColorTranslator.FromHtml("#1E2630");
    public static readonly Color Borda = ColorTranslator.FromHtml("#2A3440");
    public static readonly Color Turquesa = ColorTranslator.FromHtml("#00D6C9");
    public static readonly Color TurquesaProfundo = ColorTranslator.FromHtml("#007A73");
    public static readonly Color BrancoSuave = ColorTranslator.FromHtml("#F5F7FA");
    public static readonly Color Cinza = ColorTranslator.FromHtml("#89939F");

    public static readonly Color Sucesso = ColorTranslator.FromHtml("#34D399");
    public static readonly Color Perigo = ColorTranslator.FromHtml("#F87171");
    public static readonly Color Alerta = ColorTranslator.FromHtml("#FBBF24");
    public static readonly Color Info = ColorTranslator.FromHtml("#60A5FA");

    public static readonly string FonteTexto = Instalada("Inter") ? "Inter" : "Segoe UI";
    public static readonly string FonteTitulo = Instalada("Sora") ? "Sora" : Instalada("Segoe UI Semibold") ? "Segoe UI Semibold" : "Segoe UI";
    public static readonly string FonteMono = Instalada("JetBrains Mono") ? "JetBrains Mono" : "Consolas";

    public static Font Texto(float tam = 9.5f, FontStyle estilo = FontStyle.Regular) => new(FonteTexto, tam, estilo);
    public static Font Titulo(float tam = 14f) => new(FonteTitulo, tam, FontStyle.Bold);
    public static Font Mono(float tam = 9f, FontStyle estilo = FontStyle.Regular) => new(FonteMono, tam, estilo);

    public static Color CorStatus(StatusRom s) => s switch
    {
        StatusRom.Compativel => Sucesso,
        StatusRom.Incompativel => Perigo,
        StatusRom.HashOffline => Info,
        StatusRom.SemRede => Alerta,
        StatusRom.Erro => Alerta,
        StatusRom.Processando => Turquesa,
        _ => Cinza,
    };

    private static bool Instalada(string familia)
    {
        using var fontes = new InstalledFontCollection();
        return fontes.Families.Any(f => f.Name.Equals(familia, StringComparison.OrdinalIgnoreCase));
    }

    public static Button Botao(string texto, bool primario = false, Color? cor = null)
    {
        var b = new Button
        {
            Text = texto,
            FlatStyle = FlatStyle.Flat,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(12, 5, 12, 5),
            Margin = new Padding(0, 0, 8, 0),
            Cursor = Cursors.Hand,
            Font = Texto(9.5f, primario ? FontStyle.Bold : FontStyle.Regular),
            BackColor = primario ? Turquesa : cor ?? Superficie2,
            ForeColor = primario ? Grafite : BrancoSuave,
            UseVisualStyleBackColor = false,
        };
        b.FlatAppearance.BorderSize = primario ? 0 : 1;
        b.FlatAppearance.BorderColor = Borda;
        b.FlatAppearance.MouseOverBackColor = primario ? ControlPaint.Light(Turquesa, 0.2f) : Borda;
        b.FlatAppearance.MouseDownBackColor = primario ? TurquesaProfundo : Superficie;
        b.EnabledChanged += (_, _) =>
        {
            b.ForeColor = b.Enabled ? (primario ? Grafite : BrancoSuave) : Cinza;
            b.BackColor = b.Enabled ? (primario ? Turquesa : cor ?? Superficie2) : Superficie;
        };
        return b;
    }

    public static Label Rotulo(string texto, float tam = 9.5f, FontStyle estilo = FontStyle.Regular, Color? cor = null) => new()
    {
        Text = texto,
        AutoSize = true,
        Font = Texto(tam, estilo),
        ForeColor = cor ?? BrancoSuave,
        BackColor = Color.Transparent,
        Margin = new Padding(0, 0, 0, 4),
    };

    /// <summary>Título escuro na barra da janela (Windows 10 1809+ / 11).</summary>
    public static void BarraEscura(Form f)
    {
        try
        {
            int sim = 1;
            if (DwmSetWindowAttribute(f.Handle, 20, ref sim, sizeof(int)) != 0)
                DwmSetWindowAttribute(f.Handle, 19, ref sim, sizeof(int));
        }
        catch
        {
            // versões antigas do Windows: ignora
        }
    }

    public static Icon? IconeApp()
    {
        using var s = typeof(Theme).Assembly.GetManifestResourceStream("ValidadorRA.app.ico");
        return s == null ? null : new Icon(s);
    }

    public static Image? LogoAutor()
    {
        using var s = typeof(Theme).Assembly.GetManifestResourceStream("ValidadorRA.logo-amaro.png");
        if (s == null)
            return null;
        using var img = Image.FromStream(s);
        return new Bitmap(img);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
}
