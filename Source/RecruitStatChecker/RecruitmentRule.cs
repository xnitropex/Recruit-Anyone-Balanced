namespace RecruitStatChecker;

public static class RecruitmentRule
{
    // Both permanent stats must be strictly higher; equal stats are not sufficient.
    public static bool Allows(float playerStrength, float playerAttack, float prisonerStrength, float prisonerAttack) =>
        float.IsFinite(playerStrength) && float.IsFinite(playerAttack) &&
        float.IsFinite(prisonerStrength) && float.IsFinite(prisonerAttack) &&
        playerStrength > prisonerStrength && playerAttack > prisonerAttack;
}
