/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Core: ponte P/Invoke com a biblioteca nativa rahash.dll (rcheevos)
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

using System.Runtime.InteropServices;
using System.Text;

namespace ValidadorRA.Core;

/// <summary>Um hash gerado e o console que o produziu.</summary>
public sealed record HashGerado(string Hash, int ConsoleId);

/// <summary>Resultado de uma chamada à biblioteca nativa.</summary>
public sealed record ResultadoHash(IReadOnlyList<HashGerado> Hashes, string Erro)
{
    public bool Ok => Hashes.Count > 0;
}

public static class NativeHasher
{
    private const string Dll = "rahash";
    private const int HashSize = 33;
    private const int MaxHashes = 16;
    private const int ErrorSize = 1024;
    private const int ApiVersionEsperada = 1;

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int rahash_api_version();

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int rahash_hash_file(int consoleId, byte[] utf8Path,
        byte[] outHashes, int[] outConsoles, int maxHashes, byte[] error, int errorSize);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int rahash_hash_buffer(int consoleId, byte[] utf8Name,
        byte[] buffer, nuint bufferSize,
        byte[] outHashes, int[] outConsoles, int maxHashes, byte[] error, int errorSize);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetShortPathNameW(string longPath, StringBuilder shortPath, uint bufferSize);

    /// <summary>Verifica se a DLL está presente e na versão esperada. Retorna null quando está tudo certo.</summary>
    public static string? VerificarBiblioteca()
    {
        try
        {
            int v = rahash_api_version();
            return v == ApiVersionEsperada ? null : $"rahash.dll com versão de API {v} (esperado {ApiVersionEsperada}).";
        }
        catch (DllNotFoundException)
        {
            return "Biblioteca de hash (rahash.dll) não encontrada junto ao programa.";
        }
        catch (Exception ex)
        {
            return "Falha ao carregar a biblioteca de hash: " + ex.Message;
        }
    }

    public static ResultadoHash HashArquivo(int consoleId, string caminho)
    {
        // O libchdr abre arquivos com fopen (ANSI). Para .chd com acentos no caminho,
        // usa o nome curto 8.3 do Windows quando ele existir.
        if (caminho.EndsWith(".chd", StringComparison.OrdinalIgnoreCase) && !EhAscii(caminho))
            caminho = NomeCurto(caminho) ?? caminho;

        var outHashes = new byte[HashSize * MaxHashes];
        var outConsoles = new int[MaxHashes];
        var erro = new byte[ErrorSize];
        int n = rahash_hash_file(consoleId, Utf8z(caminho), outHashes, outConsoles, MaxHashes, erro, ErrorSize);
        return Montar(n, outHashes, outConsoles, erro);
    }

    public static ResultadoHash HashMemoria(int consoleId, string nomeArquivo, byte[] dados)
    {
        var outHashes = new byte[HashSize * MaxHashes];
        var outConsoles = new int[MaxHashes];
        var erro = new byte[ErrorSize];
        int n = rahash_hash_buffer(consoleId, Utf8z(nomeArquivo), dados, (nuint)dados.Length,
            outHashes, outConsoles, MaxHashes, erro, ErrorSize);
        return Montar(n, outHashes, outConsoles, erro);
    }

    private static ResultadoHash Montar(int n, byte[] outHashes, int[] outConsoles, byte[] erro)
    {
        var lista = new List<HashGerado>(Math.Max(n, 0));
        for (int i = 0; i < n && i < MaxHashes; i++)
        {
            string h = Encoding.ASCII.GetString(outHashes, i * HashSize, 32).ToUpperInvariant();
            lista.Add(new HashGerado(h, outConsoles[i]));
        }

        int fim = Array.IndexOf(erro, (byte)0);
        string msg = Encoding.UTF8.GetString(erro, 0, fim < 0 ? erro.Length : fim);
        return new ResultadoHash(lista, lista.Count > 0 ? "" : msg);
    }

    private static byte[] Utf8z(string s)
    {
        var bytes = Encoding.UTF8.GetBytes(s);
        Array.Resize(ref bytes, bytes.Length + 1);
        return bytes;
    }

    private static bool EhAscii(string s) => s.All(c => c < 128);

    private static string? NomeCurto(string caminho)
    {
        try
        {
            var sb = new StringBuilder(1024);
            uint r = GetShortPathNameW(caminho, sb, (uint)sb.Capacity);
            return r > 0 && r < sb.Capacity && EhAscii(sb.ToString()) ? sb.ToString() : null;
        }
        catch
        {
            return null;
        }
    }
}
