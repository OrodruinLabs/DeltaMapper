namespace DeltaMapper.AotSmoke;

[GenerateMap(typeof(Parcel), typeof(ParcelDto))]
[GenerateMap(typeof(Address), typeof(AddressDto))]
[GenerateMap(typeof(Shipment), typeof(ShipmentDto))]
[GenerateMap(typeof(Courier), typeof(CourierCard))]
[GenerateMap(typeof(Vehicle), typeof(VehicleDto))]
[IgnoreMember(typeof(Vehicle), typeof(VehicleDto), nameof(VehicleDto.Doors))]
[GenerateMap(typeof(Car), typeof(VehicleDto))]
public partial class SmokeMaps;
