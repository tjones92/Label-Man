using System;
using System.Linq;
using Godot;

/// <summary>The union's form at the end of a studio date, and the local's bill for one left unsigned
/// (Systems/PlayerDesk.SessionContract.cs).</summary>
public partial class PlayerDeskPanel {
	internal void OpenPianoContractForChecks() => PianoContractForm(PlayerDesk.Instance, null);

	/// <summary>Shows the form if one is waiting, then carries on with <paramref name="after"/> however it is answered.</summary>
	private void PianoContractForm(PlayerDesk desk, Action after) {
		if (desk.PianoContract is not { } c) { after?.Invoke(); return; }
		var leader = c.Lines.First(l => l.Leader);
		var form = PaperModal.Open(this, "MUSICIANS' UNION RECORDING CONTRACT", 920, () => after?.Invoke());
		form.AddText($"{leader.Name} puts the union's form on the piano. The leader of a date gets double.");
		form.AddText($"{desk.Label.labelName}, with {c.ActName}\n{c.RoomName}, {LocalSceneRoomService.Date(c.Day).ToHeadlineString()}, {ClockDuration(c.Minutes)}\nTitles: {c.TitleList()}");
		var rows = c.Lines.Select(l => LedgerTable.Entry($"{l.Name}, {PlayerDesk.RoleWord(l.Role).ToLowerInvariant()}{(l.Leader ? " (leader)" : "")}",
			$"${l.Scale:N2}", l.Overtime > 0f ? $"${l.Overtime:N2}" : "", $"${l.Total:N2}", $"${l.Paid:N2}", $"${l.Due:N2}")).ToList();
		rows.Add(LedgerTable.Total("Still to pay", "", "", "", "", $"${c.Owed():N2}"));
		form.Body.AddChild(new LedgerTable().Set("Hired players", new[] { "Player", "Scale", "Overtime", "Comes to", "Has had", "Due" }, rows));
		form.AddText("Sign it and a copy goes to the local. Leave it, and there is no paper. If the union hears of the date it will want the difference, and its members won't play for you until it is paid.");
		void Answer(bool ok, string message) { Say(message, ok); if (after != null) after(); else Refresh(); }
		form.AddButton("LEAVE IT UNSIGNED", () => { bool ok = desk.RefuseSessionContract(out string m); Answer(ok, m); });
		var sign = form.AddButton($"SIGN IT · ${c.Owed():N0}", () => { bool ok = desk.SignSessionContract(out string m); Answer(ok, m); }, PaperModal.ButtonKind.Primary);
		string blocked = desk.SignContractBlocked();
		sign.Disabled = blocked != null;
		if (blocked != null) form.AddText(blocked);
	}

	/// <summary>On the booking page the same day, for a form closed without an answer.</summary>
	private void PianoContractReminder(PlayerDesk desk) {
		if (desk.PianoContract is not { } c) return;
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 12);
		var open = Btn("LOOK AT THE UNION CONTRACT");
		open.CustomMinimumSize = new Vector2(0, 40);
		open.Pressed += () => PianoContractForm(desk, null);
		row.AddChild(open);
		row.AddChild(FaintLine($"The form for {c.ActName}'s date is still on the piano."));
		content.AddChild(row);
	}

	private void UnionBillLines(PlayerDesk desk) {
		foreach (var bill in desk.UnionBills.ToList()) {
			if (bill.ClearsDay > 0) { Body($"The union should have your ${bill.Owed():N2} for {bill.ActName}'s date {LocalSceneRoomService.Date(bill.ClearsDay).ToHeadlineString()}."); continue; }
			Body($"The musicians' union wants ${bill.Owed():N2} for {bill.ActName}'s date at {bill.RoomName}. Its members won't play for you until it is paid.");
			var pay = Btn($"MAIL THE UNION ${bill.Owed():N2}");
			pay.CustomMinimumSize = new Vector2(0, 38);
			pay.Pressed += () => Act(() => { bool ok = desk.PayUnionBill(bill.Id, out string m); Say(m, ok); return ok; });
			pay.Disabled = desk.UnionBillBlocked(bill.Id) != null; GreyWhy(pay, desk.UnionBillBlocked(bill.Id) ?? "");
			content.AddChild(pay);
		}
	}
}
