using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>One hired player on the union's form. Paid is the fee they already have; Total is what the contract comes to.</summary>
public sealed record SessionContractLine(string Name, MusicianRole Role, bool Leader, float Scale, float Overtime, float Paid) {
    public float Total => (Scale + Overtime) * (Leader ? 2 : 1);
    public float Due => Math.Max(0f, Total - Paid);
}

/// <summary>The musicians' union form for one studio date: who played, the hours, the titles, the scale.</summary>
public sealed record SessionContract {
    public string Id { get; set; }
    public int Day { get; set; }
    public string CityId { get; set; }
    public string RoomName { get; set; }
    public string ActName { get; set; }
    public List<string> Titles { get; set; } = new();
    public List<string> RecordIds { get; set; } = new();
    public int Minutes { get; set; }
    public List<SessionContractLine> Lines { get; set; } = new();
    /// <summary>The day the local's bill for an unsigned date reaches the office, or 0 while it hasn't heard.</summary>
    public int BilledDay { get; set; }
    /// <summary>The day the local has your check for it, or 0.</summary>
    public int ClearsDay { get; set; }
    public float Owed() => MathF.Round(Lines.Sum(l => l.Due), 2);
    public string TitleList() => Titles.Count == 0 ? "no finished titles" : string.Join(", ", Titles.Select(t => $"\"{t}\""));
    internal SessionContract Copy() => this with { Titles = Titles?.ToList() ?? new(), RecordIds = RecordIds?.ToList() ?? new(), Lines = Lines?.ToList() ?? new() };
}

// ============================================================================================
// THE UNION SESSION CONTRACT (SimTools/PeriodPaperworkDirective.md step 4).
//
// When a date with hired players ends, one of them puts the union's form on the piano. Signed, every player gets scale or
// their usual fee, whichever is higher, for a three-hour call; the leader gets double; past three hours is overtime. The fees
// were paid when the players were hired, so signing costs the difference. Unsigned, nothing more is owed and there is no
// paper. The local may still hear of the date, more likely as the record sells. Then it bills the difference, and union
// players won't take the label's dates until its check arrives.
//
// Hired players only: a signed band on its own record, backing singers (another union), arrangers and producers are left off.
// The leader's double, the overtime rate, and how the local hears are authored: no 1960 schedule was found.
// Player only. Every draw is a keyed hash, so no AI world moves.
// ============================================================================================
public partial class PlayerDesk {
    public const int SessionCallMinutes = 180, OvertimeBlockMinutes = 30;
    private const float OvertimeBlockShare = .25f;        // time and a half: a half hour is a sixth of a call, half as much again
    private const float LocalHearsPerWeek = .002f, LocalHearsPerRootThousand = .012f, LocalHearsMost = .25f;
    private const int LocalHearsAfterDays = 14, LocalForgetsDays = 364;

    private static bool OnUnionForm(StudioSessionHire hire) => hire.Kind is StudioHireKind.Replacement or StudioHireKind.HousePlayer or StudioHireKind.Horn;
    public static float UnionScale(int year) => MathF.Round(SessionEmploymentService.ScalePerSession1960 * SceneLiveEconomics.PriceLevel(year));

    /// <summary>What part of a call the overtime on one day's work comes to. Two hours of it cost as much as a second call, so
    /// a longer day is counted as another call.</summary>
    public static float SessionOvertimeCalls(int minutes) {
        if (minutes <= SessionCallMinutes) return 0f;
        int rest = minutes % SessionCallMinutes;
        return minutes / SessionCallMinutes - 1 + Math.Min(1f, (rest + OvertimeBlockMinutes - 1) / OvertimeBlockMinutes * OvertimeBlockShare);
    }

    /// <summary>The form's lines. Each day on the date is its own three-hour call. The leader is whoever was there longest, then
    /// the best reader.</summary>
    internal static List<SessionContractLine> SessionContractLines(IEnumerable<(string Name, MusicianRole Role, float Reading, float Fee, List<int> Days)> players, int year) {
        float scale = UnionScale(year);
        var ranked = players.OrderByDescending(p => p.Days.Sum()).ThenByDescending(p => p.Reading).ThenBy(p => p.Name, StringComparer.Ordinal).ToList();
        return ranked.Select((p, i) => {
            float rate = Math.Max(scale, p.Fee);
            return new SessionContractLine(p.Name, p.Role, i == 0, rate * Math.Max(1, p.Days.Count(m => m > 0)), MathF.Round(rate * p.Days.Sum(SessionOvertimeCalls), 2), p.Fee);
        }).ToList();
    }

    /// <summary>Minutes a hired player worked on each day of the date, from when they arrived.</summary>
    private static List<int> HiredMinutes(PendingSession session, StudioSessionHire hire) {
        var days = session.Work?.DayElapsed is { Count: > 0 } elapsed ? elapsed : new List<int> { session.ElapsedMinutes };
        var worked = new List<int>();
        int before = 0;
        foreach (int day in days) { worked.Add(Math.Max(0, day - Math.Max(0, hire.FromMinute - before))); before += day; }
        return worked;
    }

    /// <summary>What signing would add for the players on a date not yet booked, if it runs its full time. 0 with nobody hired.</summary>
    public float SessionContractEstimate(StudioHousePlan house, SessionPlayerBooking booked, int hours, int days) {
        var time = Enumerable.Repeat(hours * 60, Math.Max(1, days)).ToList();
        var players = (house?.Insists == true ? house.Players : new()).Select(p => (p.Name, p.Role, p.Reading, p.Fee, time)).ToList();
        if (booked != null) players.Add((booked.Name, booked.Role, booked.SightReading, booked.Fee - booked.TravelFee, time));
        return SessionContractLines(players, StudioToday.year).Sum(l => l.Due);
    }

    /// <summary>The form as it stands now, or null for a date with nobody hired. The players go home before the final playback.</summary>
    private SessionContract DrawUpSessionContract(PendingSession session) {
        if (session is not { FlowVersion: > 0, Room: not null }) return null;
        var hired = session.Hires.Where(OnUnionForm).ToList();
        if (hired.Count == 0) return null;
        return new SessionContract {
            Id = "union|" + session.SessionId, CityId = session.Room.CityId, RoomName = session.Room.Name,
            ActName = ArtistManager.Instance?.GetArtist(session.ArtistId)?.stageName ?? "the act",
            Titles = session.Cuts.Where(c => c.Takes.Count > 0).Select(c => c.Choice.Title).ToList(), Minutes = session.ElapsedMinutes,
            Lines = SessionContractLines(hired.Select(h => (h.Name, h.Role, h.Reading, h.Fee - h.Travel, HiredMinutes(session, h))), session.Date.year)
        };
    }

    private void PutContractOnPiano(SessionContract contract, List<string> recordIds) {
        if (contract == null) return;
        LeaveContractUnsigned();
        contract.Day = SceneDay;
        contract.RecordIds = recordIds ?? new();
        Office.PianoContract = contract;
    }

    /// <summary>The form waiting to be signed: today, in the town where the date was cut.</summary>
    public SessionContract PianoContract => Office.PianoContract is { } c && c.Day == SceneDay && c.CityId == CurrentCityId ? c : null;

    public string SignContractBlocked() => PianoContract is not { } c ? "There is no contract to sign."
        : Label.cashReserves < c.Owed() ? $"Signing takes ${c.Owed():N0}. You are ${c.Owed() - Label.cashReserves:N0} short." : null;

    public bool SignSessionContract(out string message) {
        message = SignContractBlocked();
        if (message != null) return false;
        var c = Office.PianoContract;
        float owed = c.Owed();
        PayForContract(c);
        Office.PianoContract = null;
        AddOfficePaper($"Union contract: {c.ActName}", ContractText(c));
        message = $"Signed the union contract for {c.ActName}'s date: ${owed:N2} more to the players. A copy goes to the local.";
        Note(message);
        Changed?.Invoke();
        return true;
    }

    /// <summary>Leave the form where it is. The players have their fees, and nothing is written down.</summary>
    public bool RefuseSessionContract(out string message) {
        if (Office.PianoContract is not { } c) { message = "There is no contract to sign."; return false; }
        LeaveContractUnsigned();
        message = $"No contract for {c.ActName}'s date. The players have their cash.";
        Changed?.Invoke();
        return true;
    }

    private void LeaveContractUnsigned() {
        if (Office.PianoContract is not { } c) return;
        Office.PianoContract = null;
        Office.UnsignedDates.Add(c);
        Note($"The union's form for {c.ActName}'s date at {c.RoomName} was never signed.");
    }

    private void PayForContract(SessionContract c) {
        float owed = c.Owed();
        Label.cashReserves -= owed;
        Label.monthlyExpenses += owed;
        var cut = masters.Where(m => m.Record != null && c.RecordIds.Contains(m.Record.recordId)).ToList();
        foreach (var master in cut) master.ProductionCost += owed / cut.Count;
    }

    private static string ContractText(SessionContract c) =>
        $"{c.RoomName}. {c.TitleList()}. " + string.Join("; ", c.Lines.Select(l => $"{l.Name}, {RoleWord(l.Role).ToLowerInvariant()}{(l.Leader ? ", leader" : "")}, ${l.Total:N2}")) + ".";

    // ---- The local hears ----

    /// <summary>The weekly chance the local hears of an unsigned date. Players talk, and a record that sells gets asked about.</summary>
    public static float LocalHearsChance(long units) =>
        Math.Min(LocalHearsMost, LocalHearsPerWeek + LocalHearsPerRootThousand * MathF.Sqrt(Math.Max(0, units) / 1000f));

    private void UnionAtDawn(GameDate date) {
        if (Label == null || IsGameOver) return;
        int today = LocalSceneRoomService.Day(date);
        if (Office.PianoContract is { } left && left.Day < today) LeaveContractUnsigned();
        Office.UnsignedDates.RemoveAll(c => c.ClearsDay > 0 && c.ClearsDay <= today || c.BilledDay == 0 && today - c.Day > LocalForgetsDays);
        foreach (var c in Office.UnsignedDates.Where(c => c.BilledDay == 0 && today - c.Day >= LocalHearsAfterDays && (today - c.Day) % 7 == 0)) {
            long units = ReleasedRecords.Where(r => r.baseRecord != null && c.RecordIds.Contains(r.baseRecord.recordId)).Select(r => (long)r.totalUnitsSold).DefaultIfEmpty(0).Max();
            if (MixedUnit($"{BandLife.WorldSeed}|{c.Id}|heard|{(today - c.Day) / 7}") < LocalHearsChance(units)) BillUnsignedDate(c, today);
        }
    }

    private void BillUnsignedDate(SessionContract c, int today) {
        float owed = c.Owed();
        c.BilledDay = MailDay(today, MailTransit(c.CityId, $"{BandLife.WorldSeed}|{c.Id}|bill|"));
        Office.Letters.Add(new() { From = UnionLocalName(c.CityId), Item = c.Id, Department = "Office of the Secretary", ArrivesDay = c.BilledDay,
            Body = new() {
                $"We are told that members of this union recorded for you at {c.RoomName} on {LocalSceneRoomService.Date(c.Day).ToHeadlineString()}, with {c.ActName}. No contract for that date was filed with this office.",
                string.Join("\n", c.Lines.Select(l => $"{l.Name}, {RoleWord(l.Role).ToLowerInvariant()}{(l.Leader ? " (leader)" : "")}: scale and overtime ${l.Total:N2}, paid ${l.Paid:N2}")),
                $"That leaves ${owed:N2} owing. Members will not take your dates until we have it." },
            Text = $"wants ${owed:N2} for {c.ActName}'s date at {c.RoomName}, which had no contract. Union players won't take your dates until it is paid." });
    }

    private string UnionLocalName(string cityId) => $"Musicians' Union, {CityName(cityId) ?? "Home"} Local";

    /// <summary>Bills the office has opened, whether or not the check for one is already in the mail.</summary>
    public IEnumerable<SessionContract> UnionBills => Office.UnsignedDates.Where(c => c.BilledDay > 0 && c.BilledDay <= SceneDay && !Sealed(null, c.Id));

    /// <summary>Union players everywhere are turning the label down.</summary>
    public bool UnionRefuses => Office.UnsignedDates.Any(c => c.BilledDay > 0 && c.BilledDay <= SceneDay && (c.ClearsDay == 0 || SceneDay < c.ClearsDay));
    public string UnionRefusal => $"The musicians' union has told its members not to play for {Label?.labelName}.";

    public string UnionBillBlocked(string id) => UnionBills.FirstOrDefault(c => c.Id == id) is not { ClearsDay: 0 } c ? "There is nothing owing on that date."
        : !RequirePhysicalOffice(out string away) ? away
        : Label.cashReserves < c.Owed() ? $"You are ${c.Owed() - Label.cashReserves:N0} short." : null;

    public bool PayUnionBill(string id, out string message) {
        message = UnionBillBlocked(id);
        if (message != null) return false;
        var c = Office.UnsignedDates.First(x => x.Id == id);
        PayForContract(c);
        c.ClearsDay = MailDay(SceneDay, MailTransit(c.CityId, $"{BandLife.WorldSeed}|{c.Id}|paid|"));
        AddOfficePaper($"Union bill paid: {c.ActName}", ContractText(c));
        message = $"Mailed the union ${c.Owed():N2} for {c.ActName}'s date. It should have the check {LocalSceneRoomService.Date(c.ClearsDay).ToHeadlineString()}.";
        Note(message);
        Changed?.Invoke();
        return true;
    }

    internal void UnionAtDawnForChecks(GameDate date) { UnionAtDawn(date); MailAtDawn(date); }
}
