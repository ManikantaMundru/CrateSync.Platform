using CrateSync.Platform.Finance.Application.Profitability;
using CrateSync.Platform.InboundLogistics.Application.Shipments.Costing;
using MediatR;

namespace CrateSync.Platform.Api.Orchestration;

// Shared by the Finance API and dashboard so landed-cost and credit rules cannot drift.
public sealed class ProfitabilityReportService(ISender sender)
{
    public async Task<IReadOnlyList<ProfitabilityLine>> GetAsync(SearchProfitabilityQuery query,
        CancellationToken cancellationToken)
    {
        var sales = await sender.Send(query, cancellationToken);
        var costs = new Dictionary<Guid, ShipmentCostingResponse?>();
        var lines = new List<ProfitabilityLine>();
        foreach (var sale in sales)
        {
            if (!sale.ShipmentId.HasValue)
            {
                lines.Add(ProfitabilityCalculator.Calculate(sale, null, null,
                    "Original shipment batch could not be verified."));
                continue;
            }

            var shipmentId = sale.ShipmentId.Value;
            if (!costs.TryGetValue(shipmentId, out var costing))
            {
                var result = await sender.Send(new GetShipmentCostingQuery(shipmentId), cancellationToken);
                costing = result.IsFailure ? null : result.Value;
                costs[shipmentId] = costing;
            }

            var cost = costing?.Lines.SingleOrDefault(x => x.LineId == sale.BatchId);
            lines.Add(ProfitabilityCalculator.Calculate(sale, cost?.EffectiveCostPerAcceptedPackage,
                costing?.Currency, costing?.IsComplete == true ? null : "Shipment costing is incomplete or unavailable."));
        }

        return lines;
    }
}
