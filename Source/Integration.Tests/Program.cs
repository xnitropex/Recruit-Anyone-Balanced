using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;
using RecruitStatChecker;

System.Runtime.Loader.AssemblyLoadContext.Default.Resolving += (context,name) => { var p = Path.Combine(Path.GetFullPath(args[1]),name.Name+".dll");return File.Exists(p)?context.LoadFromAssemblyPath(p):null; };
void Assert(bool pass, string name) { if (!pass) throw new Exception("FAIL: " + name); Console.WriteLine("PASS: " + name); }
using var stream = File.OpenRead(args[0]);
var file = FcsReader.Read(stream);
Assert(file.Records.Count == 712,"engine itself parses 712 records");
var selected = new FcsFile();
var ids = new[] {"4998398-Recruit Anyone.mod", "4998453-Recruit Anyone.mod", "4998441-Recruit Anyone.mod"};
var parents = new[] {"4998393-Recruit Anyone.mod", "4998452-Recruit Anyone.mod", "4998440-Recruit Anyone.mod"};
var lookup = file.Records.ToDictionary(x => x.StringId);
var seen = new HashSet<string>();
void Collect(string id)
{
    if (!seen.Add(id)) return;
    var r=lookup[id];selected.Records.Add(r);
    foreach(var list in r.References.Values) foreach(var link in list) Collect(link.TargetStringId);
}
foreach (var parent in parents) Collect(parent);
FcsRecord Rec(string id,FcsRecordType type,string name) => new(){StringId=id,RecordType=type,Name=name,Flags=16};
selected.Records.Add(Rec("204-gamedata.base",FcsRecordType.Faction,"Nameless"));
selected.Records.Add(Rec("test-npc-faction",FcsRecordType.Faction,"NPCs"));
var db=new GameDatabase();db.Apply(selected,"Recruit Anyone Balanced.mod");
var data=PopulationData.Create(db,[]);
var dialogue=new DialogueSystem(data);
var ground=new OpenGroundWalkability((_,_)=>150);
using var world=new World(new WorldSettings{Seed=5,Threads=1,PublishSnapshots=false},ground,[new MovementSystem(new PathService(ground,true)),dialogue]);
world.Player.Faction=data.PlayerFaction;
CharacterId Spawn(string name,bool isPlayer,float s,float a){
    int f=isPlayer?data.PlayerFaction:data.FactionIndex("test-npc-faction");
    var squad=new Squad{Id=world.Squads.NextId(),TemplateId="t",Faction=f,HomeCentre=Vector2.Zero,HomeRadius=10};world.Squads.Add(squad);
    var cold=new CharacterCold{Name=name,Faction=f,IsPlayer=isPlayer,Inventory=new Inventory(),SquadId=squad.Id,Stats=new CharacterStats()};
    cold.Stats[StatsEnumerated.Strength]=s;cold.Stats[StatsEnumerated.MeleeAttack]=a;
    var id=world.Characters.Spawn(new CharacterHot{Position=new Vector3(0,150,0),Health=100,MaxSpeed=60,WalkSpeed=15,Task=(byte)CharacterTask.Idle},cold,0);
    squad.Members.Add(id);squad.Leader=id;return id;
}
CharacterCold Get(CharacterId x) => world.Characters.TryResolveNext(x,out int slot)?world.Characters.Cold(slot)!:throw new Exception("missing char");
var weak=Spawn("Weak",true,19,12);var strong=Spawn("Strong",true,50,50);var npc=Spawn("Prisoner",false,28,26);
var type=typeof(RecruitStatCheckerMod);
MethodInfo M(string name)=>type.GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static)!;
var eval=M("EvaluateCondition").CreateDelegate<DialogueConditionHandler>();
int[] poolCounts = [24,12,8];
var pickText=AccessTools.DeclaredMethod(typeof(DialogueSystem),"PickText");
for(int j=0;j<ids.Length;j++) {
    var success=data.Dialogue.Node(ids[j])!;
    var refusal=data.Dialogue.Node(parents[j])!.Children.Single(x=>x.StringId!=ids[j]);
    foreach(var node in new[]{success,refusal}) {
        Assert(node.Texts.Count==poolCounts[j] && node.Texts.Distinct().Count()==poolCounts[j], "dialogue pool loaded: "+node.StringId);
        var picked=new HashSet<string>();
        for(int k=0;k<1024;k++) picked.Add((string)pickText.Invoke(dialogue,[world,npc,node])!);
        Assert(picked.Count==poolCounts[j], "engine reaches all "+poolCounts[j]+" variants: "+node.StringId);
    }
}
foreach(var (id,parent) in ids.Zip(parents)){
    var node=data.Dialogue.Node(id)!;
    var refuse=data.Dialogue.Node(parent)!.Children.Single(x=>x.StringId!=id);
    Assert(!eval(new(world,npc,weak,node.Conditions.Single())),"weak choice blocked "+id);
    Assert(eval(new(world,npc,weak,refuse.Conditions.Single())),"weak refusal passes "+id);
    Assert(eval(new(world,npc,strong,node.Conditions.Single())),"strong choice passes "+id);
    Assert(!eval(new(world,npc,strong,refuse.Conditions.Single())),"strong refusal blocked "+id);
}
var conversationType=typeof(DialogueSystem).GetNestedType("Conversation",BindingFlags.NonPublic)!;
var runActions=AccessTools.DeclaredMethod(typeof(DialogueSystem),"RunActions");
bool Run(string id,CharacterId player,CharacterId prisoner){
 var conversation=Activator.CreateInstance(conversationType,true)!;
 conversationType.GetField("Npc")!.SetValue(conversation,prisoner);conversationType.GetField("Player")!.SetValue(conversation,player);conversationType.GetField("Event")!.SetValue(conversation,1);
 return (bool)runActions.Invoke(dialogue,[world,conversation,data.Dialogue.Node(id)!,prisoner,Get(prisoner),player,Get(player)])!;
}
// Fake both an overpowering player buff and a severe prisoner's temporary debuff.
Get(weak).Stats!.Modifiers.Set("test.buff",StatsEnumerated.Strength,100);
Get(weak).Stats!.Modifiers.Set("test.buff",StatsEnumerated.MeleeAttack,100);
Get(npc).Stats!.Modifiers.Set("test.debuff",StatsEnumerated.Strength,-20);
Get(npc).Stats!.Modifiers.Set("test.debuff",StatsEnumerated.MeleeAttack,-20);
Assert(!eval(new(world,npc,weak,data.Dialogue.Node(ids[0])!.Conditions.Single())),"temporary stat buffs/debuffs cannot cheat eligibility");
var offlineNpc=Spawn("No DLL",false,1,1);
foreach(var id in ids) { Run(id,strong,offlineNpc);Assert(!Get(offlineNpc).IsPlayer,"missing DLL cannot recruit "+id); }
M("InstallGuard").Invoke(null,[new Harmony("nitropex.recruit.integration.test")]);
Assert(Harmony.GetPatchInfo(AccessTools.DeclaredMethod(typeof(DialogueSystem),"RunActions"))!.Owners.Contains("nitropex.recruit.integration.test"),"actual engine method Harmony-patched");
foreach(var id in ids) {
 Assert(!Run(id,weak,npc)&&!Get(npc).IsPlayer,"direct effect bypass fails "+id);
}
// Strong player and standard vanilla join: the original engine performs the faction/squad change.
foreach(var id in ids){ var recruit=Spawn("Recruit",false,28,26); Assert(Run(id,strong,recruit)&&Get(recruit).IsPlayer,"actual vanilla recruit succeeds for qualifying speaker "+id); }
Console.WriteLine("Engine integration completed.");
