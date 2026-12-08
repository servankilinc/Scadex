using static Scadex.Model.Enums.EntityEnums;

namespace Scadex.Business.Utils.ScadaGateway.Model;


/// <summary> SCADA komut yazma sonucu. </summary>
public readonly record struct ScadaCommandResponse(CommandStatus Status, string? Message);
