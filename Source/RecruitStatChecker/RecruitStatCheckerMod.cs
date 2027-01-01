using System.Reflection;
using HarmonyLib;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Dialogue;

namespace RecruitStatChecker;

public sealed class RecruitStatCheckerMod : IMod
{
    // Private experimental codes; request a reserved block before publishing publicly.
    private const int EligibilityCondition = 984521;
    private const int GuardedRecruitEffect = 984522;
    private const int RefusalLogEffect = 984523;

    private static readonly Dictionary<string, bool> RecruitmentLines = new(StringComparer.Ordinal)
    {
        ["4998398-Recruit Anyone.mod"] = false, // standard recruit
        ["4998453-Recruit Anyone.mod"] = true,  // recruit and appearance editor
        ["4998441-Recruit Anyone.mod"] = true   // plastic surgeon's separate dialogue
    };

    private static MethodInfo? _vanillaRecruit;
    private const string Refusal = "You're too weak. I won't follow someone like you.";

    public void Initialize(ModContext c)
    {
        // Unknown custom effects are no-ops in Meitou. The data no longer contains a native join effect.
        // Without this patch (e.g. wrong version), even an incorrectly displayed success line cannot recruit.
        c.AddDialogueCondition(EligibilityCondition, EvaluateCondition);
        c.AddDialogueEffect(GuardedRecruitEffect, act =>
        {
            Console.Error.WriteLine("[RecruitStatChecker] Guard did not intercept recruit. Recruitment blocked.");
            act.World.Post("Recruit Stat Checker: recruitment blocked because its guard was unavailable.");
        });
        c.AddDialogueEffect(RefusalLogEffect, act => LogAttempt(act.World, act.Speaker, act.Target, "REFUSED"));
        InstallGuard(c.Harmony);
        c.Log("Recruit Stat Checker ready: strict base Strength AND Melee Attack; 3 recruitment paths guarded.");
    }

    private static bool EvaluateCondition(DialogueCheck check) => check.Matches(
        ReadStats(check.World, check.Speaker, check.Subject, out var stats) && stats.Allowed);

    private static void InstallGuard(Harmony harmony)
    {
        var runActions = AccessTools.DeclaredMethod(typeof(DialogueSystem), "RunActions")
            ?? throw new MissingMethodException(nameof(DialogueSystem), "RunActions");
        _vanillaRecruit = AccessTools.DeclaredMethod(typeof(DialogueSystem), "Recruit")
            ?? throw new MissingMethodException(nameof(DialogueSystem), "Recruit");
        var prefix = AccessTools.DeclaredMethod(typeof(RecruitStatCheckerMod), nameof(GuardRecruit))
            ?? throw new MissingMethodException(nameof(RecruitStatCheckerMod), nameof(GuardRecruit));

        harmony.Patch(runActions, prefix: new HarmonyMethod(prefix) { priority = Priority.First });
    }

    private readonly record struct Comparison(float PlayerStrength, float PlayerAttack, float PrisonerStrength, float PrisonerAttack)
    {
        public bool Allowed => RecruitmentRule.Allows(PlayerStrength, PlayerAttack, PrisonerStrength, PrisonerAttack);
        public override string ToString() => FormattableString.Invariant(
            $"player STR={PlayerStrength:0.##} ATK={PlayerAttack:0.##}; prisoner STR={PrisonerStrength:0.##} ATK={PrisonerAttack:0.##}");
    }

    private static bool ReadStats(World world, CharacterId npc, CharacterId player, out Comparison result)
    {
        result = default;
        if (npc == player || !world.Characters.TryResolveNext(npc, out int n) ||
            !world.Characters.TryResolveNext(player, out int p)) return false;
        if (world.Characters.Cold(n) is not { IsPlayer: false, Stats: { } ns } ||
            world.Characters.Cold(p) is not { IsPlayer: true, Stats: { } ps }) return false;
        result = new(ps.Stored(StatsEnumerated.Strength), ps.Stored(StatsEnumerated.MeleeAttack),
            ns.Stored(StatsEnumerated.Strength), ns.Stored(StatsEnumerated.MeleeAttack));
        return true;
    }

    private static void LogAttempt(World world, CharacterId npc, CharacterId player, string outcome)
    {
        string detail = ReadStats(world, npc, player, out var stats) ? stats.ToString() : "character stats unavailable";
        Console.WriteLine($"[RecruitStatChecker] {outcome}: {detail}");
    }

    // Harmony receives the original conversation object (a private nested Meitou type) as object.
    // The goal is to preserve the exact original recruit/squad-cap/appearance-editor implementation.
    // Scoped to our three original dialogue line IDs. All other dialogue remains untouched.
    private static bool GuardRecruit(DialogueSystem __instance, World world, object c, DialogueNode line,
        CharacterId me, CharacterId target, ref bool __result)
    {
        if (!RecruitmentLines.TryGetValue(line.StringId, out bool withEditor)) return true;
        __result = false;
        if (line.Effects.Count != 1 || line.Effects[0].Action != GuardedRecruitEffect)
        {
            Console.Error.WriteLine("[RecruitStatChecker] Recruitment record changed by another mod; blocked.");
            world.Post("Recruit Stat Checker: conflicting recruitment dialogue; recruitment blocked.");
            return false;
        }
        if (!ReadStats(world, me, target, out var comparison) || !comparison.Allowed)
        {
            LogAttempt(world, me, target, "REFUSED (final check)");
            world.Post(Refusal);
            return false;
        }
        try
        {
            LogAttempt(world, me, target, "ALLOWED");
            // The same engine method that previously handled DA_JOIN_SQUAD_FAST / WITH_EDIT.
            __result = _vanillaRecruit?.Invoke(__instance, new object[] { world, c, me, withEditor }) is true;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[RecruitStatChecker] Recruit invocation failed: {ex}");
            world.Post("Recruit Stat Checker: recruitment failed; see the Meitou log.");
        }
        return false;
    }
}
