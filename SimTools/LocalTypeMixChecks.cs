using System;
using System.Linq;
using Godot;

/// <summary>--local-type-mix-check: the town's type shares and the labels' interest in them (Systems/LocalTypeMix.cs). Pure functions.</summary>
public static class LocalTypeMixChecks {
    public static void Run() {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException("LOCAL_TYPE_MIX_CHECK failed: " + message); checks++; }
        int K(ArtistType t) => Array.IndexOf(PeriodArtistTypeMix.Order6, t);
        float Bands(Genre g, string c, int y) => LocalTypeMix.Local(g, c, y)[K(ArtistType.Band)] + LocalTypeMix.Local(g, c, y)[K(ArtistType.Orchestra)];
        string[] towns = ScenePlaceRegistry.All.Where(p => p.CountryCode == "US" && p.Id == p.PlayableCityId).Select(p => p.Id).ToArray();
        foreach (int year in new[] { 1960, 1962, 1965, 1969 })
        foreach (Genre genre in GenreCatalog.All.Select(p => p.Genre).Where(g => GenreCatalog.MapLegacy(g, year) == g))
        foreach (string town in towns) {
            float[] local = LocalTypeMix.Local(genre, town, year), chart = LocalTypeMix.Chart(genre, year);
            Check(Math.Abs(local.Sum() - 1) < 1e-3 && local.All(x => x >= 0), $"{genre} {town} {year} shares add to one");
            Check(Bands(genre, town, year) >= chart[4] + chart[5] - 1e-3, $"{genre} {town} {year} has no fewer bands than the chart");
        }
        Check(Bands(Genre.RockAndRoll, "seattle", 1960) > .8f && Bands(Genre.RockAndRoll, "new_york", 1960) < .4f, "rock and roll bands: Seattle thick, New York thin");
        Check(LocalTypeMix.Local(Genre.RockAndRoll, "new_york", 1960)[K(ArtistType.VocalGroup)] > .3f, "New York's rock and roll leans to vocal groups");
        Check(Bands(Genre.RockAndRoll, "chicago", 1965) > Bands(Genre.RockAndRoll, "chicago", 1960) + .2f, "bands spread by 1965");
        Check(LocalTypeMix.Local(Genre.DooWop, "philadelphia", 1960)[K(ArtistType.VocalGroup)] > .9f, "doo-wop is vocal groups");
        // Attention undoes the town's mix: share of the town x interest gives the chart's shares back.
        foreach (Genre genre in new[] { Genre.RockAndRoll, Genre.RnB, Genre.Country, Genre.TeenPop }) {
            float[] local = LocalTypeMix.Local(genre, "detroit", 1960), chart = LocalTypeMix.Chart(genre, 1960);
            var seen = PeriodArtistTypeMix.Order6.Select((t, k) => local[k] * (float)LocalTypeMix.Interest(new SimulatedArtist { type = t, formationPrimaryGenre = genre,
                primaryGenre = genre, cohort = ArtistCohort.EnabledInitialReserve, geography = new GeographicIdentity { basePlaceId = "detroit" } }, 1960)).ToArray();
            if (!LocalTypeMix.Enabled) continue;
            for (int k = 0; k < 6; k++) Check(Math.Abs(seen[k] / seen.Sum() - chart[k]) < .02f, $"{genre} {PeriodArtistTypeMix.Order6[k]}: labels see {seen[k] / seen.Sum():0.000}, the chart has {chart[k]:0.000}");
        }
        Check(LocalTypeMix.Interest(new SimulatedArtist { type = ArtistType.Band, cohort = ArtistCohort.InitialLegacy }, 1960) == 1, "an opening-roster act is looked at as before");
        // Act backgrounds: the namer's own roll stands where it already gives Black acts, and the share follows the town.
        Check(ActBackgrounds.Share(Genre.RockAndRoll, "memphis") > ActBackgrounds.Share(Genre.RockAndRoll) && ActBackgrounds.Share(Genre.RockAndRoll, "billings") < .05f, "backgrounds follow the town");
        Check(ActBackgrounds.Share(Genre.RnB) == 0 && ActBackgrounds.Share(Genre.Country, "memphis") == .01f && ActBackgrounds.Share(Genre.Ska, "kingston") > .9f, "backgrounds: R&B is the namer's, country is .01 anywhere, ska is Jamaican");
        if (ActBackgrounds.Enabled) {
            string[] rolls = Enumerable.Range(0, 20000).Select(i => ActBackgrounds.Of("white", 1001, "background_probe_" + i, Genre.RockAndRoll, null)).ToArray();
            Check(Math.Abs(rolls.Count(r => r == "black") / 20000f - .25f) < .015f, "a quarter of rock and roll with no town");
            Check(ActBackgrounds.Of("black", 1, "x", Genre.RnB, "detroit") == "black" && ActBackgrounds.Of("british", 1, "x", Genre.RockAndRoll, "memphis") == "british", "other rolls stand");
        }
        // Talent gathers (SceneTalentGathering): the better acts end up in the music's towns, and no town grows.
        if (SceneCommunityPlacement.Enabled) {
            const int acts = 40000;
            foreach (Genre genre in new[] { Genre.Country, Genre.Soul, Genre.Blues, Genre.Jazz, Genre.TexMex, Genre.RnB }) {
                var lean = SceneTalentGathering.Leans(genre, 1960, .04);
                Check(lean.Values.All(l => Math.Abs(l) <= 1.000001) && Math.Abs(lean.Sum(l => l.Value * SceneCommunityPlacement.Share(l.Key, genre, 1960))) < 1e-9, $"{genre}: the towns' leans cancel out");
                string big = towns.MaxBy(t => SceneCommunityPlacement.Pull(t, genre, 1960));
                int before = 0, after = 0; double rankIn = 0, rankOut = 0;
                for (int i = 0; i < acts; i++) {
                    string id = $"gather_{i:D6}";
                    double rank = LocalSceneIdentityService.AssignmentUnit(7, $"rank|{id}|r");
                    string home = SceneCityPlacement.Assign(7, id, "Great Lakes", genre, ArtistCohort.InitialLegacy, 1960);
                    string settled = SceneTalentGathering.Settle(home, 7, id, genre, 1960, rank, .04);
                    if (home == big) before++;
                    if (settled == big) { after++; rankIn += rank; } else rankOut += rank;
                    if (i < 50) Check(SceneTalentGathering.Settle(home, 7, id, genre, 1960, rank, 0) == home && SceneTalentGathering.Settle(home, 7, id, genre, 1960, rank, .04) == settled, "off changes nothing, and on is the same every time");
                }
                Check(Math.Abs(after - before) < .012 * acts, $"{genre}: {big} keeps its size ({before} then {after})");
                Check(rankIn / after > rankOut / (acts - after) + .02, $"{genre}: {big} has the better acts");
            }
            Check(SceneTalentGathering.Leans(Genre.RnB, 1960, .04)["new_orleans"] > SceneTalentGathering.Leans(Genre.RnB, 1960, .04)["nashville"], "New Orleans is a better R&B town than Nashville");
            Check(SceneTalentGathering.Settle(null, 7, "x", Genre.Country, 1960, 1, .04) == null, "an act with no town keeps none");
        }
        GD.Print($"LOCAL_TYPE_MIX_CHECK_PASS checks={checks} rock chart 1960: {string.Join(" ", LocalTypeMix.Chart(Genre.RockAndRoll, 1960).Select(x => x.ToString("0.00")))}");
    }
}
