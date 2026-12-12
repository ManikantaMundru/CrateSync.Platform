using CrateSync.Platform.Api.Controllers;
using Microsoft.AspNetCore.Mvc;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class WarehouseTransferRoutingTests
{
    [Fact]
    public void Transition_route_does_not_use_reserved_mvc_action_parameter()
    {
        var method = typeof(InventoryController).GetMethod(nameof(InventoryController.TransitionTransfer));
        method.ShouldNotBeNull();

        var route = method!.GetCustomAttributes(typeof(HttpPatchAttribute), false)
            .Cast<HttpPatchAttribute>()
            .Single();

        route.Template.ShouldBe("transfers/{id:guid}/{operation}");
        method.GetParameters().Any(parameter => parameter.Name == "operation").ShouldBeTrue();
    }
}
