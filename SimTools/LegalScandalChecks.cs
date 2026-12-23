using System;
using System.Linq;
using Godot;

/// <summary>LegalDepartmentDesign.md slice 6: a banned record can lose or gain and you choose whether to stand by it; loose talk,
/// the government after a real bust, counterfeits and a short-paying house. Prints LEGAL_SCANDAL_CHECKS_PASS / _FAIL.</summary>
public partial class LegalScandalChecks : LegalCheckBase {
	protected override string Tag => "LEGAL_SCANDAL_CHECKS";
	private float Sells(string id, string region) => PlayerDesk.LegalDemand(Rec(id).baseRecord, region);

	protected override void Run() {
		desk.Legal.Since = Today - 400;
		var act = Sign(0, a => a.members.Count > 0 && !desk.MinorsOf(a).Any());
		var regions = ChartManager.Instance.GetAllRegions().Select(r => r.regionId).ToList();

		// A clean title is never banned; a strong one sometimes is
		Release(act, "ban_clean", "Sunday Picnic", 60000);
		for (int i = 0; i < 6; i++) Release(act, $"ban_{i}", "Spend the Night " + (i + 1), 60000);
		foreach (var rec in desk.ReleasedRecords) foreach (var market in rec.regionalData.Values) market.awareness = .3f;
		Days(14);
		foreach (var rec in desk.ReleasedRecords) foreach (var market in rec.regionalData.Values) market.awareness = Math.Max(market.awareness, .3f);
		Check(desk.Legal.Bans.Count is > 0 and < 6 && desk.BanOn("ban_clean") == null, $"{desk.Legal.Bans.Count} of six records with that title were banned, and the clean one never");
		var ban = desk.Legal.Bans[0];
		string id = ban.RecordId;
		string shut = ban.Regions[0], open = regions.First(r => !desk.Legal.Bans.Any(b => b.RecordId == id && b.Regions.Contains(r)));
		Check(ban.Evidence.Contains("title") && Sells(id, shut) < .6f && Sells(id, open) > 1f, $"{ban.By} in {desk.BanPlaces(ban)}: {ban.Evidence}. Half the sales gone there, {Sells(id, open) - 1f:P1} more elsewhere");
		Check(Sells("ban_clean", shut) == 1f, "and nothing else of yours is touched");
		Morning();
		Keep();
		Check(desk.StandByRecord(id, out message) && Sells(id, open) > 1f + ban.Curiosity * .9f && Sells(id, shut) < .6f, "STAND BY IT: " + message);
		float gain = regions.Average(r => Sells(id, r));
		Days(22);
		Check(desk.BanOn(id).Regions.Count is 1 or 2, $"three weeks on it's banned in {desk.BanPlaces(desk.BanOn(id))}");
		Back();
		Check(desk.ChangeRecord(id, out message) && Sells(id, open) == 1f, "CHANGE IT: " + message);
		Days(15);
		Check(Sells(id, shut) == 1f, "and that market has it back");
		Back();
		Check(desk.PullBanned(id, out message) && desk.RecordPulled(id), "PULL IT: " + message);
		GD.Print($"note: standing by it leaves average demand at {gain:F3} of what it was (curiosity {ban.Curiosity:F2})");

		// Loose talk: only over a figure you really gave
		Back();
		Check(!desk.Legal.Matters.Any(m => m.Kind == MatterKind.LooseTalk), "nobody writes about a figure you never gave");
		MediaAtmosphereService.AddInquiryForChecks(new() { Id = "lt", Kind = InquiryKind.OrdersQuestion, RecordId = "ban_clean", ArtistId = act.artistId, Title = "Sunday Picnic", ActualUnits = 60000, ClaimedUnits = 150000, Day = Today - 15, DeadlineDay = Today - 12, Open = false });
		var talk = Arrive(MatterKind.LooseTalk, 6);
		Check(talk.Cause.Contains("150,000") && talk.Strength < .35f, "you told a reporter a number, and somebody can count");
		int n = talk.Number;
		Check(desk.FightMatter(n, out message), message);
		Until(() => M(n).Stage == MatterStage.Closed, 20, "it blows over");
		Check(M(n).Outcome == MatterOutcome.Dropped, "and it goes away");

		// The government, only after a bust
		Back();
		Days(3);
		Check(!desk.Legal.Matters.Any(m => m.Kind == MatterKind.Payola), "no bust, no government");
		desk.BustForChecks("WXYZ");
		var gov = Arrive(MatterKind.Payola, 40);
		n = gov.Number;
		Check(gov.Demand == 0f && gov.Cause.Contains("WXYZ") && desk.PayBlock(gov, false) != null, "there's nothing to pay, only an order");
		Keep();
		Check(desk.SignOrder(n, out message) && desk.UnderOrder, message);
		Days(1);
		desk.BustForChecks("WABC");
		var again = Arrive(MatterKind.Payola, 40);
		Check(System.Text.Json.JsonSerializer.Serialize(System.Text.Json.JsonSerializer.Deserialize<LegalBook>(System.Text.Json.JsonSerializer.Serialize(desk.Legal, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions) == System.Text.Json.JsonSerializer.Serialize(desk.Legal, SaveGameService.TestJsonOptions), "the book reads back from a save file as it was written");
		Check(again.Demand >= 1000f && again.Exposure >= 5000f, "caught again, it's money");
		Back();
		Until(() => M(n).Stage == MatterStage.Closed, 40, "unanswered");
		Check(M(n).Outcome == MatterOutcome.Default && desk.UnderOrder && desk.Legal.Debts.Count == 0, "ignored, the order's entered without you and costs nothing yet");

		// Counterfeits
		Back();
		desk.PirateForChecks("ban_clean", shut);
		Check(desk.PiratedRecords.Count() == 1 && !desk.CallFederalMen("ban_clean", shut, out message) && message.Contains("federal crime"), "1960: " + message);
		Check(desk.SuePirate("ban_clean", shut, out message), message);
		Days(11);
		Check(!desk.PiratedRecords.Any(), "being served was enough to stop him");
		Back();
		Jump(new GameDate(1962, 10, 9));
		desk.PirateForChecks("ban_clean", shut);
		Morning();
		Check(desk.CallFederalMen("ban_clean", shut, out message), "October 1962: " + message);

		// A house that paid short
		Back();
		desk.Office.ShortPayments.Add(new() { Id = "short1", House = "Motor City Distributing", Face = 900f, Owed = 400f, Day = Today });
		Check(desk.SueShortHouse("short1", out message) && desk.Office.ShortPayments.All(s => s.Id != "short1"), message);
		n = desk.Legal.Matters[^1].Number;
		Until(() => M(n).Stage == MatterStage.Closed, 220, "your hearing");
		Check(M(n).Outcome is MatterOutcome.Won or MatterOutcome.Lost, M(n).Log[^1]);
	}
}
