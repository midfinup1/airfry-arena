using AirFryArena.Core.Enums;

namespace AirFryArena.Core.Models;

public class OrderItem
{
    public ProductType ProductType { get; init; }
    public int Quantity { get; init; }
}

public class Order
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public int OrderNumber { get; init; }
    public List<OrderItem> RequiredItems { get; init; } = [];
    public int BasePoints { get; init; } = 100;
}
