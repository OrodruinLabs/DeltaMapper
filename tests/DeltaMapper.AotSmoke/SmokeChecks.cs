namespace DeltaMapper.AotSmoke;

/// <summary>Maps through each IMapper entry point a generated pair serves and records each wrong value.</summary>
internal sealed class SmokeChecks(IMapper mapper, string entryPoint)
{
    private readonly List<string> _failures = [];

    public IReadOnlyList<string> Run()
    {
        FlatPair();
        EnumMember();
        NestedAndCollectionMembers();
        RecordPair();
        SingleObjectRoot();
        ListRoot();
        ArrayRoot();
        ReadOnlyListRoot();
        DerivedElementsInABaseList();
        NullElementRoot();
        OntoExistingDestination();
        OntoExistingRecord();
        EnumerableOverload();
        TypedOverload();
        return _failures;
    }

    private static Parcel Parcel(int id) => new() { Id = id, Label = $"parcel-{id}", Priority = Priority.Urgent };

    private void FlatPair()
    {
        var dto = mapper.Map<Parcel, ParcelDto>(Parcel(1));
        Expect("flat pair", $"{dto.Id}|{dto.Label}", "1|parcel-1");
    }

    private void EnumMember()
    {
        var dto = mapper.Map<Parcel, ParcelDto>(Parcel(1));
        Expect("enum member", dto.Priority, PriorityLabel.Urgent);
    }

    private void NestedAndCollectionMembers()
    {
        var shipment = new Shipment { Id = 9, Destination = new Address { City = "Lima" }, Parcels = [Parcel(1), Parcel(2)] };

        var dto = mapper.Map<Shipment, ShipmentDto>(shipment);

        Expect("nested member", dto.Destination.City, "Lima");
        Expect("collection member", string.Join(",", dto.Parcels.Select(p => p.Label)), "parcel-1,parcel-2");
    }

    private void RecordPair()
    {
        var card = mapper.Map<Courier, CourierCard>(new Courier { Name = "Ana", Rating = 5 });
        Expect("record pair", $"{card.Name}|{card.Rating}", "Ana|5");
    }

    private void SingleObjectRoot()
    {
        var dto = mapper.Map<ParcelDto>((object)Parcel(3));
        Expect("single object root", $"{dto.Id}|{dto.Label}", "3|parcel-3");
    }

    private void ListRoot()
    {
        object parcels = new List<Parcel> { Parcel(1), Parcel(2) };

        var dtos = mapper.Map<List<ParcelDto>>(parcels);

        Expect("list root", string.Join(",", dtos.Select(d => d.Id)), "1,2");
    }

    private void ArrayRoot()
    {
        object parcels = new[] { Parcel(4), Parcel(5) };

        var dtos = mapper.Map<ParcelDto[]>(parcels);

        Expect("array root", string.Join(",", dtos.Select(d => d.Id)), "4,5");
    }

    private void ReadOnlyListRoot()
    {
        object parcels = new List<Parcel> { Parcel(12), Parcel(13) };

        var dtos = mapper.Map<IReadOnlyList<ParcelDto>>(parcels);

        Expect("read-only list root", string.Join(",", dtos.Select(d => d.Id)), "12,13");
    }

    private void DerivedElementsInABaseList()
    {
        object vehicles = new List<Vehicle> { new Car { Label = "car", Doors = 4 } };

        var dtos = mapper.Map<List<VehicleDto>>(vehicles);

        Expect("derived element in a base list", $"{dtos[0].Label}|{dtos[0].Doors}", "car|0");
    }

    private void NullElementRoot()
    {
        object parcels = new List<Parcel?> { Parcel(14), null };

        try
        {
            mapper.Map<List<ParcelDto>>(parcels);
            _failures.Add($"{entryPoint}: null element root did not throw");
        }
        catch (ArgumentNullException)
        {
        }
    }

    private void OntoExistingDestination()
    {
        var existing = new ParcelDto { Id = 0, Label = "old" };

        var result = mapper.Map(Parcel(6), existing);
        var untyped = (ParcelDto)mapper.Map((object)Parcel(11), (object)new ParcelDto());

        Expect("onto existing destination", $"{result.Id}|{result.Label}|{ReferenceEquals(result, existing)}", "6|parcel-6|True");
        Expect("onto existing, untyped", untyped.Id, 11);
    }

    private void OntoExistingRecord()
    {
        var result = mapper.Map<CourierCard>(new Courier { Name = "Bo", Rating = 4 }, new CourierCard());
        Expect("onto existing record", $"{result.Name}|{result.Rating}", "Bo|4");
    }

    private void EnumerableOverload()
    {
        var dtos = mapper.Map<Parcel, ParcelDto>(new List<Parcel> { Parcel(7), Parcel(8) }.AsEnumerable());
        Expect("enumerable overload", string.Join(",", dtos.Select(d => d.Id)), "7,8");
    }

    private void TypedOverload()
    {
        var dto = (ParcelDto)mapper.Map(Parcel(10), typeof(Parcel), typeof(ParcelDto));
        Expect("typed overload", $"{dto.Id}|{dto.Label}", "10|parcel-10");
    }

    private void Expect<T>(string check, T actual, T expected)
    {
        if (!EqualityComparer<T>.Default.Equals(actual, expected))
            _failures.Add($"{entryPoint}: {check} gave '{actual}', expected '{expected}'");
    }
}
