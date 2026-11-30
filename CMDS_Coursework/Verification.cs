namespace CMDS_Coursework;

public static class Verification
{
    public static void RunAll()
    {
        RunBalanceCheck();
        RunDeterministicTraces();
        RunStochasticTraceSnippet();
        RunVerificationTable();
    }

    public static void RunBalanceCheck()
    {
        Console.WriteLine("=== CONSERVATION CHECK (T = 10000, seed = 42) ===");
        PrintBalance("Base    ", BaseModel.Run(10000, seed: 42));
        PrintBalance("Modified", ModifiedModel.Run(10000, seed: 42));
        Console.WriteLine();
    }

    public static void RunDeterministicTraces()
    {
        Console.WriteLine("=== DETERMINISTIC TRACE: BASE MODEL (T = 10, arr=1.0, fail=5.5) ===");
        var baseDet = BaseModel.Run(10.0, breakdownMean: 5.5, deterministic: true, trace: true);
        PrintBalance("Summary ", baseDet);
        Console.WriteLine();

        Console.WriteLine("=== DETERMINISTIC TRACE: MODIFIED MODEL (T = 12.5, arr=0.8, fail=6.5, pause=4.0) ===");
        var modDet = ModifiedModel.Run(12.5, arrivalMean: 0.8, breakdownMean: 6.5, pauseMean: 4.0, deterministic: true, trace: true);
        PrintBalance("Summary ", modDet);
        Console.WriteLine();
    }

    public static void RunStochasticTraceSnippet()
    {
        Console.WriteLine("=== STOCHASTIC TRACE SNIPPET: BASE MODEL (T = 1000, seed = 42, t <= 25) ===");
        var res = BaseModel.Run(1000.0, seed: 42, trace: true, traceLimit: 25.0);
        PrintBalance("T=1000  ", res);
        Console.WriteLine();
    }

    public static void RunVerificationTable()
    {
        const double tMod = 10000.0;
        const int seed = 42;

        Console.WriteLine($"=== PARAMETER VARIATION TABLE (T = {tMod}, seed = {seed}) ===");
        Console.WriteLine(
            $"{"Scenario",-34} | {"Util",6} | {"Rep",6} | {"Lq",7} | {"MaxQ",4} | {"Wsys",7} | {"Done",5} | {"Fail",4} | {"Sub",4} | {"Pau",3} | {"Bal",3}");
        Console.WriteLine(new string('-', 114));

        var scenarios = new (string name, SimulationResults res)[]
        {
            ("Base: default",
                BaseModel.Run(tMod, seed)),
            ("Base: arr=Exp(0.85) (overload)",
                BaseModel.Run(tMod, seed, arrivalMean: 0.85)),
            ("Base: arr=Exp(1.50) (light)",
                BaseModel.Run(tMod, seed, arrivalMean: 1.50)),
            ("Base: proc=Norm(0.70;0.1)",
                BaseModel.Run(tMod, seed, procMean: 0.70)),
            ("Base: proc=Norm(0.30;0.1)",
                BaseModel.Run(tMod, seed, procMean: 0.30)),
            ("Base: setup=Unif(0.4;0.8)",
                BaseModel.Run(tMod, seed, setupMin: 0.4, setupMax: 0.8)),
            ("Base: fail=Norm(10.0;2.0)",
                BaseModel.Run(tMod, seed, breakdownMean: 10.0)),
            ("Base: rep=3*Exp(1.50)",
                BaseModel.Run(tMod, seed, repairPhaseMean: 1.50)),
            ("Modified: default",
                ModifiedModel.Run(tMod, seed)),
            ("Modified: threshold=1",
                ModifiedModel.Run(tMod, seed, queueThreshold: 1)),
            ("Modified: pause=Exp(20.0)",
                ModifiedModel.Run(tMod, seed, pauseMean: 20.0)),
            ("Base: deterministic (seed=42)",
                BaseModel.Run(tMod, seed: 42, deterministic: true)),
            ("Base: deterministic (seed=99)",
                BaseModel.Run(tMod, seed: 99, deterministic: true)),
            ("Modified: deterministic (seed=42)",
                ModifiedModel.Run(tMod, seed: 42, deterministic: true))
        };

        foreach (var (name, r) in scenarios)
        {
            string bal = r.tokenBalanceOk && r.timeBalanceOk ? "OK" : "ERR";
            Console.WriteLine(
                $"{name,-34} | {r.machineUtilization,6:F4} | {r.repairTimeFraction,6:F4} | {r.averageQueueLength,7:F2} | " +
                $"{r.maxQueueLength,4} | {r.averageResponseTime,7:F2} | {r.totalCompleted,5} | {r.totalBreakdowns,4} | " +
                $"{r.totalToSubcontractor,4} | {r.totalRepairInterruptions,3} | {bal,3}");
        }
    }

    private static void PrintBalance(string label, SimulationResults r)
    {
        Console.WriteLine(
            $"{label} | arr={r.totalArrivals} done={r.totalCompleted} sub={r.totalToSubcontractor} inSys={r.inSystemAtEnd} " +
            $"| tokenBal={(r.tokenBalanceOk ? "OK" : "FAIL")} | " +
            $"work={r.machineUtilization:F4} rep={r.repairTimeFraction:F4} idle={r.idleFraction:F4} " +
            $"sum={r.timeSum:F4} ({(r.timeBalanceOk ? "OK" : "FAIL")})");
    }
}