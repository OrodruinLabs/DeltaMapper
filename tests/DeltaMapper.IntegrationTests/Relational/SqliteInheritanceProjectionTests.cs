using DeltaMapper.EFCore;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DeltaMapper.IntegrationTests.Relational;

/// <summary>A base map's projection builds the linked derived DTOs from a TPH and a TPT mapping, run as SQL.</summary>
public class SqliteInheritanceProjectionTests
{
    private static MapperConfiguration Config => RelationalConfig.Vehicles;

    [Fact]
    public void ProjectTo_Tph_ReturnsDerivedDtos()
    {
        using var db = SqliteContext.CreateSeededVehicles();

        AssertDerivedDtos(db);
    }

    [Fact]
    public void ProjectTo_Tpt_ReturnsDerivedDtos()
    {
        using var db = SqliteTptContext.CreateSeededVehicles();

        db.Vehicles.ProjectTo<RVehicle, VehicleDto>(Config).ToQueryString().Should().Contain("\"Cars\"", "the hierarchy is one table per type");
        AssertDerivedDtos(db);
    }

    [Fact]
    public void ProjectTo_Tph_CollectionOfBase_ReturnsDerivedDtos()
    {
        using var db = SqliteContext.CreateSeededVehicles();

        var fleet = db.Fleets.ProjectTo<RFleet, FleetDto>(Config).Single();

        fleet.Vehicles.OrderBy(v => v.Id).Select(dto => dto.GetType()).Should().Equal(typeof(VehicleDto), typeof(CarDto), typeof(TruckDto));
    }

    [Fact]
    public void ProjectTo_Tph_FilterBeforeProjectTo_ReturnsDerivedDto()
    {
        using var db = SqliteContext.CreateSeededVehicles();

        var result = db.Vehicles.Where(v => v.Plate == "C-2").ProjectTo<RVehicle, VehicleDto>(Config).Single();

        result.Should().BeOfType<CarDto>().Which.Doors.Should().Be(4);
    }

    private static void AssertDerivedDtos(RelationalContext db)
    {
        var result = db.Vehicles.OrderBy(v => v.Id).ProjectTo<RVehicle, VehicleDto>(Config).ToList();

        result.Select(dto => dto.GetType()).Should().Equal(typeof(VehicleDto), typeof(CarDto), typeof(TruckDto));
        result.Select(dto => dto.Plate).Should().Equal("V-1", "C-2", "T-3");
        ((CarDto)result[1]).Doors.Should().Be(4);
        ((TruckDto)result[2]).PayloadKg.Should().Be(900);
    }
}
