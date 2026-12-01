/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Biblioteca: pastas de sistema do Batocera (/userdata/roms) → console do RetroAchievements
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

namespace ValidadorRA.Core.Biblioteca;

public static class PastasBatocera
{
    /// <summary>Nome da pasta do sistema no Batocera (e nomes comuns de outros front-ends) → ID do console no rcheevos.</summary>
    public static readonly IReadOnlyDictionary<string, int> Mapa = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        // Nintendo
        ["nes"] = 7, ["famicom"] = 7, ["fds"] = 81,
        ["snes"] = 3, ["sfc"] = 3, ["snes-msu1"] = 3, ["satellaview"] = 3, ["sufami"] = 3,
        ["n64"] = 2, ["n64dd"] = 2,
        ["gb"] = 4, ["gbc"] = 6, ["gba"] = 5,
        ["nds"] = 18, ["dsi"] = 78, ["3ds"] = 62,
        ["virtualboy"] = 28, ["pokemini"] = 24,
        ["gamecube"] = 16, ["gc"] = 16, ["wii"] = 19,
        ["gameandwatch"] = 60, ["gw"] = 60,
        // Sony
        ["psx"] = 12, ["ps1"] = 12, ["playstation"] = 12,
        ["ps2"] = 21, ["psp"] = 41,
        // Sega
        ["megadrive"] = 1, ["genesis"] = 1, ["md"] = 1,
        ["sega32x"] = 10, ["32x"] = 10,
        ["segacd"] = 9, ["megacd"] = 9,
        ["mastersystem"] = 11, ["sms"] = 11,
        ["gamegear"] = 15, ["gg"] = 15,
        ["sg1000"] = 33, ["saturn"] = 39, ["dreamcast"] = 40, ["pico"] = 68,
        // NEC
        ["pcengine"] = 8, ["tg16"] = 8, ["supergrafx"] = 8,
        ["pcenginecd"] = 76, ["tg-cd"] = 76, ["tgcd"] = 76,
        ["pcfx"] = 49, ["pc88"] = 47, ["pc98"] = 48,
        // SNK
        ["ngp"] = 14, ["ngpc"] = 14, ["neogeocd"] = 56,
        // Atari
        ["atari2600"] = 25, ["atari5200"] = 50, ["atari7800"] = 51,
        ["lynx"] = 13, ["jaguar"] = 17, ["jaguarcd"] = 77, ["atarist"] = 36,
        // Outros
        ["wswan"] = 53, ["wswanc"] = 53,
        ["3do"] = 43, ["colecovision"] = 44, ["intellivision"] = 45, ["vectrex"] = 46,
        ["msx"] = 29, ["msx1"] = 29, ["msx2"] = 29, ["msx2+"] = 29, ["msxturbor"] = 29,
        ["arcade"] = 27, ["fbneo"] = 27, ["mame"] = 27, ["neogeo"] = 27, ["cps1"] = 27, ["cps2"] = 27, ["cps3"] = 27,
        ["supervision"] = 63, ["megaduck"] = 69, ["arduboy"] = 71,
        ["channelf"] = 57, ["o2em"] = 23, ["odyssey2"] = 23,
        ["apple2"] = 38, ["amstradcpc"] = 37, ["c64"] = 30, ["zxspectrum"] = 59, ["zx81"] = 31,
        ["x68000"] = 52, ["tic80"] = 65, ["wasm4"] = 72, ["uzebox"] = 80, ["vic20"] = 34,
        ["arcadia"] = 73, ["vc4000"] = 74, ["scv"] = 55, ["fmtowns"] = 58, ["pc6000"] = 67, ["pc6001"] = 67,
        ["thomson"] = 66, ["x1"] = 64, ["ti83"] = 79, ["zeebo"] = 70, ["ps3"] = 82, ["cdi"] = 42,
    };

    /// <summary>
    /// Descobre o console pela pasta do arquivo: sobe a partir da pasta do arquivo até a raiz
    /// escolhida e usa a primeira pasta com nome de sistema conhecido. 0 = não identificado.
    /// </summary>
    public static int ConsoleDoArquivo(string caminho, string raiz, out string pastaSistema)
    {
        pastaSistema = "";
        string raizNorm = Path.TrimEndingDirectorySeparator(Path.GetFullPath(raiz));
        var dir = new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(caminho)) ?? "");
        int encontrado = 0;

        // Prefere a pasta mais próxima da raiz (ex.: roms/psx/Jogos/x.chd → psx).
        while (dir != null && dir.FullName.Length >= raizNorm.Length)
        {
            if (Mapa.TryGetValue(dir.Name, out int id))
            {
                encontrado = id;
                pastaSistema = dir.Name;
            }
            if (string.Equals(Path.TrimEndingDirectorySeparator(dir.FullName), raizNorm, StringComparison.OrdinalIgnoreCase))
                break;
            dir = dir.Parent;
        }
        return encontrado;
    }
}
