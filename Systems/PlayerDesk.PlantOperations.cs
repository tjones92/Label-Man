using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>45 rpm disc compound: compression-molded PVC vinyl vs. injection-molded styrene (cheaper, lighter, more fragile).</summary>
public enum PressMedium { Vinyl, Styrene }

/// <summary>Player-only pressing-plant operations grounded in 1959–1969 custom-pressing economics:
/// - Vault collateral: unpaid plant bills freeze metal fathers/mothers/stampers until cleared (or auctioned on default).
/// - Stamper wear: hydraulic presses wear a stamper after ~1,500–2,000 copies, pulling a fresh stamper from the archived mother.
/// - Regional stamper distribution: duplicate metal stampers shipped to regional plants cut restock lead time and freight.
/// - Bulk 45 rpm tier: 8,000+ runs drop toward Rite Record Productions' $0.09/unit April 1960 Billboard floor.
/// - Styrene vs. PVC vinyl: West Coast/custom styrene saves $0.015/unit at higher scuff risk.
/// Strictly player-only; AI pressing economics stay on LabelPressingEconomics.</summary>
public partial class PlayerDesk {
	public const int Bulk45Threshold = 8000;
	public const float Bulk45VinylRate = 0.07f; // + $0.02 sleeve/label = $0.09/45 (Rite Record Productions, April 1960 Billboard)
	public const float StyreneUnitSavings = 0.015f;
	public const float StyreneDefectRate = 0.02f;       // ~2% cracked/warped defect rate on injection-molded styrene
	public const float StyreneScuffMultiplier = 1.6f;   // fragile styrene scuffs faster in returned cartons
	public const int StamperLifeUnits = 1500;
	public const float FreshStamperFee = 18f;
	public const float RegionalStamperShipCost = 45f;
	public const int RegionalStamperLeadDaysCut = 3;

	/// <summary>True if the pressing plant is holding this title's metal fathers/mothers/stampers in its vault over arrears.</summary>
	public bool PlantVaultFrozen(string recordId) =>
		!string.IsNullOrEmpty(recordId) && secretary?.Account?.Legal?.PlantVaultFrozen?.Contains(recordId) == true;

	private void FreezePlantVault(string recordId) {
		if (string.IsNullOrEmpty(recordId) || secretary?.Account?.Legal == null) return;
		if (!Legal.PlantVaultFrozen.Contains(recordId)) Legal.PlantVaultFrozen.Add(recordId);
	}

	private void ReleasePlantVault(string recordId) {
		if (string.IsNullOrEmpty(recordId) || secretary?.Account?.Legal == null) return;
		Legal.PlantVaultFrozen.Remove(recordId);
	}

	/// <summary>Player-side tiered pressing cost supporting Rite's 8,000+ bulk floor and optional styrene compound.</summary>
	public static float TieredPressingCost(int quantity, bool repress = false, PressMedium medium = PressMedium.Vinyl) {
		int q = Math.Max(0, quantity);
		float vinylRate = q >= Bulk45Threshold ? Bulk45VinylRate : PressVinylPerUnit;
		if (medium == PressMedium.Styrene) vinylRate = Math.Max(0.055f, vinylRate - StyreneUnitSavings);
		return (repress ? 0f : PressLacquerSetup) + PressShipping + q * (vinylRate + PressSleeveLabelPerUnit);
	}

	/// <summary>Quotes a player pressing run applying bulk 8,000+ tier, styrene savings, regional stamper shipping cuts,
	/// and any conviction discount ratio.</summary>
	public float PlayerPressingQuoteWithMedium(int quantity, bool repress = false, PressMedium medium = PressMedium.Vinyl, string recordId = null) {
		float baseVinyl = PressingCost(quantity, repress);
		float quoted = PlayerPressingQuote(quantity, repress);
		float shipMult = repress ? PressShippingMultiplier(recordId) : 1f;
		if (medium == PressMedium.Vinyl && quantity < Bulk45Threshold && shipMult >= 0.999f) return quoted;
		float ratio = baseVinyl > 0f ? quoted / baseVinyl : 1f;
		float tiered = TieredPressingCost(quantity, repress, medium) - PressShipping * (1f - shipMult);
		return Money(Math.Max(0f, tiered) * ratio);
	}

	/// <summary>All US regions available for regional custom stamper distribution (excluding the player's home region).</summary>
	public IEnumerable<(string RegionId, string PlantName, bool Vaulted)> RegionalStamperOptions(string recordId) =>
		new[] { "eastcoast", "greatlakes", "greatplains", "deepsouth", "southwest", "rockies", "westcoast" }
			.Where(r => !string.Equals(r, Label?.homeRegion, StringComparison.Ordinal))
			.Select(r => (r, CustomPresserFor(r), HasRegionalStamper(recordId, r)));

	/// <summary>Extra fresh-stamper charges incurred when a repress pushes past the ~1,500-copy stamper life.</summary>
	public float StamperWearFee(string recordId, int addQuantity) {
		if (addQuantity <= 0 || !HasBeenPressed(recordId)) return 0f;
		int before = StockFor(recordId)?.TotalPressed ?? 0;
		int stampersUsed = (before + addQuantity) / StamperLifeUnits - before / StamperLifeUnits;
		return Math.Max(0, stampersUsed) * FreshStamperFee;
	}

	public bool HasRegionalStamper(string recordId, string regionId) =>
		!string.IsNullOrEmpty(recordId) && !string.IsNullOrEmpty(regionId) &&
		secretary?.Account?.Legal?.RegionalStampers?.TryGetValue(recordId, out var list) == true && list.Contains(regionId);

	public static string CustomPresserFor(string regionId) => regionId switch {
		"eastcoast" => "Presswell Records (Ancora, NJ)",
		"westcoast" => "Monarch Record Mfg. (Los Angeles)",
		"greatlakes" => "Archer Record Pressing (Detroit)",
		"deepsouth" => "Plastic Products (Memphis)",
		"southwest" => "Houston Records",
		"rockies" => "Wakefield Manufacturing (Phoenix)",
		_ => "Rite Record Productions (Cincinnati)"
	};

	/// <summary>Ships a duplicate metal stamper to a regional custom presser to shorten turnaround and cut freight.</summary>
	public bool ShipRegionalStamper(string recordId, string regionId, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!HasBeenPressed(recordId)) { message = "Cut a first run before shipping duplicate stampers."; return false; }
		if (PlantVaultFrozen(recordId)) { message = "The plant is holding that title's metal parts in its vault until arrears are paid."; return false; }
		if (HasRegionalStamper(recordId, regionId)) { message = $"A stamper is already vaulted at {CustomPresserFor(regionId)}."; return false; }
		if (Label.cashReserves < RegionalStamperShipCost) { message = $"Growing and shipping a duplicate stamper costs ${RegionalStamperShipCost:F0}."; return false; }
		if (!DeskSpendMinutes(15)) { message = "There isn't time to arrange it today."; return false; }
		OfficeExpense(RegionalStamperShipCost);
		if (!Legal.RegionalStampers.TryGetValue(recordId, out var list)) Legal.RegionalStampers[recordId] = list = new();
		list.Add(regionId);
		string plant = CustomPresserFor(regionId);
		message = $"Shipped a duplicate stamper of \"{TitleForRecord(recordId)}\" to {plant} (${RegionalStamperShipCost:F0}). Reorders there run faster.";
		AddOfficePaper("Regional stamper shipped", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Days saved on a repress from duplicate regional stampers: 1→3d, 2→5d, 3+→6d (diminishing returns).</summary>
	internal int RegionalStamperDaysSaved(string recordId) {
		if (string.IsNullOrEmpty(recordId) || secretary?.Account?.Legal?.RegionalStampers?.TryGetValue(recordId, out var list) != true || list.Count == 0)
			return 0;
		return list.Count switch { 1 => 3, 2 => 5, _ => 6 };
	}

	/// <summary>Repress plant-shipping multiplier (-20% per vaulted regional stamper, capped at -60%).</summary>
	public float PressShippingMultiplier(string recordId) {
		if (string.IsNullOrEmpty(recordId) || secretary?.Account?.Legal?.RegionalStampers?.TryGetValue(recordId, out var list) != true)
			return 1f;
		return Math.Max(0.40f, 1f - 0.20f * list.Count);
	}

	/// <summary>Carton dispatch freight multiplier when shipping into a region that already vaults a duplicate stamper.</summary>
	public float RegionalStamperFreightMultiplier(string recordId, string regionId) =>
		HasRegionalStamper(recordId, regionId) ? 0.65f : 1f;

	/// <summary>Re-presses of a title whose metal parts were auctioned or frozen fail until the bill is settled.</summary>
	private void ClosePlantVaultOnBill(LegalMatter m) {
		if (m.Kind != MatterKind.UnpaidBill || string.IsNullOrEmpty(m.RecordId)) return;
		if (m.Outcome is MatterOutcome.Paid or MatterOutcome.Settled or MatterOutcome.Won or MatterOutcome.Dropped) {
			ReleasePlantVault(m.RecordId);
		} else if (m.Outcome is MatterOutcome.Lost or MatterOutcome.Default) {
			Note($"The pressing plant auctioned the stock and metal parts of \"{TitleForRecord(m.RecordId)}\" to cover unpaid arrears.");
			GiveUpMaster(m.RecordId);
			ReleasePlantVault(m.RecordId);
		}
	}
}
