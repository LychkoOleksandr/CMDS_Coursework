using System.Text;

namespace CMDS_Coursework;

public static class Experiments
{
    public static void RunAll()
    {
        double tWarm = RunTransientAnalysis(tMax: 10000.0, step: 200.0, eps: 0.05);
        double tStat = 10000.0;

        int p = RunReplicationCount(tWarm, tStat);
        RunAnova(tWarm, tStat, p);
    }

    public static double RunTransientAnalysis(double tMax = 10000.0, double step = 200.0, double eps = 0.05)
    {
        int[] seeds = { 101, 102, 103, 104, 105 };
        int points = (int)(tMax / step);

        Console.WriteLine($"=== TRANSIENT PERIOD ANALYSIS (5 runs, Tmax={tMax}, step={step}, eps={eps}) ===");

        double tWarmBase = AnalyzeTransient("Base (N0)", false, seeds, tMax, step, points, eps, "transient_base.csv");
        double tWarmMod = AnalyzeTransient("Modified (N1)", true, seeds, tMax, step, points, eps, "transient_mod.csv");

        double chosen = Math.Max(tWarmBase, tWarmMod);
        Console.WriteLine($"Selected warm-up period T_warm = {chosen:F0} h (max of N0={tWarmBase:F0}, N1={tWarmMod:F0})\n");
        return chosen;
    }

    private static double AnalyzeTransient(
        string label, bool isModified, int[] seeds, double tMax, double step, int points, double eps, string csvFile)
    {
        var series = new double[seeds.Length][];
        var times = new double[points];

        for (int r = 0; r < seeds.Length; r++)
        {
            series[r] = new double[points];
            int idx = 0;
            Action<double, double> sampler = (t, util) =>
            {
                if (idx < points)
                {
                    times[idx] = t;
                    series[r][idx] = util;
                    idx++;
                }
            };

            if (isModified)
                ModifiedModel.Run(tMax, seed: seeds[r], sampleStep: step, onSample: sampler);
            else
                BaseModel.Run(tMax, seed: seeds[r], sampleStep: step, onSample: sampler);
        }

        var sb = new StringBuilder();
        sb.AppendLine("Time,Run1,Run2,Run3,Run4,Run5,MaxDiff");
        var diffs = new double[points];

        for (int i = 0; i < points; i++)
        {
            double min = double.PositiveInfinity;
            double max = double.NegativeInfinity;
            for (int r = 0; r < seeds.Length; r++)
            {
                if (series[r][i] < min) min = series[r][i];
                if (series[r][i] > max) max = series[r][i];
            }
            diffs[i] = max - min;
            sb.AppendLine($"{times[i]:F0},{series[0][i]:F5},{series[1][i]:F5},{series[2][i]:F5},{series[3][i]:F5},{series[4][i]:F5},{diffs[i]:F5}");
        }
        File.WriteAllText(csvFile, sb.ToString());

        double tWarm = tMax;
        int stableIdx = points;
        for (int i = points - 1; i >= 0; i--)
        {
            if (diffs[i] < eps)
                stableIdx = i;
            else
                break;
        }
        if (stableIdx < points)
            tWarm = times[stableIdx];

        Console.WriteLine($"\n--- {label} | CSV: {Path.GetFullPath(csvFile)} ---");
        Console.WriteLine($"{"Time",6} | {"Run1",7} | {"Run2",7} | {"Run3",7} | {"Run4",7} | {"Run5",7} | {"MaxDiff",7}");
        Console.WriteLine(new string('-', 66));

        for (int i = 0; i < points; i++)
        {
            if (i < 4 || Math.Abs(times[i] % 1000.0) < 1e-6)
            {
                Console.WriteLine(
                    $"{times[i],6:F0} | {series[0][i],7:F4} | {series[1][i],7:F4} | {series[2][i],7:F4} | " +
                    $"{series[3][i],7:F4} | {series[4][i],7:F4} | {diffs[i],7:F4}");
            }
        }
        Console.WriteLine($"Detected stabilization time (MaxDiff < {eps:F3}): T = {tWarm:F0} h");
        return tWarm;
    }

    public static int RunReplicationCount(double tWarm, double tStat)
    {
        const int pilotRuns = 20;
        const double beta = 0.95;
        double tMod = tWarm + tStat;

        Console.WriteLine($"=== REQUIRED REPLICATIONS (beta={beta}, T_warm={tWarm:F0}, T_stat={tStat:F0}) ===");

        var baseUtils = new double[pilotRuns];
        var baseWsys = new double[pilotRuns];
        var modUtils = new double[pilotRuns];
        var modWsys = new double[pilotRuns];

        for (int i = 0; i < pilotRuns; i++)
        {
            var b = BaseModel.Run(tMod, seed: 500 + i, warmupTime: tWarm);
            var m = ModifiedModel.Run(tMod, seed: 600 + i, warmupTime: tWarm);
            baseUtils[i] = b.machineUtilization;
            baseWsys[i] = b.averageResponseTime;
            modUtils[i] = m.machineUtilization;
            modWsys[i] = m.averageResponseTime;
        }

        PrintChebyshev("N0: machineUtilization", baseUtils, beta);
        PrintChebyshev("N0: averageResponseTime", baseWsys, beta);
        PrintChebyshev("N1: machineUtilization", modUtils, beta);
        PrintChebyshev("N1: averageResponseTime", modWsys, beta);
        Console.WriteLine();

        return 20;
    }

    private static void PrintChebyshev(string name, double[] values, double beta)
    {
        double mean = values.Average();
        double std = StdDev(values);
        double eps1 = std;
        double eps2 = std / 2.0;
        int p1 = (int)Math.Ceiling((std * std) / (eps1 * eps1 * (1.0 - beta)));
        int p2 = (int)Math.Ceiling((std * std) / (eps2 * eps2 * (1.0 - beta)));

        Console.WriteLine(
            $"{name,-25} | mean={mean,7:F4} std={std,7:F4} | eps=std ({eps1:F4}) -> p={p1} | eps=std/2 ({eps2:F4}) -> p={p2}");
    }

    public static void RunAnova(double tWarm, double tStat, int p = 20)
    {
        const int q = 2;
        const double fCrit = 1.70;
        double tMod = tWarm + tStat;

        Console.WriteLine($"=== ONE-WAY ANOVA (q={q}, p={p}, T_warm={tWarm:F0}, T_stat={tStat:F0}, T_mod={tMod:F0}) ===");
        Console.WriteLine($"k1 = {q * p - 1}, k2 = {q * (p - 1)}, alpha = 0.05, F_crit = {fCrit:F2}\n");

        var baseRuns = new SimulationResults[p];
        var modRuns = new SimulationResults[p];

        for (int i = 0; i < p; i++)
        {
            baseRuns[i] = BaseModel.Run(tMod, seed: 1001 + i, warmupTime: tWarm);
            modRuns[i] = ModifiedModel.Run(tMod, seed: 2001 + i, warmupTime: tWarm);
        }

        Console.WriteLine(
            $"{"Metric",-22} | {"Base(N0)",9} | {"Mod(N1)",9} | {"Df",11} | {"Dr",11} | {"F_calc",9} | {"Result",-12}");
        Console.WriteLine(new string('-', 98));

        PrintAnovaRow("Utilization (work)", baseRuns.Select(r => r.machineUtilization).ToArray(), modRuns.Select(r => r.machineUtilization).ToArray(), fCrit);
        PrintAnovaRow("Repair fraction", baseRuns.Select(r => r.repairTimeFraction).ToArray(), modRuns.Select(r => r.repairTimeFraction).ToArray(), fCrit);
        PrintAnovaRow("Idle fraction", baseRuns.Select(r => r.idleFraction).ToArray(), modRuns.Select(r => r.idleFraction).ToArray(), fCrit);
        PrintAnovaRow("Avg queue (Lq)", baseRuns.Select(r => r.averageQueueLength).ToArray(), modRuns.Select(r => r.averageQueueLength).ToArray(), fCrit);
        PrintAnovaRow("Avg response (Wsys)", baseRuns.Select(r => r.averageResponseTime).ToArray(), modRuns.Select(r => r.averageResponseTime).ToArray(), fCrit);
        PrintAnovaRow("Throughput (jobs/h)", baseRuns.Select(r => r.throughput).ToArray(), modRuns.Select(r => r.throughput).ToArray(), fCrit);
        PrintAnovaRow("Completed (Ndone)", baseRuns.Select(r => (double)r.totalCompleted).ToArray(), modRuns.Select(r => (double)r.totalCompleted).ToArray(), fCrit);

        var sub = modRuns.Select(r => (double)r.totalToSubcontractor).ToArray();
        var pau = modRuns.Select(r => (double)r.totalRepairInterruptions).ToArray();
        Console.WriteLine("\nModified model (N1) specific metrics (mean +- std):");
        Console.WriteLine($"  Subcontractor jobs (N_sub):   {sub.Average():F2} +- {StdDev(sub):F2} (min={sub.Min():F0}, max={sub.Max():F0})");
        Console.WriteLine($"  Repair pauses (N_pause):      {pau.Average():F2} +- {StdDev(pau):F2} (min={pau.Min():F0}, max={pau.Max():F0})");

        bool allBalanced = baseRuns.All(r => r.tokenBalanceOk && r.timeBalanceOk)
                        && modRuns.All(r => r.tokenBalanceOk && r.timeBalanceOk);
        Console.WriteLine($"  Balance check across all {2 * p} runs: {(allBalanced ? "OK" : "FAIL")}");
    }

    private static void PrintAnovaRow(string name, double[] y1, double[] y2, double fCrit)
    {
        int p = y1.Length;
        int q = 2;

        double m1 = y1.Average();
        double m2 = y2.Average();
        double mAll = (m1 + m2) / 2.0;

        // Formulas (4.4) and (4.5)
        double df = p * ((m1 - mAll) * (m1 - mAll) + (m2 - mAll) * (m2 - mAll)) / (q * p - 1);
        double ssRes = y1.Sum(v => (v - m1) * (v - m1)) + y2.Sum(v => (v - m2) * (v - m2));
        double dr = ssRes / (q * (p - 1));
        double fCalc = dr > 0 ? df / dr : double.PositiveInfinity;
        string verdict = fCalc > fCrit ? "SIGNIFICANT" : "not signif";

        Console.WriteLine(
            $"{name,-22} | {m1,9:F4} | {m2,9:F4} | {df,11:G4} | {dr,11:G4} | {fCalc,9:F2} | {verdict,-12}");
    }

    private static double StdDev(double[] values)
    {
        double mean = values.Average();
        return Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / (values.Length - 1));
    }
}