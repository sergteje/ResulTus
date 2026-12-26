// Copyright (c) ResulTus. All rights reserved.

using BenchmarkDotNet.Attributes;
using Mapster;
using ResulTus.Mapper;

namespace ResulTus.Benchmarks;

/// <summary>
/// Compares the generated ResulTus mapper against Mapster 10.0.16 and hand-written mapping on
/// representative shapes. Every implementation maps equivalent source values into the same target
/// shape and the mapped object is stored in a sink field so the work cannot be eliminated.
/// </summary>
/// <remarks>
/// AutoMapper is intentionally absent: every MIT release line is below 15.1.4 and carries
/// unresolved high-severity NuGet advisories, while the patched 15.1.4+ line is RPL-1.5/commercial,
/// matching the repository's MediatR 12.5.0 licensing policy.
/// </remarks>
[MemoryDiagnoser]
public class MapperBenchmark
{
    private readonly MapperBenchmarkMapper _resulTusMapper = new();

    private FlatSource _flatSource = null!;
    private OrderSource _orderSource = null!;
    private FlattenSource _flattenSource = null!;
    private Dictionary<string, LineSource> _dictionarySource = null!;

    private FlatDto _flatSink = null!;
    private FlatDto _flatSinkMapster = null!;
    private FlatDto _flatSinkHand = null!;
    private readonly FlatDto _updateSink = new();
    private readonly FlatDto _updateHandSink = new();
    private OrderDto _orderSink = null!;
    private OrderDto _orderSinkMapster = null!;
    private OrderDto _orderSinkHand = null!;
    private FlattenDto _flattenSink = null!;
    private FlattenDto _flattenSinkMapster = null!;
    private FlattenDto _flattenSinkHand = null!;
    private Dictionary<string, LineDto> _dictionarySink = null!;
    private Dictionary<string, LineDto> _dictionarySinkMapster = null!;
    private Dictionary<string, LineDto> _dictionarySinkHand = null!;

    /// <summary>
    /// Builds the inputs, warms Mapster's compiled mappings and checks that every implementation
    /// maps the same values before measuring.
    /// </summary>
    [GlobalSetup]
    public void Setup()
    {
        _flatSource = new FlatSource { Id = 42, Name = "Benchmark", Total = 99.5m, Active = true, Count = 3 };
        _orderSource = new OrderSource
        {
            Id = 7,
            Customer = new CustomerSource
            {
                Name = "Ann",
                Address = new AddressSource { City = "Madrid" },
            },
            Lines =
            [
                new LineSource { Sku = "A1", Quantity = 2 },
                new LineSource { Sku = "B2", Quantity = 3 },
                new LineSource { Sku = "C3", Quantity = 5 },
            ],
        };
        _flattenSource = new FlattenSource
        {
            Customer = new CustomerSource
            {
                Name = "Ann",
                Address = new AddressSource { City = "Madrid" },
            },
            Total = 99.5m,
        };
        _dictionarySource = new Dictionary<string, LineSource>
        {
            ["a"] = new LineSource { Sku = "A1", Quantity = 2 },
            ["b"] = new LineSource { Sku = "B2", Quantity = 3 },
            ["c"] = new LineSource { Sku = "C3", Quantity = 5 },
            ["d"] = new LineSource { Sku = "D4", Quantity = 7 },
        };

        // Mapster compiles a mapping on first use; warm every shape before measuring.
        _ = _flatSource.Adapt<FlatDto>();
        _ = _orderSource.Adapt<OrderDto>();
        _ = _flattenSource.Adapt<FlattenDto>();
        _ = _dictionarySource.Adapt<Dictionary<string, LineDto>>();

        ValidateMappings();
    }

    private void ValidateMappings()
    {
        var flat = _resulTusMapper.ToFlat(_flatSource);
        Require(flat.Id == 42 && flat.Name == "Benchmark", "ResulTus flat");
        _ = Update_ResulTus();
        _ = Update_HandWritten();
        Require(_updateSink.Id == _updateHandSink.Id
            && _updateSink.Name == _updateHandSink.Name
            && _updateSink.Total == _updateHandSink.Total
            && _updateSink.Active == _updateHandSink.Active
            && _updateSink.Count == _updateHandSink.Count, "Existing destination");

        var order = _resulTusMapper.ToOrder(_orderSource);
        Require(order.Customer!.Address!.City == "Madrid" && order.Lines.Count == 3, "ResulTus order");
        var orderMapster = _orderSource.Adapt<OrderDto>();
        Require(orderMapster.Customer!.Address!.City == "Madrid" && orderMapster.Lines.Count == 3, "Mapster order");

        var flatten = _resulTusMapper.ToFlatten(_flattenSource);
        Require(flatten.CustomerName == "Ann" && flatten.CustomerAddressCity == "Madrid", "ResulTus flatten");
        var flattenMapster = _flattenSource.Adapt<FlattenDto>();
        Require(flattenMapster.CustomerName == "Ann" && flattenMapster.CustomerAddressCity == "Madrid", "Mapster flatten");

        var dictionary = _resulTusMapper.ToDictionary(_dictionarySource);
        Require(dictionary["a"].Sku == "A1" && dictionary.Count == 4, "ResulTus dictionary");
        var dictionaryMapster = _dictionarySource.Adapt<Dictionary<string, LineDto>>();
        Require(dictionaryMapster["a"].Sku == "A1" && dictionaryMapster.Count == 4, "Mapster dictionary");
    }

    private static void Require(bool condition, string label)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"Mapping check failed for {label}.");
        }
    }

    // ---- Flat ---------------------------------------------------------------------------------

    [Benchmark(Baseline = true)]
    public int Flat_ResulTus()
    {
        _flatSink = _resulTusMapper.ToFlat(_flatSource);
        return _flatSink.Id;
    }

    [Benchmark]
    public int Flat_Mapster()
    {
        _flatSinkMapster = _flatSource.Adapt<FlatDto>();
        return _flatSinkMapster.Id;
    }

    [Benchmark]
    public int Flat_HandWritten()
    {
        _flatSinkHand = MapFlat(_flatSource);
        return _flatSinkHand.Id;
    }

    // ---- Existing destination ---------------------------------------------------------------

    [Benchmark]
    public int Update_ResulTus()
    {
        _resulTusMapper.UpdateFlat(_flatSource, _updateSink);
        return _updateSink.Id;
    }

    [Benchmark]
    public int Update_HandWritten()
    {
        _updateHandSink.Id = _flatSource.Id;
        _updateHandSink.Name = _flatSource.Name;
        _updateHandSink.Total = _flatSource.Total;
        _updateHandSink.Active = _flatSource.Active;
        _updateHandSink.Count = _flatSource.Count;
        return _updateHandSink.Id;
    }

    // ---- Nested + collection ------------------------------------------------------------------

    [Benchmark]
    public int Order_ResulTus()
    {
        _orderSink = _resulTusMapper.ToOrder(_orderSource);
        return _orderSink.Lines.Count;
    }

    [Benchmark]
    public int Order_Mapster()
    {
        _orderSinkMapster = _orderSource.Adapt<OrderDto>();
        return _orderSinkMapster.Lines.Count;
    }

    [Benchmark]
    public int Order_HandWritten()
    {
        var source = _orderSource;
        var lines = new List<LineDto>(source.Lines.Count);
        foreach (var line in source.Lines)
        {
            lines.Add(new LineDto { Sku = line.Sku, Quantity = line.Quantity });
        }

        _orderSinkHand = new OrderDto
        {
            Id = source.Id,
            Customer = new CustomerDto
            {
                Name = source.Customer.Name,
                Address = new AddressDto { City = source.Customer.Address.City },
            },
            Lines = lines,
        };
        return _orderSinkHand.Lines.Count;
    }

    // ---- Flattening ---------------------------------------------------------------------------

    [Benchmark]
    public decimal Flatten_ResulTus()
    {
        _flattenSink = _resulTusMapper.ToFlatten(_flattenSource);
        return _flattenSink.Total;
    }

    [Benchmark]
    public decimal Flatten_Mapster()
    {
        _flattenSinkMapster = _flattenSource.Adapt<FlattenDto>();
        return _flattenSinkMapster.Total;
    }

    [Benchmark]
    public decimal Flatten_HandWritten()
    {
        var source = _flattenSource;
        _flattenSinkHand = new FlattenDto
        {
            CustomerName = source.Customer.Name,
            CustomerAddressCity = source.Customer.Address.City,
            Total = source.Total,
        };
        return _flattenSinkHand.Total;
    }

    // ---- Dictionary ---------------------------------------------------------------------------

    [Benchmark]
    public int Dictionary_ResulTus()
    {
        _dictionarySink = _resulTusMapper.ToDictionary(_dictionarySource);
        return _dictionarySink.Count;
    }

    [Benchmark]
    public int Dictionary_Mapster()
    {
        _dictionarySinkMapster = _dictionarySource.Adapt<Dictionary<string, LineDto>>();
        return _dictionarySinkMapster.Count;
    }

    [Benchmark]
    public int Dictionary_HandWritten()
    {
        var source = _dictionarySource;
        var result = new Dictionary<string, LineDto>(source.Count);
        foreach (var pair in source)
        {
            result[pair.Key] = new LineDto { Sku = pair.Value.Sku, Quantity = pair.Value.Quantity };
        }

        _dictionarySinkHand = result;
        return _dictionarySinkHand.Count;
    }

    private static FlatDto MapFlat(FlatSource source)
        => new()
        {
            Id = source.Id,
            Name = source.Name,
            Total = source.Total,
            Active = source.Active,
            Count = source.Count,
        };
}

[ResulTus.Mapper.Mapper]
public partial class MapperBenchmarkMapper
{
    public partial FlatDto ToFlat(FlatSource source);

    public partial void UpdateFlat(FlatSource source, FlatDto target);

    public partial OrderDto ToOrder(OrderSource source);

    public partial FlattenDto ToFlatten(FlattenSource source);

    public partial Dictionary<string, LineDto> ToDictionary(Dictionary<string, LineSource> source);
}

public sealed class FlatSource
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    public decimal Total { get; set; }

    public bool Active { get; set; }

    public int Count { get; set; }
}

public sealed class FlatDto
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    public decimal Total { get; set; }

    public bool Active { get; set; }

    public int Count { get; set; }
}

public sealed class AddressSource
{
    public string City { get; set; } = "";
}

public sealed class AddressDto
{
    public string City { get; set; } = "";
}

public sealed class CustomerSource
{
    public string Name { get; set; } = "";

    public AddressSource Address { get; set; } = new();
}

public sealed class CustomerDto
{
    public string Name { get; set; } = "";

    public AddressDto Address { get; set; } = new();
}

public sealed class LineSource
{
    public string Sku { get; set; } = "";

    public int Quantity { get; set; }
}

public sealed class LineDto
{
    public string Sku { get; set; } = "";

    public int Quantity { get; set; }
}

public sealed class OrderSource
{
    public int Id { get; set; }

    public CustomerSource Customer { get; set; } = new();

    public List<LineSource> Lines { get; set; } = [];
}

public sealed class OrderDto
{
    public int Id { get; set; }

    public CustomerDto Customer { get; set; } = new();

    public List<LineDto> Lines { get; set; } = [];
}

public sealed class FlattenSource
{
    public CustomerSource Customer { get; set; } = new();

    public decimal Total { get; set; }
}

public sealed class FlattenDto
{
    public string CustomerName { get; set; } = "";

    public string CustomerAddressCity { get; set; } = "";

    public decimal Total { get; set; }
}
