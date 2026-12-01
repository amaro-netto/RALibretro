/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Core: catálogo de consoles (IDs do rcheevos) e extensões aceitas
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

namespace ValidadorRA.Core;

/// <summary>Console suportado. O Id é o mesmo do rcheevos (rc_consoles.h).</summary>
public sealed record ConsoleInfo(int Id, string Nome, string Sigla)
{
    public override string ToString() => Id == 0 ? Nome : $"{Nome} ({Sigla})";
}

public static class Consoles
{
    /// <summary>Id 0 = detectar automaticamente pela extensão e pelo conteúdo.</summary>
    public const int Automatico = 0;
    public const int Arcade = 27;
    public const int Zeebo = 70;

    public static readonly IReadOnlyList<ConsoleInfo> Lista = new List<ConsoleInfo>
    {
        new(0,  "Detectar automaticamente", "?"),
        new(21, "PlayStation 2", "PS2"),
        new(12, "PlayStation", "PS1"),
        new(41, "PlayStation Portable", "PSP"),
        new(16, "GameCube", "GC"),
        new(19, "Nintendo Wii", "Wii"),
        new(2,  "Nintendo 64", "N64"),
        new(3,  "Super Nintendo", "SNES"),
        new(7,  "NES / Famicom", "NES"),
        new(81, "Famicom Disk System", "FDS"),
        new(5,  "Game Boy Advance", "GBA"),
        new(4,  "Game Boy", "GB"),
        new(6,  "Game Boy Color", "GBC"),
        new(18, "Nintendo DS", "NDS"),
        new(78, "Nintendo DSi", "DSi"),
        new(28, "Virtual Boy", "VB"),
        new(24, "Pokémon Mini", "PM"),
        new(40, "Dreamcast", "DC"),
        new(39, "Sega Saturn", "Saturn"),
        new(9,  "Sega CD", "SegaCD"),
        new(1,  "Mega Drive / Genesis", "MD"),
        new(10, "Sega 32X", "32X"),
        new(11, "Master System", "SMS"),
        new(15, "Game Gear", "GG"),
        new(33, "SG-1000", "SG"),
        new(8,  "PC Engine / TurboGrafx-16", "PCE"),
        new(76, "PC Engine CD", "PCECD"),
        new(49, "PC-FX", "PCFX"),
        new(14, "Neo Geo Pocket", "NGP"),
        new(56, "Neo Geo CD", "NGCD"),
        new(53, "WonderSwan", "WS"),
        new(25, "Atari 2600", "2600"),
        new(50, "Atari 5200", "5200"),
        new(51, "Atari 7800", "7800"),
        new(13, "Atari Lynx", "Lynx"),
        new(17, "Atari Jaguar", "Jaguar"),
        new(77, "Atari Jaguar CD", "JagCD"),
        new(43, "3DO", "3DO"),
        new(44, "ColecoVision", "Coleco"),
        new(45, "Intellivision", "INTV"),
        new(46, "Vectrex", "Vectrex"),
        new(29, "MSX", "MSX"),
        new(27, "Arcade", "Arcade"),
        new(63, "Watara Supervision", "SV"),
        new(69, "Mega Duck", "Duck"),
        new(71, "Arduboy", "Arduboy"),
    };

    private static readonly Dictionary<int, ConsoleInfo> PorId = Lista.ToDictionary(c => c.Id);

    public static string NomeCurto(int id) =>
        id <= 0 ? "-" : PorId.TryGetValue(id, out var c) ? c.Sigla : $"#{id}";

    public static string NomeCompleto(int id) =>
        id <= 0 ? "-" : PorId.TryGetValue(id, out var c) ? c.Nome : $"Console {id}";

    /// <summary>Extensões de ROM/ISO aceitas ao varrer pastas.</summary>
    public static readonly HashSet<string> Extensoes = new(StringComparer.OrdinalIgnoreCase)
    {
        // discos
        ".iso", ".chd", ".cue", ".gdi", ".ccd", ".rvz", ".gcz", ".pbp", ".cso", ".m3u",
        ".wbfs", ".ciso", ".bin", ".img", ".elf",
        // Nintendo
        ".z64", ".n64", ".v64", ".ndd", ".sfc", ".smc", ".swc", ".fig", ".nes", ".fds", ".unf", ".unif",
        ".gb", ".gbc", ".gba", ".nds", ".dsi", ".vb", ".min",
        // Sega
        ".md", ".gen", ".smd", ".32x", ".sms", ".gg", ".sg", ".68k",
        // outros
        ".pce", ".sgx", ".ngp", ".ngc", ".ws", ".wsc", ".a26", ".a52", ".a78", ".lnx", ".j64", ".jag",
        ".vec", ".col", ".int", ".rom", ".mx1", ".mx2", ".dsk", ".sv", ".hex", ".arduboy",
        // compactados
        ".zip", ".7z",
    };
}
