namespace AirFryArena.Core.Enums;

public enum ProductType
{
    Chicken,   // Курица
    Potato,    // Картофель
    Broccoli   // Брокколи
}

public enum SessionPhase
{
    Waiting,   // Ожидание игроков и готовности
    Playing,   // Идет раунд
    Finished   // Раунд завершен
}

public enum GameCommandType
{
    AddProduct,
    MoveProduct,
    FlipProduct,
    RemoveToPlate,
    ReturnToBasket,
    SetTemperature,
    ToggleBasket,
    SubmitOrder,
    DiscardFromPlate
}
