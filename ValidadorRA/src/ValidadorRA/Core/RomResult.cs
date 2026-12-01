/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Core: modelo de resultado de cada ROM verificada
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

public enum StatusRom
{
    NaFila,
    Processando,
    HashOffline,
    Compativel,
    Incompativel,
    SemRede,
    Erro,
}

public sealed class RomResult
{
    /// <summary>Caminho completo (vazio quando o registro veio de um CSV sem caminho).</summary>
    public string Caminho { get; set; } = "";
    public string Arquivo { get; set; } = "";
    public int ConsoleId { get; set; }
    public List<string> Hashes { get; } = new();
    public string Hash { get; set; } = "";
    public int GameId { get; set; }
    public string Titulo { get; set; } = "";
    /// <summary>Número de conquistas oficiais (-1 = desconhecido).</summary>
    public int Conquistas { get; set; } = -1;
    /// <summary>Caminho do ícone no RA (ex.: /Images/012345.png).</summary>
    public string Icone { get; set; } = "";
    public StatusRom Status { get; set; } = StatusRom.NaFila;
    public string Detalhe { get; set; } = "";

    /// <summary>Status lido de um CSV antigo (mantido quando o hash do registro é inválido).</summary>
    public string StatusOriginal { get; set; } = "";

    public bool TemHashValido => Hash.Length == 32;

    public string StatusTexto => Status switch
    {
        StatusRom.NaFila => "NA FILA",
        StatusRom.Processando => "PROCESSANDO...",
        StatusRom.HashOffline => "HASH OK (OFFLINE)",
        StatusRom.Compativel => "COMPATÍVEL",
        StatusRom.Incompativel => "INCOMPATÍVEL",
        StatusRom.SemRede => "SEM REDE (HASH OK)",
        StatusRom.Erro => string.IsNullOrEmpty(StatusOriginal) ? "ERRO" : StatusOriginal,
        _ => "",
    };

    public string PaginaRa => GameId > 0 ? $"https://retroachievements.org/game/{GameId}" : "";
}
