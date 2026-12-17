using AirFryArena.Core.Models;

namespace AirFryArena.Core.Services;

public interface ICookingSimulator
{
    void InitializeProduct(Product product);
    void UpdatePlayerCooking(PlayerState player, double deltaSeconds);
}
