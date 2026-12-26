using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>One hired player on the union's form. Paid is the fee they already have; Total is what the contract comes to.</summary>
public sealed record SessionContractLine(string Name, MusicianRole Role, bool Leader, float Scale, float Overtime, float Paid, bool Doubling = false, bool Contractor = false) {
    public float Total => (Scale + Overtime) * (Leader || Contractor ? 2 : 1);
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
    /// <summary>Actively includes vocalists (subject to AFTRA dual-union policing after Oct. 28, 1967).</summary>
    public bool HasVocalists { get; set; }
    /// <summary>True when a MultiInstrumentalist triggered the Form B-4 instrument doubling surcharge.</summary>
    public bool HasDoubling { get; set; }
    /// <summary>Total musicians on the date (hired + active act members).</summary>
    public int TotalMusicians { get; set; }
    /// <summary>True when 12+ musicians required a double-scale contractor on Form B-4.</summary>
    public bool HasContractor { get; set; }
    /// <summary>Estimated AFM trust-fund contribution (MPTF / EPF / SPF) accrued when signed.</summary>
    public float TrustFunds { get; set; }
    /// <summary>72-hour post-session Form B-4 filing deadline day.</summary>
    public int FilingDueDay { get; set; }
    /// <summary>True if AFTRA/AFM joint policing was active on the date (Oct. 28, 1967+).</summary>
    public bool JointPolicing { get; set; }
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
    public const int ContractorScaleThreshold = 12;
    public const float MptfRate = 0.025f;          // Music Performance Trust Fund (SMU Law Review 1983, >$2 list tier)
    public const float AfmEpfThreshold = 300f;     // AFM-EPF annual covered earnings threshold (1959–1976)
    public const float SpfRate = 0.01f;            // Special Payments Fund contribution proxy (1964 labor pact+)
    public const float DoublingRate = 0.25f;       // Form B-4 instrument doubling surcharge proxy
    public const float AftraScalePremium = 1.15f;  // AFTRA vocal scale exceeded AFM instrumental scale (Hamilton archive)
    public const int FormB4FilingHours = 72;       // Post-session filing window
    public static readonly GameDate SpfStartDate = new(1964, 1, 1);
    public static readonly GameDate AftraJointPolicingDate = new(1967, 10, 28); // Billboard Oct. 28, 1967
    private const float OvertimeBlockShare = .25f;        // time and a half: a half hour is a sixth of a call, half as much again
    private const float LocalHearsPerWeek = .002f, LocalHearsPerRootThousand = .012f, LocalHearsMost = .25f;
    private const int LocalHearsAfterDays = 14, LocalForgetsDays = 364;

    private static bool OnUnionForm(StudioSessionHire hire) => hire.Kind is StudioHireKind.Replacement or StudioHireKind.HousePlayer or StudioHireKind.Horn;
    // Confirmed AFM 3-hour basic sideman scale (SMU Law Review 1983; Arizona Republic Jan. 14, 1967):
    // pre-1959 $41.25; 1960 $51.50; 1961 $53.50; 1962 $56.00; 1964–67 $61.00. 1963 and 1968–69 carry
    // forward the prior confirmed contract rate because primary scale sheets were not available.
    public static float UnionScale(int year) => year switch {
        <= 1958 => 41.25f,
        1959 or 1960 => 51.50f,
        1961 => 53.50f,
        1962 or 1963 => 56.00f,
        _ => 61.00f
    };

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
        bool needsContractor = RequiresContractor(ranked.Count);
        return ranked.Select((p, i) => {
            bool doubling = p.Role == MusicianRole.MultiInstrumentalist;
            bool contractor = needsContractor && i == 1;
            float baseRate = Math.Max(scale, p.Fee);
            float rate = doubling ? MathF.Round(baseRate * (1f + DoublingRate), 2) : baseRate;
            return new SessionContractLine(p.Name, p.Role, i == 0, rate * Math.Max(1, p.Days.Count(m => m > 0)), MathF.Round(rate * p.Days.Sum(SessionOvertimeCalls), 2), p.Fee, doubling, contractor);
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
        var act = ArtistManager.Instance?.GetArtist(session.ArtistId);
        int actCount = act?.members?.Count(m => m.isActive && m.lifeState == MemberLifeState.Active) ?? 0;
        bool hasVocalists = act?.type == ArtistType.VocalGroup ||
            act?.members?.Any(m => m.isActive && (m.isLeadVocalist || m.primaryRole is MusicianRole.LeadVocals or MusicianRole.BackingVocals)) == true;
        var lines = SessionContractLines(hired.Select(h => (h.Name, h.Role, h.Reading, h.Fee - h.Travel, HiredMinutes(session, h))), session.Date.year);
        int totalMusicians = hired.Count + actCount;
        var contract = new SessionContract {
            Id = "union|" + session.SessionId, CityId = session.Room.CityId, RoomName = session.Room.Name,
            ActName = act?.stageName ?? "the act",
            Titles = session.Cuts.Where(c => c.Takes.Count > 0).Select(c => c.Choice.Title).ToList(), Minutes = session.ElapsedMinutes,
            Lines = lines,
            HasVocalists = hasVocalists,
            HasDoubling = lines.Any(l => l.Doubling),
            TotalMusicians = totalMusicians,
            HasContractor = RequiresContractor(totalMusicians),
            FilingDueDay = LocalSceneRoomService.Day(session.Date) + Math.Max(1, FormB4FilingHours / 24),
            JointPolicing = AftraJointPolicingActive(session.Date)
        };
        contract.TrustFunds = UnionTrustFundsFor(contract, session.Date);
        return contract;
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

    /// <summary>Estimated AFM trust-fund obligations for a signed session contract (MPTF, AFM-EPF from 1959, SPF from 1964).</summary>
    public static float UnionTrustFundsFor(SessionContract c, GameDate date) {
        if (c == null || c.Lines == null || c.Lines.Count == 0) return 0f;
        float wages = c.Lines.Sum(l => l.Total);
        float mptf = wages * MptfRate;
        float epf = date.year >= 1959 ? wages * 0.05f : 0f;
        float spf = date >= SpfStartDate ? wages * SpfRate : 0f;
        return MathF.Round(mptf + epf + spf, 2);
    }

    /// <summary>AFTRA vocal scale (exceeding AFM instrumental scale). Dual-duty performers who both play and sing draw both.</summary>
    public static float AftraVocalScale(int year) => MathF.Round(UnionScale(year) * AftraScalePremium, 2);

    /// <summary>True once 12+ musicians trigger a mandatory double-scale contractor on Form B-4.</summary>
    public static bool RequiresContractor(int musicianCount) => musicianCount >= ContractorScaleThreshold;

    /// <summary>True from Oct. 28, 1967 onward when AFTRA asked AFM to coordinate session policing.</summary>
    public static bool AftraJointPolicingActive(GameDate date) => date >= AftraJointPolicingDate;

    private void PayForContract(SessionContract c) {
        float owed = c.Owed();
        Label.cashReserves -= owed;
        Label.monthlyExpenses += owed;
        var cut = masters.Where(m => m.Record != null && c.RecordIds.Contains(m.Record.recordId)).ToList();
        foreach (var master in cut) master.ProductionCost += owed / cut.Count;
        // Track AFM trust funds (MPTF / EPF / SPF) accrued on signed dates.
        float funds = UnionTrustFundsFor(c, LocalSceneRoomService.Date(c.Day));
        if (funds > 0f && secretary?.Account?.Legal != null) Legal.UnionFundArrears = Money(Legal.UnionFundArrears + funds);
    }

    private static string ContractText(SessionContract c) {
        string lines = string.Join("; ", c.Lines.Select(l => $"{l.Name}, {RoleWord(l.Role).ToLowerInvariant()}{(l.Leader ? ", leader" : "")}{(l.Contractor ? ", contractor" : "")}{(l.Doubling ? ", doubling +25%" : "")}, ${l.Total:N2}"));
        string extras = c.TrustFunds > 0f ? $" Trust funds: ${c.TrustFunds:N2}." : "";
        return $"{c.RoomName}. {c.TitleList()}. {lines}.{extras}";
    }

    // ---- The local hears ----

    /// <summary>The weekly chance the local hears of an unsigned date. Players talk, a record that sells gets asked about,
    /// AFTRA/AFM joint policing (Oct. 28, 1967+) sharpens checks on vocal dates, and missed 72-hour Form B-4 filing raises risk.</summary>
    public static float LocalHearsChance(long units, bool jointPolicingVocal, bool lateFiling) {
        float chance = LocalHearsPerWeek + LocalHearsPerRootThousand * MathF.Sqrt(Math.Max(0, units) / 1000f);
        if (jointPolicingVocal) chance *= 1.6f;
        if (lateFiling) chance *= 1.3f;
        return Math.Min(LocalHearsMost, chance);
    }

    public static float LocalHearsChance(long units) => LocalHearsChance(units, false, false);

    private void UnionAtDawn(GameDate date) {
        if (Label == null || IsGameOver) return;
        int today = LocalSceneRoomService.Day(date);
        if (Office.PianoContract is { } left && left.Day < today) LeaveContractUnsigned();
        Office.UnsignedDates.RemoveAll(c => c.ClearsDay > 0 && c.ClearsDay <= today || c.BilledDay == 0 && today - c.Day > LocalForgetsDays);
        foreach (var c in Office.UnsignedDates.Where(c => c.BilledDay == 0 && today - c.Day >= LocalHearsAfterDays && (today - c.Day) % 7 == 0)) {
            long units = ReleasedRecords.Where(r => r.baseRecord != null && c.RecordIds.Contains(r.baseRecord.recordId)).Select(r => (long)r.totalUnitsSold).DefaultIfEmpty(0).Max();
            bool lateFiling = c.FilingDueDay > 0 && today > c.FilingDueDay;
            if (MixedUnit($"{BandLife.WorldSeed}|{c.Id}|heard|{(today - c.Day) / 7}") < LocalHearsChance(units, c.JointPolicing && c.HasVocalists, lateFiling)) BillUnsignedDate(c, today);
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

    /// <summary>True when unpaid AFM trust funds (MPTF / EPF / SPF) cross the $300 threshold and trigger an Unfair List hold.</summary>
    public bool UnionFundDelinquent => (secretary?.Account?.Legal?.UnionFundArrears ?? 0f) >= AfmEpfThreshold;

    /// <summary>Union players everywhere are turning the label down (unpaid bill OR delinquent trust funds).</summary>
    public bool UnionRefuses => UnionFundDelinquent || Office.UnsignedDates.Any(c => c.BilledDay > 0 && c.BilledDay <= SceneDay && (c.ClearsDay == 0 || SceneDay < c.ClearsDay));
    public string UnionRefusal => UnionFundDelinquent
        ? $"AFM trust-fund arrears (${Legal.UnionFundArrears:N2}) exceed ${AfmEpfThreshold:N0}; union players won't take {Label?.labelName}'s dates until remitted."
        : $"The musicians' union has told its members not to play for {Label?.labelName}.";

    public string UnionBillBlocked(string id) => UnionBills.FirstOrDefault(c => c.Id == id) is not { ClearsDay: 0 } c ? "There is nothing owing on that date."
        : !RequirePhysicalOffice(out string away) ? away
        : Label.cashReserves < c.Owed() ? $"You are ${c.Owed() - Label.cashReserves:N0} short." : null;

    public bool RemitUnionFunds(out string message) {
        if (!RequireOfficeStaffAction(out message)) return false;
        float owed = Money(Legal.UnionFundArrears);
        if (owed < 0.01f) { message = "No AFM trust-fund balance is owed."; return false; }
        if (Label.cashReserves < owed) { message = $"You owe ${owed:N2} to the AFM trust funds and have ${Label.cashReserves:N2}."; return false; }
        if (!DeskSpendMinutes(5)) { message = "There isn't time to cut the check today."; return false; }
        OfficeExpense(owed);
        Legal.UnionFundArrears = 0f;
        message = $"Remitted ${owed:N2} to the AFM trust funds (MPTF / EPF / SPF).";
        AddOfficePaper("AFM trust funds remitted", message);
        Note(message);
        Changed?.Invoke();
        return true;
    }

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
