using System;
using System.Collections.Generic;
using System.Linq;

// ============================================================================================
// "They take the masters" (SimTools/PeriodPaperworkDirective.md section 3). While the agreement runs, the player goes on
// selling the records it covers but can't lease or sell their masters. When it runs out, those masters are the distributor's.
//
// Player only, and no draws. What the clause covers, that the distributor pays cost for the copies left, and that a
// distributor that goes under loses its claim are authored.
// ============================================================================================
public partial class PlayerDesk {
	/// <summary>This master goes to the distributor when the agreement ends, so it isn't the player's to lease or sell.</summary>
	public bool MasterPledged(string recordId) => Label?.activeDeal is { ownsMasters: true } deal && deal.CoversRecord(recordId);

	/// <summary>Records the distributor will own when the agreement runs out.</summary>
	public IEnumerable<string> PledgedMasterIds => Label?.activeDeal is { ownsMasters: true } deal
		? deal.coveredRecordIds.Where(id => !IsMasterOut(id)).OrderBy(id => id, StringComparer.Ordinal) : Enumerable.Empty<string>();

	/// <summary>The agreement has run out: its masters clause is carried out.</summary>
	private void HandOverPledgedMasters(DistributionDeal deal) {
		if (deal is not { ownsMasters: true } || DistributorOf(deal.distributorId) is not { IsActive: true } firm) return;
		int day = TodayIndex(), copies = 0;
		float stock = 0f;
		var titles = new List<string>();
		foreach (string id in deal.coveredRecordIds.Where(id => !IsMasterOut(id)).OrderBy(id => id, StringComparer.Ordinal).ToList()) {
			if (RecordOrMaster(id) is not { } record) continue;
			string title = TitleForRecord(id);
			var artist = ArtistManager.Instance?.GetArtist(record.artistId);
			var taken = new MasterDeal {
				Id = $"md-{id}-{day}-{++masterOrdinal}", BuyerLabelId = firm.labelId, BuyerName = firm.labelName, RecordId = id, Title = title,
				ArtistId = record.artistId, ArtistName = artist?.stageName ?? record.artistName, PickedUp = true, SignedDay = day,
				Terms = new MasterDealTerms { Kind = MasterDealKind.Sale, Why = "the distribution agreement" },
			};
			var (left, value) = HandOverStock(id);
			taken.StockCopies = left; taken.StockValue = value;
			if (value > 0f) taken.Add(day, MasterLedgerKind.Stock, value, left);
			copies += left; stock += value;
			if (ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == id) is { } runtime) {
				CreditRenown(renownCredits, runtime);
				CompetitorManager.Instance.TransferRecordToLabel(runtime, firm, taken.Id);
			}
			StartDealTerm(taken, day);
			masterDeals.Add(taken);
			masterOffers.RemoveAll(o => o.RecordId == id);
			masterPostings.RemoveAll(p => p.RecordId == id);
			titles.Add($"“{title}”");
		}
		if (titles.Count == 0) return;
		if (stock > 0f) {
			CompetitorManager.Instance.RecordExpense(firm, stock);
			PayByCheck(firm.labelId, firm.labelName, firm.homeCityId, stock, "stock on hand, end of agreement");
		}
		string text = $"{firm.labelName} keeps the {(titles.Count == 1 ? "master" : "masters")} under the agreement: {string.Join(", ", titles)}." +
			(stock > 0f ? $" They pay ${stock:N2} for the {copies:N0} copies you had left{(stock > copies * MasterStockPerCopy + .01f ? " and the runs at the plant" : "")}." : "");
		AddOfficePaper("Masters turned over", text);
		Note(text);
	}
}
