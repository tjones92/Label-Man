using System;
using System.Linq;
using Godot;

public partial class PlayerDeskPanel {
	private enum TelephonePage { Local, Yearbook, Marked, Shops }
	private TelephonePage bookPage;
	private bool directoryOpen;
	private string phoneSearch = "";
	private int directoryPage;

	private void RenderWorkThePhones(PlayerDesk desk, bool onCall) {
		if (onCall) return;
		var book = Primary(directoryOpen ? "BACK TO ROLODEX" : "TELEPHONE BOOK");
		book.Name = "OpenPhoneBook";
		book.Pressed += () => {
			directoryOpen = !directoryOpen;
			rolodexScroll.ScrollVertical = 0;
			Refresh();
		};
		content.AddChild(book);
		var marked = desk.DirectoryStations().Where(s => desk.PhoneNote(s.stationId).Marked)
			.OrderBy(s => s.callsign, StringComparer.Ordinal).Select(s => s.stationId).ToArray();
		var batch = Btn(marked.Length > 0 ? $"WORK THE PHONES ({Math.Min(marked.Length, 5)} MARKED)" : "WORK THE PHONES");
		batch.Name = "WorkThePhones";
		batch.Pressed += () => {
			string msg;
			bool ok = marked.Length == 0 ? desk.WorkThePhones(out msg) : desk.WorkPhoneList(marked, 25, 3.60f, out msg);
			if (ok) OfficeFoley.Play(this, "dial", -9f);
			Say(msg, ok);
			Refresh();
		};
		content.AddChild(batch);
		Body(marked.Length > 0
			? $"Dial up to five of your {marked.Length} marked station{(marked.Length == 1 ? "" : "s")}. Stop at the first answer. 25 min · $3.60 toll limit before conversation."
			: "Try up to five unreached regional stations. Stop at the first answer. 25 min · $3.60 toll limit before conversation.");
	}

	private void DrawDirectory(PlayerDesk desk) {
		Heading("TELEPHONE DIRECTORY");
		var allStations = desk.DirectoryStations().ToList();
		var homeShops = desk.StopsInCity(desk.Label.homeCityId).Where(s => s.Kind == PlayerDesk.StopKind.Shop).ToList();
		int localCount = allStations.Count(s => PlayerDesk.StationCity(s) == desk.Label.homeCityId);
		int markedCount = allStations.Count(s => desk.PhoneNote(s.stationId).Marked);
		var tabs = new HFlowContainer();
		content.AddChild(tabs);
		foreach (var (page, title, count) in new[] {
				(TelephonePage.Local, "LOCAL RADIO", localCount),
				(TelephonePage.Yearbook, "YEARBOOK", allStations.Count),
				(TelephonePage.Marked, "MARKED", markedCount),
				(TelephonePage.Shops, "RECORD SHOPS", homeShops.Count) }) {
			var tab = Btn($"{(page == bookPage ? "◆ " : "")}{title}   {count}");
			tab.Name = $"DirectoryTab_{page}";
			tab.Pressed += () => {
				bookPage = page;
				directoryPage = 0;
				phoneSearch = "";
				Refresh();
			};
			tabs.AddChild(tab);
		}
		var search = new LineEdit {
			Name = "DirectorySearch", PlaceholderText = "Find by city, station, format, name or number",
			Text = phoneSearch, ClearButtonEnabled = true
		};
		content.AddChild(search);
		var results = new VBoxContainer();
		results.AddThemeConstantOverride("separation", 7);
		content.AddChild(results);
		void Draw() {
			Clear(results);
			string query = phoneSearch.Trim();
			bool Matches(string text) => text.Contains(query, StringComparison.OrdinalIgnoreCase);
			if (bookPage == TelephonePage.Shops) {
				var shops = homeShops.Where(s => Matches($"{s.DisplayName} {PlayerDesk.DirectoryNumber(s.StopId)}")).ToList();
				if (shops.Count == 0) Body("No matching record shops.", results);
				string shopBlocked = desk.ShopStockCallBlocked();
				foreach (var shop in shops) {
					results.AddChild(new HSeparator());
					var dial = Btn($"STOCK   {PlayerDesk.DirectoryNumber(shop.StopId)}   ·   {shop.DisplayName}");
					dial.Name = $"ShopStockDial_{shop.StopId}";
					dial.Disabled = shopBlocked != null;
					dial.Pressed += () => {
						bool ok = desk.CallShopForStock(shop.StopId, out var msg);
						if (ok) OfficeFoley.Play(this, "dial", -9f);
						Say(msg, ok);
						Refresh();
					};
					results.AddChild(dial);
					var report = shop.StockReport;
					if (desk.KnowsWhoReports(shop.StopId) && shop.ReportsToStationIds.Count > 0) {
						var callsigns = shop.ReportsToStationIds
							.Select(sid => ChartManager.Instance?.GetRadioStation(sid)?.callsign)
							.Where(cs => !string.IsNullOrEmpty(cs)).ToList();
						if (callsigns.Count > 0) Body($"Reports to {string.Join(", ", callsigns)}", results);
					}
					if (report == null) {
						Body("No stock report yet.", results);
					} else {
						string asOf = report.ObservedDay is int day ? $" {LocalSceneRoomService.Date(day).ToShortString()}" : "";
						int total = report.Records.Values.Sum(lot => lot.Remaining);
						string summary = $"Last count{asOf}: {total:N0} on shelf   ·   ${report.Balance:N2} due";
						if (report.Records.Values.Any(lot => lot.ReturnRequested)) summary += "   ·   Return requested";
						Body(summary, results);
						var lines = report.Records.Where(p => p.Value.Remaining > 0 || p.Value.ReturnRequested)
							.Select(p => $"“{desk.TitleForRecord(p.Key)}” × {p.Value.Remaining:N0}{(p.Value.ReturnRequested ? " (return)" : "")}")
							.ToList();
						if (lines.Count > 0) Body(string.Join("   ·   ", lines), results);
						if (!string.IsNullOrEmpty(shop.LastStockLine)) {
							string spoke = shop.LastStockLineDay >= 0 ? $"Clerk ({LocalSceneRoomService.Date(shop.LastStockLineDay).ToShortString()}): " : "Clerk: ";
							Body($"{spoke}“{shop.LastStockLine}”", results);
						}
					}
				}
				Body(shopBlocked ?? $"Local stock inquiry · {PlayerDesk.ShopStockCallMinutes} min", results);
				return;
			}
			var stations = allStations.Where(s => bookPage switch {
				TelephonePage.Local => PlayerDesk.StationCity(s) == desk.Label.homeCityId,
				TelephonePage.Marked => desk.PhoneNote(s.stationId).Marked,
				_ => true
			}).Where(s => Matches($"{s.cityName} {s.callsign} {s.format} {desk.CurrentDjCard(s)?.displayName} {PlayerDesk.DirectoryNumber(s.stationId)}"))
				.OrderBy(s => s.cityName, StringComparer.Ordinal).ThenBy(s => s.callsign, StringComparer.Ordinal).ToList();
			if (stations.Count == 0) {
				Body(query.Length > 0 ? "No matching listings." : bookPage == TelephonePage.Marked
					? "Mark numbers in the directory to build a call list."
					: "No local radio listings. Open the yearbook to look up another town.", results);
				return;
			}
			const int size = 6;
			int last = (stations.Count - 1) / size;
			directoryPage = Math.Clamp(directoryPage, 0, last);
			var nav = new HBoxContainer();
			var prev = Btn("‹ PREV");
			prev.Name = "DirectoryPrev";
			prev.Disabled = directoryPage == 0;
			prev.Pressed += () => { directoryPage--; Draw(); };
			nav.AddChild(prev);
			nav.AddChild(FormLabel($"   {stations.Count} listings   ·   Page {directoryPage+1} of {last+1}   "));
			var next = Btn("NEXT ›");
			next.Name = "DirectoryNext";
			next.Disabled = directoryPage == last;
			next.Pressed += () => { directoryPage++; Draw(); };
			nav.AddChild(next);
			results.AddChild(nav);
			foreach (var station in stations.Skip(directoryPage * size).Take(size)) {
				string id = station.stationId;
				var note = desk.PhoneNote(id);
				var known = desk.CurrentDjCard(station);
				string blocked = desk.DialBlocked(station);
				results.AddChild(new HSeparator());
				var row = new HBoxContainer();
				var mark = Btn(note.Marked ? "★" : "☆");
				mark.Name = $"DirectoryMark_{id}";
				mark.TooltipText = note.Marked ? "Remove from call list" : "Mark for Work the Phones";
				mark.Pressed += () => { desk.MarkNumber(id); Refresh(); };
				row.AddChild(mark);
				var name = FormLabel($"{station.callsign}   {station.cityName}   ·   {station.format}");
				name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
				name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
				row.AddChild(name);
				var dial = Btn($"DIAL   {PlayerDesk.DirectoryNumber(id)}");
				dial.Name = $"DirectoryDial_{id}";
				dial.Disabled = blocked != null;
				dial.Pressed += () => {
					var call = desk.DialStation(id, null, out string msg);
					if (call != null) OfficeFoley.Play(this, "dial", -9f);
					Say(msg, call != null);
					Refresh();
				};
				row.AddChild(dial);
				results.AddChild(row);
				Body(blocked ?? desk.StationQuote(station), results);
				if (known != null) {
					var dj = ChartManager.Instance?.GetDeejay(known.djId);
					string shiftText = known.shiftKnown && dj != null ? RolodexShifts.WindowAdvice(RolodexShifts.ShiftOf(dj)) : null;
					bool returnOpen = known.mailingRecordId != null && (note.ReturnUntilDay < 0 || desk.SceneDay <= note.ReturnUntilDay);
					string returnText = returnOpen ? $"Return call waiting · “{desk.TitleForRecord(known.mailingRecordId)}”" : null;
					Body(string.Join("   ·   ", new[] { known.displayName, shiftText, returnText }.Where(t => t != null)), results);
				}
				if (note.Note != null) {
					string dated = note.Day >= 0 ? $"Pencil ({LocalSceneRoomService.Date(note.Day).ToShortString()}): " : "Pencil: ";
					Body(dated + note.Note, results);
				}
			}
		}
		search.TextChanged += text => { phoneSearch = text; directoryPage = 0; Draw(); };
		Draw();
	}
}
