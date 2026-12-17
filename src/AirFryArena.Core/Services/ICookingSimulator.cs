using AirFryArena.Core.Models;

namespace AirFryArena.Core.Services;

/// <summary>
/// Контракт для подключения расчёта приготовления (модуль Simulation, участник 2).
/// </summary>
public interface ICookingSimulator
{
    /// <summary>
    /// Обновляет температуру воздуха, готовность, корочку и подгорание продуктов за шаг времени.
    /// </summary>
    void UpdatePlayerCooking(PlayerState player, double deltaSeconds);
}

/// <summary>
/// Временная заглушка для локальной проверки правил до подключения модуля Simulation.
/// </summary>
public sealed class DummyCookingSimulator : ICookingSimulator
{
    public void UpdatePlayerCooking(PlayerState player, double deltaSeconds)
    {
        // На этапе интеграции заменится реальной реализацией участника 2.
    }
}
