using Microsoft.EntityFrameworkCore;
using MiniPlm.Api.Domain.Entities;
using MiniPlm.Api.Domain.Enums;

namespace MiniPlm.Api.Data;

/// <summary>
/// Seeds a realistic multi-level Electric Vehicle (EV) Powertrain BOM
/// including a Diamond DAG (M8 Titanium Bolt reused across two sub-assemblies)
/// and a pending Engineering Change Request so interviewers can demo immediately.
/// </summary>
public static class DbSeeder
{
    public static async Task SeedAsync(PlmDbContext db)
    {
        await db.Database.EnsureCreatedAsync();

        if (await db.Parts.AnyAsync())
        {
            return;
        }

        var now = DateTime.UtcNow;

        Part MakePart(string num, string name, string desc, PartType type, LifecycleStatus status,
            decimal cost, decimal weight, string uom, string rev = "v1.0")
        {
            var part = new Part
            {
                PartNumber = num,
                Name = name,
                Description = desc,
                Type = type,
                Status = status,
                CurrentRevision = rev,
                UnitCost = cost,
                WeightKg = weight,
                UnitOfMeasure = uom,
                CreatedAtUtc = now.AddDays(-10),
                UpdatedAtUtc = now.AddDays(-2)
            };

            part.Revisions.Add(new PartRevision
            {
                RevisionCode = "v1.0",
                NameSnapshot = name,
                DescriptionSnapshot = desc,
                UnitCostSnapshot = cost,
                WeightKgSnapshot = weight,
                ChangeSummary = "Initial engineering baseline",
                Author = "Bhumika Pise",
                CreatedAtUtc = now.AddDays(-10)
            });

            return part;
        }

        // Level 0: Top-level product assembly
        var evPowertrain = MakePart("ASM-1001", "EV Powertrain System",
            "Complete electric vehicle propulsion assembly (battery, drive unit, inverter).",
            PartType.Assembly, LifecycleStatus.Released, 12000m, 18.5m, "unit");

        // Level 1: Major sub-assemblies
        var batteryPack = MakePart("ASM-1002", "Li-Ion Battery Pack 60kWh",
            "Modular thermal-managed 400V traction battery pack.",
            PartType.Assembly, LifecycleStatus.Released, 8500m, 14.0m, "unit");

        var driveUnit = MakePart("ASM-1003", "Permanent Magnet Drive Unit",
            "Integrated e-motor and single-speed reduction gearbox.",
            PartType.Assembly, LifecycleStatus.InReview, 6200m, 9.5m, "unit");

        var inverter = MakePart("ASM-1004", "SiC Traction Inverter",
            "Silicon Carbide DC-AC inverter with liquid cooling plate.",
            PartType.Assembly, LifecycleStatus.InDesign, 3500m, 3.2m, "unit");

        // Level 2: Components & Raw Materials
        var cellModule = MakePart("CMP-2001", "Battery Cell Module (12S)",
            "12-series cylindrical NMC lithium cell module with busbars.",
            PartType.Component, LifecycleStatus.Released, 22500m, 26.5m, "pcs");

        var bmsBoard = MakePart("CMP-2002", "Battery Management PCB (BMS)",
            "ISO 26262 compliant cell monitoring and balancing controller.",
            PartType.Component, LifecycleStatus.Released, 7800m, 0.85m, "pcs");

        var statorCore = MakePart("CMP-2003", "Copper Hairpin Stator",
            "High-efficiency wound stator for 150kW permanent magnet motor.",
            PartType.Component, LifecycleStatus.InReview, 18400m, 19.2m, "pcs");

        var gearbox = MakePart("CMP-2004", "Helical Reduction Gearbox",
            "Precision 9.1:1 single-stage aluminum-housed reduction gearset.",
            PartType.Component, LifecycleStatus.InDesign, 14200m, 16.4m, "pcs");

        var igbtModule = MakePart("CMP-2005", "SiC Power MOSFET Module",
            "800V half-bridge silicon carbide switching module.",
            PartType.Component, LifecycleStatus.Released, 9600m, 0.65m, "pcs");

        // Shared component creating a Diamond DAG (used in both Battery Pack AND Drive Unit!)
        var titaniumBolt = MakePart("CMP-2006", "M8 High-Tensile Bolt (Ti)",
            "Corrosion-resistant Grade-5 titanium flange fastener.",
            PartType.Component, LifecycleStatus.Released, 185m, 0.04m, "pcs");

        var thermalPaste = MakePart("RAW-3001", "Thermal Interface Compound",
            "High-conductivity silicone-free cooling compound.",
            PartType.RawMaterial, LifecycleStatus.Released, 420m, 0.25m, "kg");

        var allParts = new[]
        {
            evPowertrain, batteryPack, driveUnit, inverter,
            cellModule, bmsBoard, statorCore, gearbox, igbtModule,
            titaniumBolt, thermalPaste
        };

        db.Parts.AddRange(allParts);
        await db.SaveChangesAsync();

        // Multi-level BOM edges (includes Diamond DAG via CMP-2006 & RAW-3001)
        var edges = new[]
        {
            // EV Powertrain children
            new BomEdge { ParentPartId = evPowertrain.Id, ChildPartId = batteryPack.Id, Quantity = 1, ReferenceNote = "Underbody Chassis" },
            new BomEdge { ParentPartId = evPowertrain.Id, ChildPartId = driveUnit.Id, Quantity = 1, ReferenceNote = "Rear Axle Mount" },
            new BomEdge { ParentPartId = evPowertrain.Id, ChildPartId = inverter.Id, Quantity = 1, ReferenceNote = "Top Motor Bay" },

            // Battery Pack children
            new BomEdge { ParentPartId = batteryPack.Id, ChildPartId = cellModule.Id, Quantity = 4, ReferenceNote = "4-Module Series" },
            new BomEdge { ParentPartId = batteryPack.Id, ChildPartId = bmsBoard.Id, Quantity = 1, ReferenceNote = "Master Controller" },
            new BomEdge { ParentPartId = batteryPack.Id, ChildPartId = titaniumBolt.Id, Quantity = 16, ReferenceNote = "Enclosure Seal" },
            new BomEdge { ParentPartId = batteryPack.Id, ChildPartId = thermalPaste.Id, Quantity = 2, ReferenceNote = "Cold Plate Interface" },

            // Drive Unit children
            new BomEdge { ParentPartId = driveUnit.Id, ChildPartId = statorCore.Id, Quantity = 1, ReferenceNote = "Motor Housing" },
            new BomEdge { ParentPartId = driveUnit.Id, ChildPartId = gearbox.Id, Quantity = 1, ReferenceNote = "Output Flange" },
            new BomEdge { ParentPartId = driveUnit.Id, ChildPartId = titaniumBolt.Id, Quantity = 12, ReferenceNote = "Casing Torque Bolts" },

            // Inverter children
            new BomEdge { ParentPartId = inverter.Id, ChildPartId = igbtModule.Id, Quantity = 3, ReferenceNote = "3-Phase Bridge" },
            new BomEdge { ParentPartId = inverter.Id, ChildPartId = thermalPaste.Id, Quantity = 1, ReferenceNote = "Heatsink Base" }
        };

        db.BomEdges.AddRange(edges);

        // Seed 2 realistic Engineering Change Requests (1 Pending, 1 Approved example)
        db.ChangeRequests.AddRange(
            new ChangeRequest
            {
                EcrNumber = "ECR-2026-001",
                PartId = titaniumBolt.Id,
                Title = "Switch M8 bolt coating to zinc-nickel alloy",
                Reason = "Improves salt-spray corrosion resistance by 2x while reducing unit cost by ₹35 per fastener across all assemblies.",
                RequestedBy = "Ananya Deshmukh",
                Priority = ChangePriority.High,
                Status = ChangeRequestStatus.Pending,
                ProposedUnitCost = 150m,
                ProposedDescription = "Corrosion-resistant zinc-nickel coated Grade-5 flange fastener (updated per ECR-2026-001).",
                CreatedAtUtc = now.AddDays(-1)
            },
            new ChangeRequest
            {
                EcrNumber = "ECR-2026-002",
                PartId = bmsBoard.Id,
                Title = "Upgrade BMS firmware thermal cutoff threshold",
                Reason = "Prevent premature derating during Pune summer ambient temperature peaks (>45°C).",
                RequestedBy = "Rohan Kulkarni",
                Priority = ChangePriority.Medium,
                Status = ChangeRequestStatus.Pending,
                ProposedUnitCost = 8150m,
                ProposedWeightKg = 0.88m,
                CreatedAtUtc = now.AddHours(-8)
            }
        );

        // Initial Digital Thread audit entries
        db.AuditLogs.AddRange(
            new AuditLog
            {
                EntityType = "Part",
                EntityId = evPowertrain.Id,
                EntityCode = evPowertrain.PartNumber,
                Action = "BASELINE_RELEASED",
                Details = "Seeded EV Powertrain System (ASM-1001) v1.0 baseline in Released state.",
                PerformedBy = "System Seeder",
                TimestampUtc = now.AddDays(-10)
            },
            new AuditLog
            {
                EntityType = "BOM",
                EntityId = evPowertrain.Id,
                EntityCode = evPowertrain.PartNumber,
                Action = "BOM_INITIALIZED",
                Details = "Linked 11 parts across 3 hierarchy levels with shared fastener DAG edges (CMP-2006, RAW-3001).",
                PerformedBy = "System Seeder",
                TimestampUtc = now.AddDays(-9)
            },
            new AuditLog
            {
                EntityType = "ECR",
                EntityId = 1,
                EntityCode = "ECR-2026-001",
                Action = "ECR_SUBMITTED",
                Details = "Pending High-priority ECR on CMP-2006 (affects 2 sub-assemblies + EV Powertrain).",
                PerformedBy = "Ananya Deshmukh",
                TimestampUtc = now.AddDays(-1)
            }
        );

        await db.SaveChangesAsync();
    }
}
