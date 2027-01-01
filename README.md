# Recruit ANYONE Balanced [Meitou]

**Development snapshot — v0.1.2. Not yet a public release.**

A balanced, standalone variant of [Recruit ANYONE v1](https://steamcommunity.com/sharedfiles/filedetails/?id=1672832964) by SureI'llHaveIt, maintained by Nitropex.

## Recruitment rules

- The player character speaking must have strictly higher stored Strength **and** Melee Attack than the prisoner.
- Equal or lower values in either stat mean refusal.
- Temporary modifiers, injuries, hunger, equipment and other party members do not affect the check.
- 88 original roleplay responses across three recruitment dialogue paths.
- Existing original mod coverage is retained; this does not automatically add dialogue to previously unsupported NPCs.

The game mod is intended for Meitou 0.60.0 and 0.61.0. It does not work with the vanilla-only game. Disable the original Recruit ANYONE and competing universal recruitment patches before testing the standalone variant.

## Repository layout

- `Source/RecruitStatChecker/`: C# plugin and pure stat comparison rule.
- `Source/Rules.Tests/`: independent stat-rule tests.
- `Source/Integration.Tests/`: synthetic tests for the actual Meitou engine.
- `Source/DataGenerator/`: Python generator and configurable dialogue pools.
- `Source/engine-test-results-*.txt`: prior v0.1.2 integration test results.
- `Recruit Anyone Balanced/meitou.json`: runtime manifest.

No original Workshop data, game binaries or compiled DLLs are included in this source-only snapshot.

## Build locally (PowerShell)

Requires the .NET 11 SDK, Python 3 and NuGet access. Obtain the original mod from its author/Workshop separately; the generator expects the original v1 .mod file or its matching ZIP.

```powershell
dotnet build .\Source\RecruitStatChecker -c Release
dotnet run --project .\Source\Rules.Tests -c Release
Copy-Item .\Source\RecruitStatChecker\bin\Release\net11.0\RecruitStatChecker.dll '.\Recruit Anyone Balanced\'
python .\Source\DataGenerator\build_data.py 'PATH-TO-ORIGINAL-MOD' '.\Recruit Anyone Balanced\Recruit Anyone Balanced.mod'
```

For optional engine-level tests, build with `-p:MeitouEngineDir=<managed engine DLL directory>` and pass the generated .mod path and engine DLL directory to the test executable.

The v0.1.2 snapshot was tested against actual Meitou 0.60.0 and 0.61.0 engine DLLs. It uses an internal recruitment-method hook; compatibility with later releases is not assumed.

## Numbers

Temporary private-test codes only (not an allocated block):

| Code | Pool | Purpose |
| --- | --- | --- |
| 984521 | Dialogue condition | Stat eligibility |
| 984522 | Dialogue effect | Guarded recruitment |
| 984523 | Dialogue effect | Refusal logging |

## Before public release

- [ ] Verify permission to redistribute a modified standalone version of the original mod.
- [ ] Request a block via the [Meitou number registry](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/numbers.md).
- [ ] Update all three code values together in the C# plugin and data generator.
- [ ] Regenerate the mod, rebuild the DLL and repeat integration tests.
- [ ] Select an appropriate source-code license and keep original mod attribution and applicable terms.
- [ ] Prepare a Workshop-specific preview, description and release package.
- [ ] Verify a fresh installation from a private Workshop item, then publish.

This repository does not claim ownership of the original mod or grant redistribution rights to that mod.
