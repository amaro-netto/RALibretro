/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Ponto de entrada do aplicativo
 * @author amaro-netto / Amaro Amarante da Silva Netto
 * @company CTRL+3 · ctrl3.com.br (desenvolvedor da empresa)
 * @contact contato@amaronetto.com.br
 * @date 01/12/2026
 * * SOBRE OS DIREITOS AUTORAIS:
 * A arquitetura, design estrutural e desenvolvimento deste software foram
 * realizados pelo autor supracitado. Este aplicativo integra um fork do
 * RALibretro e é distribuído sob a GNU GPL v3 (ver COPYING na raiz).
 * * Ficam resguardados os direitos morais do autor original, sendo vedada a
 * remoção deste aviso de autoria do código-fonte (Lei 9.609/1998).
 */

using System.Reflection;
using System.Runtime.InteropServices;
using ValidadorRA.Cli;
using ValidadorRA.Core;
using ValidadorRA.UI;

namespace ValidadorRA;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // Com opções (--pasta, --biblioteca, --ajuda...) roda sem janela, para scripts e agendamentos.
        if (LinhaDeComando.EhLinhaDeComando(args))
            return ExecutarLinhaDeComando(args);

        ApplicationConfiguration.Initialize();

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => MostrarErro(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { if (e.ExceptionObject is Exception ex) MostrarErro(ex); };

        var cfg = Settings.Carregar();
        var cache = CacheStore.Carregar();
        // Pastas/arquivos recebidos na linha de comando (ou soltos sobre o ícone do .exe) já começam a ser verificados.
        Application.Run(new MainForm(cfg, cache, args));
        return 0;
    }

    private static string Versao =>
        Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "1.0.0";

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int idProcesso);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetStdHandle(int handle);

    private static int ExecutarLinhaDeComando(string[] args)
    {
        // O .exe é de janela: sem redirecionamento, escreve no console de quem chamou.
        const int SaidaPadrao = -11;
        if (GetStdHandle(SaidaPadrao) == IntPtr.Zero)
            AttachConsole(-1);

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };
        try
        {
            return LinhaDeComando.ExecutarAsync(args, Console.Out, Console.Error, Versao, cts.Token).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            try { File.AppendAllText(AppPaths.Arquivo("erros.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] (linha de comando) {ex}\n\n"); }
            catch { }
            Console.Error.WriteLine("Falha: " + ex.Message);
            return LinhaDeComando.Falha;
        }
        finally
        {
            Console.Out.Flush();
            Console.Error.Flush();
        }
    }

    private static void MostrarErro(Exception ex)
    {
        try
        {
            File.AppendAllText(AppPaths.Arquivo("erros.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
        }
        catch
        {
            // sem log
        }
        MessageBox.Show("Ocorreu um erro inesperado:\n\n" + ex.Message + "\n\nDetalhes em: " + AppPaths.Arquivo("erros.log"),
            "Validador RA", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
