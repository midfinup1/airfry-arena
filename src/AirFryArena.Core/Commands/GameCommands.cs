using AirFryArena.Core.Enums;

namespace AirFryArena.Core.Commands;

public record GameCommand(
    GameCommandType Type,
    Guid PlayerId,
    Guid? ProductId = null,
    ProductType? ProductType = null,
    int? TargetSlotIndex = null,
    double? TargetTemperature = null,
    bool? BasketOpenState = null
);

public record CommandResult(bool IsSuccess, string? ErrorMessage = null)
{
    public static CommandResult Ok() => new(true);
    public static CommandResult Fail(string reason) => new(false, reason);
}
