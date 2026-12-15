using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.Api.IntegrationTests.Infrastructure;
using CrateSync.Platform.Api.Requests.InboundShipments;
using CrateSync.Platform.Api.Responses.InboundShipments;
using CrateSync.Platform.InboundLogistics.Application.Shipments.GetShipment;
using CrateSync.Platform.InboundLogistics.Domain.Shipments;
using CrateSync.Platform.InboundLogistics.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Journeys;

[Collection(ApiIntegrationCollection.Name)]
public sealed class InboundReceiptJourneyTests(
    CustomWebApplicationFactory factory)
{
    [Fact]
    public async Task InboundShipment_ShouldSplitPortDeliveriesAcrossWarehouses()
    {
        await factory.ResetAsync();

        using var client = factory.CreateClient();

        var warehouseAId = await JourneyTestData.CreateWarehouseAsync(factory);
        var warehouseBId = await JourneyTestData.CreateWarehouseAsync(factory);
        var (productId, productVarietyId) = await JourneyTestData.CreateProductAsync(factory);

        var createResponse =
            await client.PostAsJsonAsync(
                "/api/InboundShipment",
                new CreateInboundShipmentRequest(
                    Guid.NewGuid(),
                    $"TRACK-{Guid.NewGuid():N}",
                    "ZA",
                    DateTimeOffset.UtcNow.AddDays(5)));

        createResponse.StatusCode.ShouldBe(
            HttpStatusCode.Created);

        var shipmentId =
            (await createResponse.Content
                .ReadFromJsonAsync<CreateInboundShipmentResponse>())!
            .Id;

        var addLineResponse =
            await client.PostAsJsonAsync(
                $"/api/InboundShipment/{shipmentId}/lines",
                new AddShipmentLineRequest(
                    productId,
                    productVarietyId,
                    $"BATCH-{Guid.NewGuid():N}",
                    40,
                    18m,
                    250m,
                    "ZAR"));

        addLineResponse.StatusCode.ShouldBe(
            HttpStatusCode.Created);

        var lineId =
            (await addLineResponse.Content
                .ReadFromJsonAsync<AddShipmentLineResponse>())!
            .Id;

        (await client.PatchAsync(
            $"/api/InboundShipment/{shipmentId}/ship",
            null)).EnsureSuccessStatusCode();

        (await client.PatchAsync(
            $"/api/InboundShipment/{shipmentId}/arrive",
            null)).EnsureSuccessStatusCode();

        var clearanceResponse =
            await client.PostAsJsonAsync(
                $"/api/InboundShipment/{shipmentId}/clearance-events",
                new RecordClearanceEventRequest(
                    ClearanceAuthority.Customs,
                    "Cleared",
                    "BOE-001",
                    "Cleared for warehouse dispatch"));

        clearanceResponse.StatusCode.ShouldBe(
            HttpStatusCode.Created);

        var deliveryAId =
            await CreateDeliveryAsync(
                client,
                shipmentId,
                warehouseAId,
                lineId,
                15,
                "TRUCK-A");

        var deliveryBId =
            await CreateDeliveryAsync(
                client,
                shipmentId,
                warehouseBId,
                lineId,
                25,
                "TRUCK-B");

        (await client.PatchAsync(
            $"/api/InboundShipment/{shipmentId}/warehouse-deliveries/{deliveryAId}/dispatch",
            null)).EnsureSuccessStatusCode();

        (await client.PatchAsync(
            $"/api/InboundShipment/{shipmentId}/warehouse-deliveries/{deliveryBId}/dispatch",
            null)).EnsureSuccessStatusCode();

        var beforeDelivery = await client.GetFromJsonAsync<ShipmentResponse>($"/api/InboundShipment/{shipmentId}");
        var allocationA = beforeDelivery!.Deliveries!.Single(d => d.Id == deliveryAId).Allocations.Single().Id;
        var allocationB = beforeDelivery.Deliveries!.Single(d => d.Id == deliveryBId).Allocations.Single().Id;
        var inspectionA = new[] { new { allocationId = allocationA, accepted = 12, damaged = 2, missing = 1, remarks = "Damaged and missing packages" } };
        var inspectionB = new[] { new { allocationId = allocationB, accepted = 25, damaged = 0, missing = 0, remarks = (string?)null } };
        var premature = await client.PatchAsJsonAsync(
            $"/api/InboundShipment/{shipmentId}/warehouse-deliveries/{deliveryAId}/receive", inspectionA);
        premature.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        foreach (var deliveryId in new[] { deliveryAId, deliveryBId })
            (await client.PatchAsync(
                $"/api/InboundShipment/{shipmentId}/warehouse-deliveries/{deliveryId}/deliver",
                null)).EnsureSuccessStatusCode();

        var delivered = await client.GetFromJsonAsync<ShipmentResponse>(
            $"/api/InboundShipment/{shipmentId}");
        delivered.ShouldNotBeNull();
        delivered.Deliveries!.ShouldAllBe(x => x.Status == "DeliveredToWarehouse");
        delivered.Lines.Single().ReceivedQuantity.ShouldBe(0);
        delivered.Receipts!.ShouldBeEmpty();

        (await client.PatchAsJsonAsync(
            $"/api/InboundShipment/{shipmentId}/warehouse-deliveries/{deliveryAId}/receive",
            inspectionA)).EnsureSuccessStatusCode();

        (await client.PatchAsJsonAsync(
            $"/api/InboundShipment/{shipmentId}/warehouse-deliveries/{deliveryBId}/receive",
            inspectionB)).EnsureSuccessStatusCode();

        var shipment =
            await client.GetFromJsonAsync<ShipmentResponse>(
                $"/api/InboundShipment/{shipmentId}");

        shipment.ShouldNotBeNull();
        shipment.Status.ShouldBe("ReceivedWithDiscrepancies");
        shipment.Lines.Single().AccountedQuantity.ShouldBe(40);
        shipment.Lines.Single().RemainingQuantity.ShouldBe(0);
        shipment.Lines.Single().ReceivedQuantity.ShouldBe(37);
        shipment.Deliveries.ShouldNotBeNull();
        shipment.Deliveries.Count.ShouldBe(2);
        shipment.Deliveries.ShouldAllBe(
            x => x.Status == "Received");

        var inspected = shipment.Deliveries.Single(d => d.Id == deliveryAId).Allocations.Single();
        inspected.AcceptedQuantity.ShouldBe(12);
        inspected.DamagedQuantity.ShouldBe(2);
        inspected.MissingQuantity.ShouldBe(1);
        shipment.Receipts.ShouldNotBeNull();
        shipment.Receipts.Count.ShouldBe(2);
        shipment.Receipts.ShouldContain(
            x =>
                x.WarehouseId == warehouseAId &&
                x.DeliveryId == deliveryAId &&
                x.Quantity == 12);
        shipment.Receipts.ShouldContain(
            x =>
                x.WarehouseId == warehouseBId &&
                x.DeliveryId == deliveryBId &&
                x.Quantity == 25);

        var stockA =
            await JourneyTestData.GetStockAsync(
                client,
                warehouseAId,
                productVarietyId, batchId: lineId);

        stockA.OnHand.ShouldBe(12);
        stockA.BatchId.ShouldBe(lineId);
        stockA.PackWeightKg.ShouldBe(18m);

        var stockB =
            await JourneyTestData.GetStockAsync(
                client,
                warehouseBId,
                productVarietyId, batchId: lineId);

        stockB.OnHand.ShouldBe(25);
        stockB.BatchId.ShouldBe(lineId);
        stockB.PackWeightKg.ShouldBe(18m);
    }

    [Fact]
    public async Task InboundShipment_ShouldAllowSharedBatchCodeAcrossVarieties()
    {
        await factory.ResetAsync();
        using var client = factory.CreateClient();

        var (appleId, appleVarietyId) = await JourneyTestData.CreateProductAsync(factory);
        var (orangeId, orangeVarietyId) = await JourneyTestData.CreateProductAsync(factory);

        var created = await client.PostAsJsonAsync("/api/InboundShipment",
            new CreateInboundShipmentRequest(Guid.NewGuid(), $"TRACK-{Guid.NewGuid():N}",
                "ZA", DateTimeOffset.UtcNow.AddDays(5)));
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var shipmentId = (await created.Content.ReadFromJsonAsync<CreateInboundShipmentResponse>())!.Id;
        var path = $"/api/InboundShipment/{shipmentId}/lines";

        var first = new AddShipmentLineRequest(appleId, appleVarietyId, "B1", 1000, null, 2500m, "INR", 100);
        var second = new AddShipmentLineRequest(orangeId, orangeVarietyId, "B1", 1300, null, 1500m, "INR", 150);

        (await client.PostAsJsonAsync(path, first)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await client.PostAsJsonAsync(path, second)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await client.PostAsJsonAsync(path, first)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var shipment = await client.GetFromJsonAsync<ShipmentResponse>($"/api/InboundShipment/{shipmentId}");
        shipment.ShouldNotBeNull();
        shipment.Lines.Count.ShouldBe(2);
    }

    [Fact]
    public async Task InboundShipment_ShouldCreateHeaderLinesAndFreightInOneRequest()
    {
        await factory.ResetAsync();
        using var client = factory.CreateClient();
        var (appleId, appleVarietyId) = await JourneyTestData.CreateProductAsync(factory);
        var (orangeId, orangeVarietyId) = await JourneyTestData.CreateProductAsync(factory);

        var request = new CreateInboundShipmentRequest(
            Guid.NewGuid(), $"TRACK-{Guid.NewGuid():N}", "ZA", DateTimeOffset.UtcNow.AddDays(5),
            [
                new(appleId, appleVarietyId, "B1", 1000, null, 2500m, "INR", 100),
                new(appleId, appleVarietyId, "B2", 500, 18m),
                new(orangeId, orangeVarietyId, "B1", 1300, null, 1500m, "INR", 150)
            ],
            new CreateShipmentFreightRequest(ContainerNumber: "TEST-001", VesselName: "Test vessel"));

        var created = await client.PostAsJsonAsync("/api/InboundShipment", request);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var shipmentId = (await created.Content.ReadFromJsonAsync<CreateInboundShipmentResponse>())!.Id;

        var shipment = await client.GetFromJsonAsync<ShipmentResponse>($"/api/InboundShipment/{shipmentId}");
        shipment.ShouldNotBeNull();
        shipment.Lines.Count.ShouldBe(3);
        shipment.Lines.Select(line => line.Id).Distinct().Count().ShouldBe(3);
        shipment.ContainerNumber.ShouldBe("TEST-001");
        shipment.VesselName.ShouldBe("Test vessel");
        shipment.Lines.Single(line => line.BatchCode == "B2").PackSizeKg.ShouldBe(18m);
        var appleLine = shipment.Lines.Single(line => line.ProductVarietyId == appleVarietyId && line.BatchCode == "B1");
        appleLine.FruitsPerPack.ShouldBe(100);
        appleLine.UnitCost.ShouldBe(2500m);
        appleLine.Currency.ShouldBe("INR");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InboundShipment_ShouldNotSavePartialDraftWhenLaterLineFails(bool duplicate)
    {
        await factory.ResetAsync();
        using var client = factory.CreateClient();
        var (productId, varietyId) = await JourneyTestData.CreateProductAsync(factory);
        var first = new AddShipmentLineRequest(productId, varietyId, "B1", 100, 18m);
        var second = duplicate
            ? first with { BatchCode = " b1 " }
            : first with { BatchCode = "B2", ExpectedQuantity = 0 };
        var reference = $"TRACK-{Guid.NewGuid():N}";

        var response = await client.PostAsJsonAsync("/api/InboundShipment",
            new CreateInboundShipmentRequest(Guid.NewGuid(), reference, "ZA",
                DateTimeOffset.UtcNow.AddDays(5), [first, second]));

        response.StatusCode.ShouldBe(duplicate ? HttpStatusCode.Conflict : HttpStatusCode.BadRequest);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InboundLogisticsDbContext>();
        (await db.InboundShipments.AnyAsync(shipment =>
            shipment.TenantId == factory.TenantId &&
            shipment.TrackingNumber == new TrackingNumber(reference))).ShouldBeFalse();
    }

    [Fact]
    public async Task InboundShipment_ShouldRejectCostsWithoutPermissionBeforeSaving()
    {
        await factory.ResetAsync();
        using var restrictedFactory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<ICurrentTenantAccessService>();
                services.AddSingleton<ICurrentTenantAccessService>(
                    new TestCurrentTenantAccessService { AllowCosts = false });
            });
        });
        using var client = restrictedFactory.CreateClient();

        var (productId, varietyId) = await JourneyTestData.CreateProductAsync(factory);
        var line = new AddShipmentLineRequest(productId, varietyId, "B1", 100, 18m, 250m, "INR");
        var command = new CreateInboundShipmentRequest(Guid.NewGuid(),
            $"TRACK-{Guid.NewGuid():N}", "ZA", DateTimeOffset.UtcNow.AddDays(5), [line]);

        (await client.PostAsJsonAsync("/api/InboundShipment", command))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // The same reference must still be available for a permitted no-cost draft.
        (await client.PostAsJsonAsync("/api/InboundShipment",
            command with { Lines = [line with { UnitCost = null, Currency = null }] }))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private static async Task<Guid> CreateDeliveryAsync(
        HttpClient client,
        Guid shipmentId,
        Guid warehouseId,
        Guid lineId,
        int quantity,
        string vehicleNumber)
    {
        var response =
            await client.PostAsJsonAsync(
                $"/api/InboundShipment/{shipmentId}/warehouse-deliveries",
                new CreateWarehouseDeliveryRequest(
                    warehouseId,
                    "Fruit Logistics",
                    "Test Driver",
                    "+27 82 000 0000",
                    vehicleNumber,
                    "Cape Town Port",
                    $"Warehouse {warehouseId}",
                    $"DLV-{Guid.NewGuid():N}",
                    null,
                    [
                        new CreateWarehouseDeliveryAllocationRequest(
                            lineId,
                            quantity)
                    ]));

        response.StatusCode.ShouldBe(
            HttpStatusCode.Created);

        var result =
            await response.Content
                .ReadFromJsonAsync<DeliveryCreatedResponse>();

        result.ShouldNotBeNull();
        return result.Id;
    }

    private sealed record DeliveryCreatedResponse(Guid Id);
}
