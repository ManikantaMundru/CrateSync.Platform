using CrateSync.Platform.InboundLogistics.Application.Shipments.CreateShipment;
using CrateSync.Platform.InboundLogistics.Application.Shipments.Common;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.InboundLogistics.Tests.Application.CreateShipment;

public sealed class CreateShipmentCommandValidatorTests
{
    private readonly CreateShipmentCommandValidator _validator = new();

    [Fact]
    public async Task Validate_Should_Pass_For_Valid_Command()
    {
        var command = CreateValidCommand();

        var result = await _validator.ValidateAsync(
            command,
            TestContext.Current.CancellationToken);

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task Validate_Should_Fail_When_SupplierId_Is_Empty()
    {
        var command = CreateValidCommand() with
        {
            SupplierId = Guid.Empty
        };

        var result = await _validator.ValidateAsync(
            command,
            TestContext.Current.CancellationToken);

        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public async Task Validate_Should_Fail_When_TrackingNumber_Is_Empty()
    {
        var command = CreateValidCommand() with
        {
            TrackingNumber = string.Empty
        };

        var result = await _validator.ValidateAsync(
            command,
            TestContext.Current.CancellationToken);

        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public async Task Validate_Should_Fail_When_Country_Code_Is_Invalid()
    {
        var command = CreateValidCommand() with
        {
            OriginCountry = "ZAF"
        };

        var result = await _validator.ValidateAsync(
            command,
            TestContext.Current.CancellationToken);

        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public async Task Validate_Should_Reject_An_Invalid_Later_Line()
    {
        var first = new ShipmentLineInput(Guid.NewGuid(), Guid.NewGuid(), "B1", 100, 18m);
        var command = CreateValidCommand() with
        {
            Lines = [first, first with { ExpectedQuantity = 0, BatchCode = "B2" }]
        };

        var result = await _validator.ValidateAsync(command, TestContext.Current.CancellationToken);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(error => error.PropertyName == "Lines[1].ExpectedQuantity");
    }

    [Fact]
    public async Task Validate_Should_Reject_Invalid_Freight_And_Empty_Explicit_Lines()
    {
        var command = CreateValidCommand() with
        {
            Lines = [],
            Freight = new ShipmentFreightDetails(ContainerNumber: new string('X', 51))
        };

        var result = await _validator.ValidateAsync(command, TestContext.Current.CancellationToken);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(error => error.PropertyName == "Lines");
        result.Errors.ShouldContain(error => error.PropertyName == "Freight.ContainerNumber");
    }

    [Fact]
    public async Task Validate_Should_Apply_Cost_And_Packaging_Rules_To_Every_Line()
    {
        var command = CreateValidCommand() with
        {
            Lines =
            [
                new(Guid.NewGuid(), Guid.NewGuid(), "B1", 100, 18m,
                    UnitCost: 250m, Currency: null, FruitsPerPack: 100)
            ]
        };

        var result = await _validator.ValidateAsync(command, TestContext.Current.CancellationToken);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(error =>
            error.ErrorMessage.Contains("either kilograms per pack or fruit count", StringComparison.Ordinal));
        result.Errors.ShouldContain(error =>
            error.ErrorMessage.Contains("Purchase cost and currency", StringComparison.Ordinal));
    }

    private static CreateShipmentCommand CreateValidCommand() =>
        new(
            Guid.NewGuid(),
            "TRACK-001",
            "ZA",
            DateTimeOffset.UtcNow.AddDays(5));
}
