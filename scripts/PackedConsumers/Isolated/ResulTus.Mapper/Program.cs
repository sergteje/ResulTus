// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Mapper;
using System.Linq;
using System.Linq.Expressions;

if (new CustomerMapper().ToDto(new Customer { Id = 42 }).Id != 42)
    throw new InvalidOperationException("Generated mapper failed.");

var existing = new CustomerDto { Id = 1, Local = 7 };
new CustomerMapper().Update(new Customer { Id = 42 }, existing);
if (existing.Id != 42 || existing.Local != 7)
    throw new InvalidOperationException("Generated mapper update failed.");

var settings = new Settings { ImportEnabled = true };
var settingsMapper = new SettingsMapper();
settingsMapper.Update(new SettingsPatch(), settings);
if (settings.ImportEnabled != true)
    throw new InvalidOperationException("Missing conditional update changed the value.");
settingsMapper.Update(new SettingsPatch { HasImportEnabled = true, ImportEnabled = null }, settings);
if (settings.ImportEnabled is not null)
    throw new InvalidOperationException("Present null did not clear the value.");
settingsMapper.Update(new SettingsPatch { HasImportEnabled = true, ImportEnabled = false }, settings);
if (settings.ImportEnabled != false)
    throw new InvalidOperationException("Present value was not assigned.");

var projection = new PackedProjectionMapper().Projection();
var projected = new[] { new PackedProjectionSource { Child = new() { Value = 9 } }, new PackedProjectionSource() }
    .AsQueryable().Select(projection).ToArray();
if (projected[0].Child?.Value != 9 || projected[1].Child is not null
    || projection.Body.NodeType != ExpressionType.MemberInit)
    throw new InvalidOperationException("Nested structural mapper projection failed.");


var reverseMapper = new PackedReverseMapper();
var reverseDto = reverseMapper.ToDto(new PackedReverseCustomer
{
    Number = new(int.MinValue), Note = null, Local = "original",
});
var reverseCustomer = reverseMapper.ToCustomer(reverseDto);
if (reverseDto.Id != int.MinValue || reverseDto.Note is not null
    || reverseCustomer.Number.Value != int.MinValue || reverseCustomer.Note is not null
    || reverseCustomer.Local != "default"
    || reverseMapper.ToCustomer(new PackedReverseDto(int.MaxValue, "memo")).Note != "memo")
{
    throw new InvalidOperationException("Explicit reverse mapping failed.");
}

public sealed class SettingsPatch
{
    public bool HasImportEnabled { get; init; }
    public bool? ImportEnabled { get; init; }
}
public sealed class Settings { public bool? ImportEnabled { get; set; } }
[Mapper, MapStrictSource(true), MapStrictTarget(true)]
public partial class SettingsMapper
{
    [MapCondition("ImportEnabled", "HasImportEnabled")]
    public partial void Update(SettingsPatch source, Settings target);
}

public sealed class Customer { public int Id { get; set; } public int Local { get; set; } }
public sealed class CustomerDto { public int Id { get; set; } public int Local { get; set; } }
[Mapper, MapStrictTarget(true), MapStrictSource(true)]
public partial class CustomerMapper
{
    [MapIgnoreSource("Local"), MapIgnoreTarget("Local")]
    public partial CustomerDto ToDto(Customer source);
    [MapStrictTarget(false), MapIgnoreSource("Local")]
    public partial void Update(Customer source, CustomerDto target);
}

public sealed class PackedProjectionChild { public int Value { get; set; } }
public sealed class PackedProjectionSource { public PackedProjectionChild? Child { get; set; } }
public sealed class PackedProjectionChildDto { public long Value { get; init; } }
public sealed class PackedProjectionTarget { public PackedProjectionChildDto? Child { get; init; } }
[Mapper]
public partial class PackedProjectionMapper
{
    public partial Expression<Func<PackedProjectionSource, PackedProjectionTarget>> Projection();
}

internal readonly record struct PackedReverseNumber(int Value);

internal sealed class PackedReverseCustomer
{
    public PackedReverseNumber Number { get; init; }
    public string? Note { get; init; }
    public string Local { get; init; } = "default";
}

internal sealed record PackedReverseDto(int Id, string? Note);

[Mapper, MapStrictSource(true), MapStrictTarget(true)]
internal partial class PackedReverseMapper
{
    [MapProperty("Number", "Id"), MapIgnoreSource("Local")]
    internal partial PackedReverseDto ToDto(PackedReverseCustomer source);

    [MapProperty("Id", "Number"), MapIgnoreTarget("Local")]
    internal partial PackedReverseCustomer ToCustomer(PackedReverseDto source);

    [MapConverter]
    private static int Encode(PackedReverseNumber source) => source.Value;

    [MapConverter]
    private static PackedReverseNumber Decode(int source) => new(source);
}
