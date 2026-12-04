using System;
using System.Collections.Generic;
using UnityEngine;

// A fulfilled recipe around one anchor piece, before the habitat service decides whether it is pending or inhabited.
public sealed class HabitatCandidate
{
    public HabitatSpecies Species { get; }
    public int AnchorHandle { get; }
    public Vector3 AnchorPosition { get; }
    // Mean position of the contributing decor.
    public Vector3 Center { get; }
    public float Radius { get; }
    public IReadOnlyList<int> ContributingHandles { get; }
    public int MatchCount => ContributingHandles.Count;
    public float WellnessBonus { get; }
    public int Residents { get; }
    public bool Established { get; }

    public HabitatCandidate(HabitatSpecies species, int anchorHandle, Vector3 anchorPosition, Vector3 center, float radius,
                            IReadOnlyList<int> contributingHandles, float wellnessBonus, int residents, bool established)
    {
        Species = species;
        AnchorHandle = anchorHandle;
        AnchorPosition = anchorPosition;
        Center = center;
        Radius = radius;
        ContributingHandles = contributingHandles;
        WellnessBonus = wellnessBonus;
        Residents = residents;
        Established = established;
    }
}

public enum HabitatShortfallKind
{
    // Pieces of one kind (anchor or requirement): "noch 1 Schwamm".
    Pieces = 0,
    // Different decor ids: "noch 2 Sorten".
    DistinctIds = 1,
    // A required category without any piece: "noch 1 Weichkoralle".
    Category = 2,
    // The reef state is too low: "ab Riff-Zustand „Wiederhergestellt“".
    ReefState = 3,
}

public readonly struct HabitatShortfall
{
    public HabitatShortfallKind Kind { get; }
    public int Amount { get; }
    public string Text { get; }

    public HabitatShortfall(HabitatShortfallKind kind, int amount, string text)
    {
        Kind = kind;
        Amount = amount;
        Text = text;
    }
}

// What one species needs at a position (decor build HUD, planning view). Built by HabitatRules.Progress.
public sealed class HabitatProgress
{
    public HabitatSpecies Species { get; internal set; }
    // The recipe holds at this spot (with the hypothetical piece, if one was given).
    public bool IsFulfilled { get; internal set; }
    // The recipe held there before the hypothetical piece (equals IsFulfilled without one).
    public bool WasFulfilled { get; internal set; }
    // The hypothetical piece is the anchor or counts for the recipe.
    public bool HypotheticalCounts { get; internal set; }
    // Placed anchor the progress was measured around; HabitatRules.NoAnchor when none stands in reach yet
    // (then the position itself is taken as the anchor spot), HabitatRules.HypotheticalHandle for the hypothetical piece.
    public int AnchorHandle { get; internal set; }
    public Vector3 AnchorPosition { get; internal set; }
    // Horizontal distance from the asked position to that anchor (0 without one).
    public float Distance { get; internal set; }
    // Sum of the missing pieces (the reef state is not counted).
    public int MissingCount { get; internal set; }
    public bool ReefStateTooLow { get; internal set; }
    public ReefState RequiredState { get; internal set; }
    public IReadOnlyList<HabitatShortfall> Missing => _missing;
    // "erfüllt" or the shortfalls joined: "noch 1 Schwamm · ab Riff-Zustand „Wiederhergestellt“".
    public string Text { get; internal set; }
    // Set by IHabitatService.Progress: the habitat (inhabited or pending) of this species around that anchor.
    public Habitat Existing { get; internal set; }

    internal readonly List<HabitatShortfall> _missing = new List<HabitatShortfall>();
}

// The habitat rules in one place (pure): which recipes the placed decor fulfils, merging and capping, and what is
// still missing at a position. The habitat service only adds timers and identity on top.
public static class HabitatRules
{
    public const int NoAnchor = 0;
    // Handle of the hypothetical piece in Progress (real handles start at 1).
    public const int HypotheticalHandle = -1;
    public const string FulfilledText = "erfüllt";

    // ── Matching ─────────────────────────────────────────────────────────────

    public static bool Matches(HabitatMatch match, string decorId, Func<string, string> categoryOf)
    {
        if (match == null || DecorId.Normalize(decorId).Length == 0) return false;
        switch (match.kind)
        {
            case HabitatMatchKind.DecorIds:
                if (match.decorIds == null) return false;
                foreach (string id in match.decorIds)
                    if (DecorId.Matches(id, decorId)) return true;
                return false;
            case HabitatMatchKind.Category:
                return SameCategory(CategoryOf(decorId, categoryOf), match.category);
            default:
                return true;
        }
    }

    public static bool SameCategory(string a, string b) =>
        string.Equals(DecorCoralCatalog.CategoryName(a), DecorCoralCatalog.CategoryName(b), StringComparison.OrdinalIgnoreCase);

    private static string CategoryOf(string decorId, Func<string, string> categoryOf) =>
        DecorCoralCatalog.CategoryName(categoryOf != null ? categoryOf(decorId) : null);

    public static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    // ── Candidates ──────────────────────────────────────────────────────────

    // Fills results with the habitats the placed decor supports right now, sorted by species, then anchor handle.
    //   • every anchor piece whose recipe holds is a candidate (one piece may count for several species);
    //   • same species: anchors closer than 2 × radius merge into one habitat — the established one wins (isEstablished:
    //     already pending or inhabited, so a new piece never swaps a living family's identity), then more matching
    //     decor, then the smaller handle; the same order caps maxHabitatsPerSpecies;
    //   • then maxResidents over all species (residentsPerHabitat, 1 without): established habitats first, then the
    //     larger wellness bonus (the rarer, harder recipe), more decor, species, handle; first fit — a habitat that
    //     does not fit is dropped, a smaller one after it can still take the remaining room.
    public static void FindCandidates(IReadOnlyList<DecorPlacement> placements, HabitatRuleSettings settings,
                                      ReefState reefState, Func<string, string> categoryOf,
                                      Func<HabitatSpecies, int> residentsPerHabitat,
                                      Func<HabitatSpecies, int, bool> isEstablished, List<HabitatCandidate> results)
    {
        results.Clear();
        if (placements == null || settings?.recipes == null) return;

        var all = new List<HabitatCandidate>();
        var perSpecies = new List<HabitatCandidate>();
        var accepted = new List<HabitatCandidate>();
        var seen = new HashSet<HabitatSpecies>();
        var inRange = new List<DecorPlacement>();
        foreach (HabitatRecipe recipe in settings.recipes)
        {
            if (recipe == null || !seen.Add(recipe.species) || reefState < recipe.minReefState) continue;
            int residents = Mathf.Max(1, residentsPerHabitat?.Invoke(recipe.species) ?? 1);
            perSpecies.Clear();
            foreach (DecorPlacement anchor in placements)
            {
                if (anchor == null || !Matches(recipe.anchor, anchor.Id, categoryOf)) continue;
                Collect(placements, anchor.Position, recipe.radius, null, inRange);
                if (!IsMet(recipe, inRange, categoryOf)) continue;
                var contributing = new List<int>();
                Vector3 sum = Vector3.zero;
                foreach (DecorPlacement piece in inRange)
                {
                    if (piece != anchor && !Contributes(recipe, piece.Id, categoryOf)) continue;
                    contributing.Add(piece.Handle);
                    sum += piece.Position;
                }
                bool established = isEstablished != null && isEstablished(recipe.species, anchor.Handle);
                perSpecies.Add(new HabitatCandidate(recipe.species, anchor.Handle, anchor.Position,
                    sum / contributing.Count, recipe.radius, contributing, Mathf.Max(0f, recipe.wellnessBonus),
                    residents, established));
            }

            perSpecies.Sort(CompareWithinSpecies);
            accepted.Clear();
            foreach (HabitatCandidate candidate in perSpecies)
            {
                if (accepted.Count >= settings.maxHabitatsPerSpecies) break;
                bool merged = false;
                foreach (HabitatCandidate other in accepted)
                    if (HorizontalDistance(other.AnchorPosition, candidate.AnchorPosition) < 2f * recipe.radius)
                    {
                        merged = true;
                        break;
                    }
                if (!merged) accepted.Add(candidate);
            }
            all.AddRange(accepted);
        }

        all.Sort(CompareForResidents);
        int room = settings.maxResidents;
        foreach (HabitatCandidate candidate in all)
        {
            if (candidate.Residents > room) continue;
            room -= candidate.Residents;
            results.Add(candidate);
        }
        results.Sort((a, b) => a.Species != b.Species ? a.Species.CompareTo(b.Species) : a.AnchorHandle.CompareTo(b.AnchorHandle));
    }

    private static int CompareWithinSpecies(HabitatCandidate a, HabitatCandidate b)
    {
        if (a.Established != b.Established) return a.Established ? -1 : 1;
        if (a.MatchCount != b.MatchCount) return b.MatchCount.CompareTo(a.MatchCount);
        return a.AnchorHandle.CompareTo(b.AnchorHandle);
    }

    private static int CompareForResidents(HabitatCandidate a, HabitatCandidate b)
    {
        if (a.Established != b.Established) return a.Established ? -1 : 1;
        if (!Mathf.Approximately(a.WellnessBonus, b.WellnessBonus)) return b.WellnessBonus.CompareTo(a.WellnessBonus);
        if (a.MatchCount != b.MatchCount) return b.MatchCount.CompareTo(a.MatchCount);
        if (a.Species != b.Species) return a.Species.CompareTo(b.Species);
        return a.AnchorHandle.CompareTo(b.AnchorHandle);
    }

    // Whether the recipe holds for these pieces (all within its radius around the anchor, anchor included).
    public static bool IsMet(HabitatRecipe recipe, IReadOnlyList<DecorPlacement> inRange, Func<string, string> categoryOf)
    {
        if (recipe.requirements != null)
            foreach (HabitatRequirement requirement in recipe.requirements)
            {
                if (requirement == null) continue;
                int count = 0;
                foreach (DecorPlacement piece in inRange)
                    if (Matches(requirement.match, piece.Id, categoryOf)) count++;
                if (count < requirement.minCount) return false;
            }
        if (recipe.minDistinctIds > 0 && DistinctIds(inRange, null) < recipe.minDistinctIds) return false;
        if (recipe.requiredCategories != null)
            foreach (string category in recipe.requiredCategories)
                if (!string.IsNullOrWhiteSpace(category) && !HasCategory(inRange, category, categoryOf, null)) return false;
        return true;
    }

    // Pieces that make the habitat (its centre, ContributingHandles): those a requirement asks for — or all of them
    // when the recipe asks for variety (distinct sorts or categories).
    private static bool Contributes(HabitatRecipe recipe, string decorId, Func<string, string> categoryOf)
    {
        if (recipe.minDistinctIds > 0 || (recipe.requiredCategories != null && recipe.requiredCategories.Count > 0))
            return true;
        if (recipe.requirements == null) return false;
        foreach (HabitatRequirement requirement in recipe.requirements)
            if (requirement != null && Matches(requirement.match, decorId, categoryOf)) return true;
        return false;
    }

    private static void Collect(IReadOnlyList<DecorPlacement> placements, Vector3 center, float radius,
                                DecorPlacement extra, List<DecorPlacement> inRange)
    {
        inRange.Clear();
        foreach (DecorPlacement piece in placements)
            if (piece != null && HorizontalDistance(piece.Position, center) <= radius) inRange.Add(piece);
        if (extra != null && !inRange.Contains(extra)) inRange.Add(extra);
    }

    private static int DistinctIds(IReadOnlyList<DecorPlacement> pieces, HashSet<string> buffer)
    {
        buffer ??= new HashSet<string>();
        buffer.Clear();
        foreach (DecorPlacement piece in pieces)
        {
            string id = DecorId.Normalize(piece.Id);
            if (id.Length > 0) buffer.Add(id);
        }
        return buffer.Count;
    }

    private static bool HasCategory(IReadOnlyList<DecorPlacement> pieces, string category, Func<string, string> categoryOf,
                                    string extraCategory)
    {
        if (extraCategory != null && SameCategory(extraCategory, category)) return true;
        foreach (DecorPlacement piece in pieces)
            if (SameCategory(CategoryOf(piece.Id, categoryOf), category)) return true;
        return false;
    }

    // ── Progress ────────────────────────────────────────────────────────────

    // What each species still needs at position — optionally with one more piece (hypotheticalDecorId) set down
    // there and with the record ignoreHandle left out (the piece being carried in the build mode). Measured around
    // the placed anchor within the recipe radius that is missing the least (then nearest); with none in reach the
    // position itself is the anchor spot and the anchor counts as missing. Sorted: fulfilled first, then fewest
    // missing pieces, then reef state ok, then nearest anchor, then species.
    public static List<HabitatProgress> Progress(IReadOnlyList<DecorPlacement> placements, HabitatRuleSettings settings,
                                                 ReefState reefState, Func<string, string> categoryOf,
                                                 Func<string, string> displayName, Vector3 position,
                                                 string hypotheticalDecorId = null, int ignoreHandle = NoAnchor)
    {
        var results = new List<HabitatProgress>();
        if (settings?.recipes == null) return results;

        var pieces = new List<DecorPlacement>();
        if (placements != null)
            foreach (DecorPlacement placement in placements)
                if (placement != null && (ignoreHandle == NoAnchor || placement.Handle != ignoreHandle)) pieces.Add(placement);
        DecorPlacement hypothetical = DecorId.Normalize(hypotheticalDecorId).Length > 0
            ? new DecorPlacement(HypotheticalHandle, DecorId.Normalize(hypotheticalDecorId), position, Quaternion.identity, 1f)
            : null;
        var withPiece = new List<DecorPlacement>(pieces);
        if (hypothetical != null) withPiece.Add(hypothetical);

        var seen = new HashSet<HabitatSpecies>();
        var scratch = new Scratch();
        foreach (HabitatRecipe recipe in settings.recipes)
        {
            if (recipe == null || !seen.Add(recipe.species)) continue;
            var progress = new HabitatProgress { Species = recipe.species };
            Best(recipe, withPiece, position, reefState, categoryOf, displayName, scratch, progress, out bool counts);
            progress.HypotheticalCounts = hypothetical != null && counts;
            if (hypothetical == null) progress.WasFulfilled = progress.IsFulfilled;
            else
            {
                var before = new HabitatProgress();
                Best(recipe, pieces, position, reefState, categoryOf, displayName, scratch, before, out _);
                progress.WasFulfilled = before.IsFulfilled;
            }
            results.Add(progress);
        }
        results.Sort(CompareProgress);
        return results;
    }

    private static int CompareProgress(HabitatProgress a, HabitatProgress b)
    {
        if (a.IsFulfilled != b.IsFulfilled) return a.IsFulfilled ? -1 : 1;
        if (a.MissingCount != b.MissingCount) return a.MissingCount.CompareTo(b.MissingCount);
        if (a.ReefStateTooLow != b.ReefStateTooLow) return a.ReefStateTooLow ? 1 : -1;
        if (!Mathf.Approximately(a.Distance, b.Distance)) return a.Distance.CompareTo(b.Distance);
        return a.Species.CompareTo(b.Species);
    }

    private sealed class Scratch
    {
        public readonly List<DecorPlacement> InRange = new List<DecorPlacement>();
        public readonly HashSet<string> Ids = new HashSet<string>();
        public readonly List<(string key, string singular, string plural, int amount)> Pieces =
            new List<(string, string, string, int)>();
    }

    private static void Best(HabitatRecipe recipe, List<DecorPlacement> pieces, Vector3 position, ReefState reefState,
                             Func<string, string> categoryOf, Func<string, string> displayName, Scratch scratch,
                             HabitatProgress into, out bool hypotheticalCounts)
    {
        DecorPlacement bestAnchor = null;
        int bestMissing = int.MaxValue;
        float bestDistance = float.MaxValue;
        foreach (DecorPlacement anchor in pieces)
        {
            if (!Matches(recipe.anchor, anchor.Id, categoryOf)) continue;
            float distance = HorizontalDistance(anchor.Position, position);
            if (distance > recipe.radius) continue;
            int missing = Measure(recipe, pieces, anchor, null, reefState, categoryOf, displayName, scratch, null);
            if (missing < bestMissing || (missing == bestMissing &&
                (distance < bestDistance - 1e-4f || (Mathf.Abs(distance - bestDistance) <= 1e-4f && anchor.Handle < bestAnchor.Handle))))
            {
                bestAnchor = anchor;
                bestMissing = missing;
                bestDistance = distance;
            }
        }

        into._missing.Clear();
        hypotheticalCounts = false;
        if (bestAnchor != null)
        {
            Measure(recipe, pieces, bestAnchor, null, reefState, categoryOf, displayName, scratch, into);
            into.AnchorHandle = bestAnchor.Handle;
            into.AnchorPosition = bestAnchor.Position;
            into.Distance = bestDistance;
            hypotheticalCounts = bestAnchor.Handle == HypotheticalHandle ||
                                 (Contains(scratch.InRange, HypotheticalHandle) && Contributes(recipe, HypotheticalId(pieces), categoryOf));
        }
        else
        {
            var virtualAnchor = new DecorPlacement(NoAnchor, VirtualAnchorId(recipe.anchor), position, Quaternion.identity, 1f);
            Measure(recipe, pieces, virtualAnchor, recipe.anchor, reefState, categoryOf, displayName, scratch, into);
            into.AnchorHandle = NoAnchor;
            into.AnchorPosition = position;
            into.Distance = 0f;
            hypotheticalCounts = Contains(scratch.InRange, HypotheticalHandle) && Contributes(recipe, HypotheticalId(pieces), categoryOf);
        }
    }

    private static bool Contains(List<DecorPlacement> pieces, int handle)
    {
        foreach (DecorPlacement piece in pieces)
            if (piece.Handle == handle) return true;
        return false;
    }

    private static string HypotheticalId(List<DecorPlacement> pieces)
    {
        foreach (DecorPlacement piece in pieces)
            if (piece.Handle == HypotheticalHandle) return piece.Id;
        return null;
    }

    // The virtual anchor (none placed yet) stands for "one more piece like the anchor": its id counts as a sort and
    // for requirements it would match, so "≥ 3 Steinkorallen" around a missing stony anchor reads "noch 3 Steinkorallen".
    private static string VirtualAnchorId(HabitatMatch anchor) =>
        anchor != null && anchor.kind == HabitatMatchKind.DecorIds && anchor.decorIds != null && anchor.decorIds.Count > 0
            ? DecorId.Normalize(anchor.decorIds[0])
            : null;

    // Missing pieces around anchor (reef state not counted); fills into's shortfalls and text when into is given.
    // missingAnchor: the anchor is virtual and itself one missing piece of this kind.
    private static int Measure(HabitatRecipe recipe, List<DecorPlacement> pieces, DecorPlacement anchor,
                               HabitatMatch missingAnchor, ReefState reefState, Func<string, string> categoryOf,
                               Func<string, string> displayName, Scratch scratch, HabitatProgress into)
    {
        Collect(pieces, anchor.Position, recipe.radius, null, scratch.InRange);
        bool virtualAnchor = missingAnchor != null;
        string virtualCategory = null;
        if (virtualAnchor)
            virtualCategory = missingAnchor.kind == HabitatMatchKind.Category ? missingAnchor.category
                : anchor.Id != null ? CategoryOf(anchor.Id, categoryOf) : null;

        scratch.Pieces.Clear();
        if (virtualAnchor) AddPieces(scratch, missingAnchor, 1, displayName);
        if (recipe.requirements != null)
            foreach (HabitatRequirement requirement in recipe.requirements)
            {
                if (requirement == null) continue;
                int count = 0;
                foreach (DecorPlacement piece in scratch.InRange)
                    if (Matches(requirement.match, piece.Id, categoryOf)) count++;
                if (virtualAnchor && VirtualMatches(missingAnchor, anchor.Id, requirement.match, categoryOf)) count++;
                if (count < requirement.minCount) AddPieces(scratch, requirement.match, requirement.minCount - count, displayName);
            }

        int missing = 0;
        foreach (var entry in scratch.Pieces) missing += entry.amount;

        int distinctMissing = 0;
        if (recipe.minDistinctIds > 0)
        {
            int distinct = DistinctIds(scratch.InRange, scratch.Ids);
            if (virtualAnchor && anchor.Id != null && scratch.Ids.Add(anchor.Id)) distinct++;
            distinctMissing = Mathf.Max(0, recipe.minDistinctIds - distinct);
        }

        int categoriesMissing = 0;
        List<string> missingCategories = null;
        if (recipe.requiredCategories != null)
            foreach (string category in recipe.requiredCategories)
            {
                if (string.IsNullOrWhiteSpace(category)) continue;
                if (HasCategory(scratch.InRange, category, categoryOf, virtualAnchor ? virtualCategory : null)) continue;
                categoriesMissing++;
                if (into != null) (missingCategories ??= new List<string>()).Add(category);
            }

        // Pieces already missing cover a missing sort or category only partly; the larger gap is what is really needed.
        int total = Mathf.Max(missing, Mathf.Max(distinctMissing, categoriesMissing));
        if (into == null) return total;

        foreach (var entry in scratch.Pieces)
            into._missing.Add(new HabitatShortfall(HabitatShortfallKind.Pieces, entry.amount,
                "noch " + entry.amount + " " + (entry.amount == 1 ? entry.singular : entry.plural)));
        if (distinctMissing > 0)
            into._missing.Add(new HabitatShortfall(HabitatShortfallKind.DistinctIds, distinctMissing,
                "noch " + distinctMissing + " " + (distinctMissing == 1 ? "Sorte" : "Sorten")));
        if (missingCategories != null)
            foreach (string category in missingCategories)
                into._missing.Add(new HabitatShortfall(HabitatShortfallKind.Category, 1, "noch 1 " + CategoryNoun(category, 1)));

        into.ReefStateTooLow = reefState < recipe.minReefState;
        into.RequiredState = recipe.minReefState;
        if (into.ReefStateTooLow)
            into._missing.Add(new HabitatShortfall(HabitatShortfallKind.ReefState, 0,
                "ab Riff-Zustand „" + ReefStateLabels.Name(recipe.minReefState) + "“"));
        into.MissingCount = total;
        into.IsFulfilled = into._missing.Count == 0;
        into.Text = into.IsFulfilled ? FulfilledText : JoinTexts(into._missing);
        return total;
    }

    private static bool VirtualMatches(HabitatMatch anchor, string anchorId, HabitatMatch requirement,
                                       Func<string, string> categoryOf)
    {
        switch (requirement.kind)
        {
            case HabitatMatchKind.Any:
                return true;
            case HabitatMatchKind.Category:
                if (anchor.kind == HabitatMatchKind.Category) return SameCategory(anchor.category, requirement.category);
                return anchorId != null && Matches(requirement, anchorId, categoryOf);
            default:
                return anchorId != null && Matches(requirement, anchorId, categoryOf);
        }
    }

    private static void AddPieces(Scratch scratch, HabitatMatch match, int amount, Func<string, string> displayName)
    {
        string key = MatchKey(match);
        for (int i = 0; i < scratch.Pieces.Count; i++)
            if (scratch.Pieces[i].key == key)
            {
                var entry = scratch.Pieces[i];
                scratch.Pieces[i] = (entry.key, entry.singular, entry.plural, entry.amount + amount);
                return;
            }
        scratch.Pieces.Add((key, Noun(match, 1, displayName), Noun(match, 2, displayName), amount));
    }

    internal static string MatchKey(HabitatMatch match)
    {
        switch (match.kind)
        {
            case HabitatMatchKind.DecorIds:
                var ids = new List<string>();
                if (match.decorIds != null)
                    foreach (string id in match.decorIds) ids.Add(DecorId.Normalize(id));
                ids.Sort(StringComparer.Ordinal);
                return "ids:" + string.Join(",", ids);
            case HabitatMatchKind.Category:
                return "cat:" + DecorCoralCatalog.CategoryName(match.category).ToLowerInvariant();
            default:
                return "any";
        }
    }

    // Name of the pieces a match asks for: the configured noun, else the catalog name (ids) or category noun.
    public static string Noun(HabitatMatch match, int count, Func<string, string> displayName)
    {
        string singular = match.nounSingular, plural = match.nounPlural;
        if (!string.IsNullOrWhiteSpace(singular))
            return count == 1 || string.IsNullOrWhiteSpace(plural) ? singular.Trim() : plural.Trim();
        switch (match.kind)
        {
            case HabitatMatchKind.DecorIds:
                string id = match.decorIds != null && match.decorIds.Count > 0 ? match.decorIds[0] : string.Empty;
                string name = displayName != null ? displayName(id) : null;
                return string.IsNullOrWhiteSpace(name) ? id : name;
            case HabitatMatchKind.Category:
                return CategoryNoun(match.category, count);
            default:
                return count == 1 ? "Deko-Stück" : "Deko-Stücke";
        }
    }

    public static string CategoryNoun(string category, int count)
    {
        string name = DecorCoralCatalog.CategoryName(category);
        if (SameCategory(name, DecorCoralCatalog.SoftCorals)) return count == 1 ? "Weichkoralle" : "Weichkorallen";
        if (SameCategory(name, DecorCoralCatalog.StonyCorals)) return count == 1 ? "Steinkoralle" : "Steinkorallen";
        if (SameCategory(name, DecorCoralCatalog.SpongesAndFans)) return count == 1 ? "Schwamm oder Fächer" : "Schwämme oder Fächer";
        return name;
    }

    private static string JoinTexts(List<HabitatShortfall> shortfalls)
    {
        var parts = new string[shortfalls.Count];
        for (int i = 0; i < shortfalls.Count; i++) parts[i] = shortfalls[i].Text;
        return string.Join(" · ", parts);
    }
}
