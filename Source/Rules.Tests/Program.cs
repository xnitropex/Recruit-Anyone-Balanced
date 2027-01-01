using RecruitStatChecker;
var cases = new (float S,float A,float NS,float NA,bool Pass,string Name)[] {
    (19,12,28,26,false,"original failed test"),
    (10,10,30,30,false,"weak rookie"),
    (50,50,30,30,true,"stronger in both"),
    (50,20,30,30,false,"attack insufficient"),
    (20,50,30,30,false,"strength insufficient"),
    (30,30,30,30,false,"equal in both"),
    (30,31,30,30,false,"equal strength"),
    (31,30,30,30,false,"equal attack"),
    (31,31,30,30,true,"both higher by one"),
    (30.01f,30.01f,30,30,true,"raw fractional values"),
    (100,100,101,101,false,"above ordinary cap"),
    (float.NaN,50,30,30,false,"invalid value"),
    (float.PositiveInfinity,50,30,30,false,"nonfinite value")
};
foreach (var t in cases) {
    var actual=RecruitmentRule.Allows(t.S,t.A,t.NS,t.NA);
    if(actual!=t.Pass) throw new Exception($"FAIL: {t.Name}");
    Console.WriteLine($"PASS: {t.Name}");
}
Console.WriteLine($"{cases.Length} cases passed.");
