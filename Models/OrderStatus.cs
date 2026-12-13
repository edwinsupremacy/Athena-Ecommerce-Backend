namespace AthenaEcommerce_website.Models;

public enum OrderStatus
{
    Pending,
    Paid,
    Failed,
    Cancelled
}

public enum ModeOfCollection
{
    Delivery,
    Pickup
}

public enum Category
{
    Men,
    Women,
    Kids,
}
public enum PriceRange
{
    Low,
    Medium,
    High
}

public enum Color
{
    Red,
    Blue,
    Green,
    Yellow,
    Black,
    White,
    Gray,
    Orange,
    Purple,
    Pink,
    Brown
}
public enum ShoeType
{
    Sneakers,
    Boots,
    Sandals,
    Loafers,
    Heels,
    Clogs,
    Flats
}

public enum FulfillmentStage { Received, Packed, OnTheWay, Delivered }