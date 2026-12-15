namespace DeltaMapper.AotSmoke;

public enum Priority { Low, Normal, Urgent }

public enum PriorityLabel { Low, Normal, Urgent }

public class Parcel
{
    public int Id { get; set; }
    public string Label { get; set; } = "";
    public Priority Priority { get; set; }
}

public class ParcelDto
{
    public int Id { get; set; }
    public string Label { get; set; } = "";
    public PriorityLabel Priority { get; set; }
}

public class Address
{
    public string City { get; set; } = "";
}

public class AddressDto
{
    public string City { get; set; } = "";
}

public class Shipment
{
    public int Id { get; set; }
    public Address Destination { get; set; } = new();
    public List<Parcel> Parcels { get; set; } = [];
}

public class ShipmentDto
{
    public int Id { get; set; }
    public AddressDto Destination { get; set; } = new();
    public List<ParcelDto> Parcels { get; set; } = [];
}

public class Courier
{
    public string Name { get; set; } = "";
    public int Rating { get; set; }
}

public record CourierCard
{
    public string Name { get; init; } = "";
    public int Rating { get; init; }
}

public class Vehicle
{
    public string Label { get; set; } = "";
}

public class Car : Vehicle
{
    public int Doors { get; set; }
}

public class VehicleDto
{
    public string Label { get; set; } = "";
    public int Doors { get; set; }
}
