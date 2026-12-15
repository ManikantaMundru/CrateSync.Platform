using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.InboundLogistics.Application.Abstractions;
using CrateSync.Platform.InboundLogistics.Application.Shipments.CreateShipment;
using CrateSync.Platform.InboundLogistics.Application.Shipments.Common;
using CrateSync.Platform.InboundLogistics.Domain.Shipments;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.InboundLogistics.Tests.Application.CreateShipment;

public sealed class CreateShipmentCommandHandlerTests
{
    private readonly IInboundShipmentRepository _repository =
        Substitute.For<IInboundShipmentRepository>();

    private readonly IInboundLogisticsUnitOfWork _unitOfWork =
        Substitute.For<IInboundLogisticsUnitOfWork>();

    private readonly ITenantContext _tenantContext =
        Substitute.For<ITenantContext>();

    private readonly FakeTimeProvider _timeProvider =
        new(new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Handle_Should_Create_Shipment()
    {
        var tenantId = Guid.NewGuid();

        _tenantContext.TenantId.Returns(tenantId);

        _repository
            .TrackingNumberExistsAsync(
                tenantId,
                "TRACK-001",
                TestContext.Current.CancellationToken)
            .Returns(false);

        var handler = new CreateShipmentCommandHandler(
            _repository,
            _unitOfWork,
            _tenantContext,
            _timeProvider);

        var command = new CreateShipmentCommand(
            Guid.NewGuid(),
            "TRACK-001",
            "ZA",
            _timeProvider.GetUtcNow().AddDays(5));

        var result = await handler.Handle(
            command,
            TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBe(Guid.Empty);

        _repository.Received(1)
            .Add(Arg.Is<InboundShipment>(x =>
                x.Id.Value == result.Value &&
                x.TenantId == tenantId));

        await _unitOfWork.Received(1)
            .SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Handle_Should_Save_All_Lines_And_Freight_Once()
    {
        var tenantId = Guid.NewGuid();
        _tenantContext.TenantId.Returns(tenantId);
        var cancellationToken = TestContext.Current.CancellationToken;
        var appleId = Guid.NewGuid();
        var orangeId = Guid.NewGuid();

        var command = new CreateShipmentCommand(
            Guid.NewGuid(), "TRACK-001", "ZA", _timeProvider.GetUtcNow().AddDays(5),
            [
                new(appleId, Guid.NewGuid(), "B1", 1000, null, 2500m, "INR", 100),
                new(appleId, Guid.NewGuid(), "B1", 1000, 18m, 2000m, "INR"),
                new(orangeId, Guid.NewGuid(), "B1", 1300, null, FruitsPerPack: 150)
            ],
            new ShipmentFreightDetails(ContainerNumber: "TEST-123", VesselName: "Test vessel"));

        var handler = new CreateShipmentCommandHandler(
            _repository, _unitOfWork, _tenantContext, _timeProvider);

        var result = await handler.Handle(command, cancellationToken);

        result.IsSuccess.ShouldBeTrue();
        _repository.Received(1).Add(Arg.Is<InboundShipment>(shipment =>
            shipment.TenantId == tenantId &&
            shipment.Id.Value == result.Value &&
            shipment.Lines.Count == 3 &&
            shipment.Lines.All(line => line.BatchCode.Value == "B1") &&
            shipment.ContainerNumber == "TEST-123" &&
            shipment.VesselName == "Test vessel"));
        await _unitOfWork.Received(1).SaveChangesAsync(cancellationToken);
    }

    [Fact]
    public async Task Handle_Should_Not_Save_Header_Or_Lines_When_A_Later_Line_Is_Duplicate()
    {
        var tenantId = Guid.NewGuid();
        _tenantContext.TenantId.Returns(tenantId);
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = new ShipmentLineInput(Guid.NewGuid(), Guid.NewGuid(), "B1", 100, 18m);
        var command = new CreateShipmentCommand(
            Guid.NewGuid(), "TRACK-001", "ZA", _timeProvider.GetUtcNow().AddDays(5),
            [first, first with { BatchCode = " b1 " }]);

        var handler = new CreateShipmentCommandHandler(
            _repository, _unitOfWork, _tenantContext, _timeProvider);

        var result = await handler.Handle(command, cancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("InboundLogistics.Shipment.DuplicateBatchForVariety");
        _repository.DidNotReceive().Add(Arg.Any<InboundShipment>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_Fail_When_Tracking_Number_Already_Exists()
    {
        var tenantId = Guid.NewGuid();

        _tenantContext.TenantId.Returns(tenantId);

        _repository
            .TrackingNumberExistsAsync(
                tenantId,
                "TRACK-001",
                TestContext.Current.CancellationToken)
            .Returns(true);

        var handler = new CreateShipmentCommandHandler(
            _repository,
            _unitOfWork,
            _tenantContext,
            _timeProvider);

        var command = new CreateShipmentCommand(
            Guid.NewGuid(),
            "TRACK-001",
            "ZA",
            _timeProvider.GetUtcNow().AddDays(5));

        var result = await handler.Handle(
            command,
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();

        _repository.DidNotReceive()
            .Add(Arg.Any<InboundShipment>());

        await _unitOfWork.DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
