using System;
using System.Collections.Generic;

// One ledger per station. A station can hear a crossover through a different
// format without inheriting another station's goodwill.
public sealed class StationPreference {
    public sealed class Support {
        public string master;
        public StationFormat format;
        public Genre genre;
        public int week;
        public double credit;
    }
    public Dictionary<string,List<Support>> rotations = new(StringComparer.Ordinal);
    public Dictionary<string,int> holds = new(StringComparer.Ordinal);
    public int settled = -1;
    internal const double Minimum = 4;
    internal static int Weeks(double credit) => credit >= 10 ? 3 : credit >= 6 ? 2 : 1;
    // A real request can buy one more meeting, up to the same three-week
    // ceiling. The extra week still consumes a Light seat.
    internal static int ReviewLength(int length, int age, bool supported) =>
        supported && age == length && length is 1 or 2 ? length+1 : length;

    static double At(Support s, int week) => s.credit*Math.Pow(.5,Math.Max(0,week-s.week)/StationTrackRecord.HalfLifeWeeks);

    internal void Observe(Record r, StationFormat format, SpinTier tier, int localRank, int week) {
        if (string.IsNullOrEmpty(r.artistId) || tier == SpinTier.None || localRank is < 1 or > 40) return;
        if (!rotations.TryGetValue(r.artistId,out var rows)) rotations[r.artistId] = rows = new();
        string master = ActExpectations.Master(r);
        Support s = null;
        for (int i = 0; i < rows.Count; i++) {
            var x = rows[i];
            if (x.format == format && x.master == master) { s = x; break; }
        }
        if (s == null) {
            s = new Support { master = master, format = format, genre = r.primaryGenre, week = -1 };
            rows.Add(s);
        }
        if (week <= s.week) return;
        s.credit = Math.Min(12,At(s,week)+StationActMemory.SpinWeight(tier)*(localRank <= 10 ? 1 : .6));
        s.week = week;
    }

    internal double Credit(Record r, StationFormat format, int week, float fit) {
        if (fit < .4f || r.artistId == null || !rotations.TryGetValue(r.artistId,out var rows)) return 0;
        double credit = 0;
        string master = ActExpectations.Master(r);
        foreach (var s in rows) {
            if (s.master == master || s.format != format || s.week >= week) continue;
            credit += At(s,week-1)*(r.primaryGenre == s.genre ? 1 : .75);
        }
        return Math.Min(16,credit);
    }

    internal void Refresh(StationRuntime rt, StationFormat format, int week) {
        rt.artistLoyalty.Clear();
        foreach (var (artist,rows) in rotations) {
            rows.RemoveAll(s => At(s,week) < .05);
            if (rows.Count == 0) { rotations.Remove(artist); continue; }
            double total = 0;
            foreach (var s in rows) if (s.format == format) total += At(s,week);
            if (total > 0) rt.artistLoyalty[artist] = (float)Math.Min(1,total/16);
        }
        foreach (var (id,_) in holds) if (!rt.trackRecordWeek.ContainsKey(id)) holds.Remove(id);
        settled = week;
    }
}
