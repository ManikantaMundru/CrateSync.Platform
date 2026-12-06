using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace CrateSync.Platform.Inventory.Infrastructure.Persistence.Migrations;

[DbContext(typeof(InventoryDbContext))]
[Migration("20261206123000_ReconcileLegacyInventory")]
public sealed class ReconcileLegacyInventory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Run while all application writers are stopped. Classify entire connected
        // groups only when every historical inflow has a single proven batch.
        migrationBuilder.Sql("""
            DECLARE @Empty uniqueidentifier = '00000000-0000-0000-0000-000000000000';

            SELECT Id, TenantId, WarehouseId, ProductVarietyId, OriginCountry,
                   OnHand, Reserved, Id AS GroupId, CAST(0 AS bit) AS Blocked
            INTO #Legacy
            FROM inventory.InventoryBalances WITH (UPDLOCK, HOLDLOCK)
            WHERE BatchId = @Empty;
            CREATE UNIQUE CLUSTERED INDEX IX_Legacy ON #Legacy(Id);

            -- Only match historical immediate transfers with exactly one out and
            -- one in, identical quantities and matching tenant/variety/origin.
            SELECT a.InventoryBalanceId AS SourceId, z.InventoryBalanceId AS DestinationId,
                   a.ReferenceId
            INTO #Edges
            FROM inventory.StockMovements a
            JOIN inventory.StockMovements z ON z.ReferenceId = a.ReferenceId
                AND z.ReferenceType = 'WarehouseTransfer' AND z.Type = 7
            JOIN #Legacy s ON s.Id = a.InventoryBalanceId
            JOIN #Legacy d ON d.Id = z.InventoryBalanceId
                AND d.TenantId = s.TenantId AND d.ProductVarietyId = s.ProductVarietyId
                AND d.OriginCountry = s.OriginCountry AND d.WarehouseId <> s.WarehouseId
            WHERE a.ReferenceType = 'WarehouseTransfer' AND a.Type = 6
                AND a.OnHandChange < 0 AND z.OnHandChange = -CONVERT(bigint,a.OnHandChange)
                AND a.ReservedChange = 0 AND z.ReservedChange = 0
                AND (SELECT COUNT(*) FROM inventory.StockMovements m
                     JOIN inventory.InventoryBalances mb ON mb.Id=m.InventoryBalanceId
                     WHERE m.ReferenceType='WarehouseTransfer' AND m.ReferenceId=a.ReferenceId
                       AND mb.TenantId=s.TenantId AND m.Type IN (6,7))=2;

            -- Find connected components, including emptied source balances.
            WHILE 1=1
            BEGIN
                ;WITH Links AS (
                    SELECT SourceId AS Id, DestinationId AS OtherId FROM #Edges
                    UNION ALL SELECT DestinationId, SourceId FROM #Edges
                ), Labels AS (
                    SELECT l.Id, MIN(CONVERT(char(36), other.GroupId)) AS Label
                    FROM Links l JOIN #Legacy other ON other.Id=l.OtherId GROUP BY l.Id
                )
                UPDATE b SET GroupId=CONVERT(uniqueidentifier,l.Label)
                FROM #Legacy b JOIN Labels l ON l.Id=b.Id
                WHERE l.Label < CONVERT(char(36),b.GroupId);
                IF @@ROWCOUNT=0 BREAK;
            END;

            SELECT b.Id AS BalanceId, sl.Id AS BatchId, m.Id AS MovementId
            INTO #Proof
            FROM #Legacy b
            JOIN inventory.StockMovements m ON m.InventoryBalanceId=b.Id
                AND m.Type=1 AND m.ReferenceType='ShipmentReceipt'
                AND m.OnHandChange>0 AND m.ReservedChange=0
            JOIN logistics.ShipmentReceipts r ON r.Id=m.ReferenceId
                AND r.WarehouseId=b.WarehouseId AND r.ProductVarietyId=b.ProductVarietyId
                AND r.Quantity=m.OnHandChange
            JOIN logistics.InboundShipments s ON s.Id=r.ShipmentId
                AND s.TenantId=b.TenantId AND s.OriginCountry=b.OriginCountry
            JOIN logistics.InboundShipmentLines sl ON sl.Id=r.ShipmentLineId
                AND sl.ShipmentId=s.Id AND sl.ProductVarietyId=b.ProductVarietyId
            WHERE NULLIF(LTRIM(RTRIM(sl.BatchCode)), '') IS NOT NULL
                AND ((sl.PackSize>0 AND sl.FruitsPerPack IS NULL)
                    OR (sl.PackSize IS NULL AND sl.FruitsPerPack>0))
                AND NOT EXISTS (SELECT 1 FROM inventory.StockMovements duplicate
                    JOIN inventory.InventoryBalances db ON db.Id=duplicate.InventoryBalanceId
                    WHERE db.TenantId=b.TenantId AND duplicate.Type=1
                      AND duplicate.ReferenceType='ShipmentReceipt' AND duplicate.ReferenceId=r.Id
                      AND duplicate.Id<>m.Id);

            -- No reclassification of reservations, adjustments, sales history,
            -- unmatched transfers, or lifecycle transfers referencing legacy stock.
            UPDATE b SET Blocked=1 FROM #Legacy b
            WHERE b.Reserved<>0 OR b.OnHand<0
                OR b.OnHand <> COALESCE((SELECT SUM(CONVERT(bigint,m.OnHandChange))
                    FROM inventory.StockMovements m WHERE m.InventoryBalanceId=b.Id),0)
                OR EXISTS (SELECT 1 FROM inventory.StockReservations rr WHERE rr.InventoryBalanceId=b.Id)
                OR EXISTS (SELECT 1 FROM inventory.StockMovements m WHERE m.InventoryBalanceId=b.Id
                    AND NOT (
                        (m.Type=1 AND EXISTS (SELECT 1 FROM #Proof p WHERE p.MovementId=m.Id))
                        OR (m.Type=6 AND m.ReferenceType='WarehouseTransfer' AND EXISTS (SELECT 1 FROM #Edges e WHERE e.SourceId=b.Id AND e.ReferenceId=m.ReferenceId))
                        OR (m.Type=7 AND m.ReferenceType='WarehouseTransfer' AND EXISTS (SELECT 1 FROM #Edges e WHERE e.DestinationId=b.Id AND e.ReferenceId=m.ReferenceId))
                    ))
                OR EXISTS (SELECT 1 FROM inventory.WarehouseTransfers t
                    WHERE t.TenantId=b.TenantId AND t.ProductVarietyId=b.ProductVarietyId
                      AND t.OriginCountry=b.OriginCountry AND t.BatchId=@Empty
                      AND (t.SourceWarehouseId=b.WarehouseId OR t.DestinationWarehouseId=b.WarehouseId))
                OR EXISTS (SELECT 1 FROM sales.SalesOrders o JOIN sales.SalesOrderLines l ON l.SalesOrderId=o.Id
                    WHERE o.TenantId=b.TenantId AND o.WarehouseId=b.WarehouseId
                      AND l.ProductVarietyId=b.ProductVarietyId AND l.OriginCountry=b.OriginCountry AND l.BatchId=@Empty);

            SELECT b.GroupId, CONVERT(uniqueidentifier,MIN(CONVERT(char(36),p.BatchId))) AS BatchId
            INTO #Candidates
            FROM #Legacy b JOIN #Proof p ON p.BalanceId=b.Id
            GROUP BY b.GroupId
            HAVING COUNT(DISTINCT p.BatchId)=1;

            DELETE c FROM #Candidates c
            WHERE EXISTS (SELECT 1 FROM #Legacy b WHERE b.GroupId=c.GroupId AND b.Blocked=1)
                OR EXISTS (SELECT 1 FROM #Legacy b JOIN inventory.InventoryBalances existing
                    ON existing.TenantId=b.TenantId AND existing.WarehouseId=b.WarehouseId
                    AND existing.ProductVarietyId=b.ProductVarietyId AND existing.OriginCountry=b.OriginCountry
                    AND existing.BatchId=c.BatchId WHERE b.GroupId=c.GroupId);

            UPDATE actual SET BatchId=c.BatchId, BatchCode=l.BatchCode,
                PackWeightKg=l.PackSize, FruitsPerPack=l.FruitsPerPack,
                OriginalReceivedAtUtc=receipt.FirstReceipt
            FROM inventory.InventoryBalances actual
            JOIN #Legacy b ON b.Id=actual.Id
            JOIN #Candidates c ON c.GroupId=b.GroupId
            JOIN logistics.InboundShipmentLines l ON l.Id=c.BatchId
            CROSS APPLY (SELECT MIN(r.ReceivedAtUtc) AS FirstReceipt
                FROM logistics.ShipmentReceipts r WHERE r.ShipmentLineId=c.BatchId AND r.Quantity>0) receipt;

            DROP TABLE #Candidates, #Proof, #Edges, #Legacy;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new System.NotSupportedException("Historical batch reconciliation cannot be reversed safely. Restore a pre-migration backup instead.");
    }
}
